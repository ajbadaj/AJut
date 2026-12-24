namespace AJut.UX.PropertyInteraction
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using AJut;
    using AJut.Storage;
    using AJut.Text.AJson;
    using AJut.Tree;

    public interface IPropertyGrid
    {
        public IEnumerable ItemsSource { get; }
        public object SingleItemSource { get; }
    }

    [RequiresUnreferencedCode(PropertyGridTrimming.kMessage)]
    [RequiresDynamicCode(PropertyGridTrimming.kListMessage)]
    public class PropertyGridManager : IDisposable
    {
        // ===========[ Instance fields ]==========================================
        private readonly IPropertyGrid m_propertyGrid;
        private int m_maxRecursionDepth = 5;

        // Keyed by full property path (e.g. "Address.City") within the current source type.
        // Preserved across RebuildEditTargets calls so expanded nodes stay expanded.
        private readonly Dictionary<string, bool> m_expandedStates = new();

        // Visibility condition tracking for ShowIf/HideIf toggle-in-place
        private readonly List<VisibilityCondition> m_visibilityConditions = new();
        private readonly Dictionary<PropertyEditTarget, List<PropertyEditTarget>> m_naturalChildOrder = new();
        private readonly List<GroupHeaderInfo> m_groupHeaders = new();
        private bool m_hasConditionalVisibility;

        // ===========[ Construction ]==========================================
        public PropertyGridManager (IPropertyGrid propertyGrid)
        {
            m_propertyGrid = propertyGrid;
        }

        // ===========[ Properties ]==========================================

        /// <summary>
        /// Maximum recursion depth for expanding complex sub-object properties.
        /// Defaults to 5. Set via the PropertyGrid control's MaxRecursionDepth DP.
        /// </summary>
        public int MaxRecursionDepth
        {
            get => m_maxRecursionDepth;
            set => m_maxRecursionDepth = Math.Max(0, value);
        }

        /// <summary>
        /// The hidden root node whose children are the top-level property edit targets.
        /// Bind a FlatTreeListControl to this with IncludeRoot=false to get a proper
        /// expandable tree view of all properties (including sub-object properties).
        /// </summary>
        public PropertyEditTarget RootNode { get; private set; }

        /// <summary>
        /// Legacy flat-store access. The store's RootNode is the same as <see cref="RootNode"/>;
        /// IncludeRoot is false so the store contains only top-level items.
        /// </summary>
        public ObservableFlatTreeStore<PropertyEditTarget> Items { get; } = new ObservableFlatTreeStore<PropertyEditTarget>();

        // ===========[ Public Interface Methods ]==========================================

        /// <summary>
        /// Returns all conditionally-hidden targets so callers can subscribe to their
        /// events even while they are not in the live tree.
        /// </summary>
        public IEnumerable<PropertyEditTarget> HiddenConditionalTargets
            => m_visibilityConditions.Where(c => !c.LastResult).Select(c => c.Target);

        public void Dispose ()
        {
            // Capture the live expansion pathway before tearing the tree down. Consumers commonly null
            // the source (which disposes us) and immediately assign the next object to force a clean
            // rebuild - snapshotting here lets that next object restore the same expanded pathway
            // instead of coming up fully collapsed.
            this.SnapshotExpandedStates();
            this.Items.Clear();
            this.RootNode = null;

            // These hold PropertyEditTargets (which reach back to the source object). RebuildEditTargets
            // clears them on every rebuild; Dispose must too, or a disposed grid keeps the source graph
            // pinned through them. m_expandedStates is intentionally preserved (snapshot for restore).
            m_visibilityConditions.Clear();
            m_naturalChildOrder.Clear();
            m_groupHeaders.Clear();
            m_hasConditionalVisibility = false;
        }

        public void RebuildEditTargets ()
        {
            // 1. Snapshot current expansion state before clearing the tree.
            this.SnapshotExpandedStates();

            this.Items.Clear();
            this.RootNode = null;
            m_visibilityConditions.Clear();
            m_naturalChildOrder.Clear();
            m_groupHeaders.Clear();
            m_hasConditionalVisibility = false;

            if (m_propertyGrid.ItemsSource == null && m_propertyGrid.SingleItemSource == null)
            {
                return;
            }

            IEnumerable sourceItems;
            if (m_propertyGrid.SingleItemSource != null)
            {
                sourceItems = Enumerable.Repeat(m_propertyGrid.SingleItemSource, 1);
            }
            else
            {
                sourceItems = m_propertyGrid.ItemsSource;
            }

            if (sourceItems == null)
            {
                return;
            }

            var root = new PropertyEditTarget("$_root_", () => null, null);
            var editTargets = new Dictionary<int, PropertyEditTarget>();

            // With several items only what they share gets a row: these are the rows some item has no match for
            var unsharedIds = new HashSet<int>();
            var idsOnThisItem = new HashSet<int>();
            bool isFirstItem = true;

            // First-pass declaration counter: every target gets a NaturalOrder as it is collected, so
            // ordering has one cogent tiebreaker instead of relying on dictionary enumeration order.
            int naturalOrderCounter = 0;

            foreach (object item in sourceItems)
            {
                idsOnThisItem.Clear();
                IEnumerable<PropertyEditTarget> targets;
                if (item is IPropertyEditManager propManager)
                {
                    targets = propManager.GenerateEditTargets();
                }
                else
                {
                    targets = PropertyEditTarget.GenerateForPropertiesOf(item, m_maxRecursionDepth);
                }

                int buttonRowCount = 0;
                foreach (PropertyEditTarget target in targets)
                {
                    _Add(target);
                    if (target.Editor == PropertyGridRowRules.kButtonEditorKey)
                    {
                        ++buttonRowCount;
                    }
                }

                // Generate button targets from [PGButton] methods. This only reflects over the source
                // object itself - an IPropertyEditManager that delegates to a different inner object
                // must surface that object's buttons itself (see the Detailed diagnostic below).
                foreach (PropertyEditTarget buttonTarget in PropertyEditTarget.GenerateButtonsForMethodsOf(item))
                {
                    _Add(buttonTarget);
                    ++buttonRowCount;
                }

                // A delegating manager that produced no button rows is the exact shape where an inner
                // object's [PGButton] silently goes missing. Surface that at Detailed verbosity so a
                // missing button is findable without a debugger, without spamming normal logs.
                if (item is IPropertyEditManager && buttonRowCount == 0)
                {
                    Logger.LogInfo(
                        $"PropertyGrid: source '{item.GetType().Name}' is an IPropertyEditManager that produced no "
                        + "button rows. [PGButton] methods are only auto-harvested from the source object itself - if a "
                        + "delegated/inner object defines them, surface them via "
                        + "PropertyEditTarget.GenerateButtonsForMethodsOf(inner) inside GenerateEditTargets.",
                        eLogVerbosity.Detailed
                    );
                }

                unsharedIds.UnionWith(editTargets.Keys.Where(id => !idsOnThisItem.Contains(id)));
                isFirstItem = false;
            }

            foreach (int id in unsharedIds)
            {
                // A button is an action rather than an edit, so it stays, and runs on the first item that has it
                if (editTargets[id].Editor != PropertyGridRowRules.kButtonEditorKey)
                {
                    editTargets[id].TeardownTree();
                    editTargets.Remove(id);
                }
            }

            // ------ Interleave rows by order, flexbox-style.
            // Every row's effective order is its [PGMemberOrder]/[MemberOrder] value, or 0 when it has
            // none. Rows sort by that value and tie-break on NaturalOrder (declaration order). So an
            // unordered row sits at the 0 baseline - negative orders pull ahead of it, positive orders
            // fall behind it - and rows interleave by number instead of "all ordered, then all unordered".
            var orderedTargets = editTargets.Values
                .OrderBy(t => t.MemberSortOrder ?? 0)
                .ThenBy(t => t.NaturalOrder)
                .ToList();

            // ------ Group post-processing: collect targets with matching GroupId
            var groupHeaders = new Dictionary<string, PropertyEditTarget>();
            var groupedIndices = new HashSet<int>();

            for (int i = 0; i < orderedTargets.Count; ++i)
            {
                string groupId = orderedTargets[i].GroupId;
                if (string.IsNullOrEmpty(groupId))
                {
                    continue;
                }

                if (!groupHeaders.TryGetValue(groupId, out PropertyEditTarget groupHeader))
                {
                    // Create synthetic group header at the position of the first member
                    groupHeader = new PropertyEditTarget($"$group_{groupId}", () => null, null)
                    {
                        DisplayName = groupId,
                        IsExpandable = true,
                    };
                    groupHeaders[groupId] = groupHeader;

                    // Replace the first member's slot with the group header
                    orderedTargets[i].Setup();
                    groupHeader.InsertChild(groupHeader.Children.Count, orderedTargets[i]);
                    orderedTargets[i] = groupHeader;
                }
                else
                {
                    // Subsequent members: attach as children and mark index for removal
                    orderedTargets[i].Setup();
                    groupHeader.InsertChild(groupHeader.Children.Count, orderedTargets[i]);
                    groupedIndices.Add(i);
                }
            }

            // Add all non-removed targets to root
            for (int i = 0; i < orderedTargets.Count; ++i)
            {
                if (groupedIndices.Contains(i))
                {
                    continue;
                }

                PropertyEditTarget target = orderedTargets[i];
                target.Setup();
                root.InsertChild(root.Children.Count, target);
            }

            // Track synthetic group headers so they can be hidden when their
            // live children list empties out and re-inserted when any child
            // becomes visible again.
            foreach (PropertyEditTarget header in groupHeaders.Values)
            {
                int naturalIndex = root.Children.OfType<PropertyEditTarget>().ToList().IndexOf(header);
                if (naturalIndex >= 0)
                {
                    m_groupHeaders.Add(new GroupHeaderInfo
                    {
                        Header = header,
                        Parent = root,
                        NaturalIndex = naturalIndex,
                    });
                }
            }

            // 2. Restore previously-snapshotted expansion states into the new targets.
            this.RestoreExpandedStates(root);

            this.RootNode = root;
            this.Items.IncludeRoot = false;
            this.Items.RootNode = root;

            // 3. Build visibility conditions linked to targets and remove hidden ones.
            this.BuildAndApplyVisibilityConditions(root);

            void _Add (PropertyEditTarget _target)
            {
                int _id = _target.GetHashCode();
                bool _isFirstOnThisItem = idsOnThisItem.Add(_id);
                bool _isButton = _target.Editor == PropertyGridRowRules.kButtonEditorKey;
                if (!editTargets.TryGetValue(_id, out PropertyEditTarget? _found))
                {
                    if (isFirstItem || _isButton)
                    {
                        _target.NaturalOrder = naturalOrderCounter++;
                        editTargets.Add(_id, _target);
                        return;
                    }
                }
                else if (_isFirstOnThisItem && (_found.Editor != PropertyGridRowRules.kButtonEditorKey))
                {
                    if (_found.CanTakeOn(_target))
                    {
                        _found.TakeOn(_target);
                        return;
                    }

                    unsharedIds.Add(_id);
                }

                // It gets no row, so let go of whatever it listens to
                _target.TeardownTree();
            }
        }

        /// <summary>
        /// Re-evaluates all ShowIf/HideIf visibility conditions and toggles affected
        /// targets in/out of the tree without a full rebuild. Returns true if any
        /// condition changed.
        /// </summary>
        public bool UpdateConditionalVisibility ()
        {
            if (!m_hasConditionalVisibility)
            {
                return false;
            }

            bool anyChanged = false;

            // 1. Process removals (newly hidden)
            //    A snapshot, since a row coming or going can lead to another update, or to rows being made again
            foreach (var cond in m_visibilityConditions.ToArray())
            {
                bool visible = cond.IsVisible();
                if (visible == cond.LastResult)
                {
                    continue;
                }

                anyChanged = true;
                cond.LastResult = visible;

                if (!visible)
                {
                    cond.Parent.HideChild(cond.Target);
                }
            }

            // 2. Process additions (newly visible), sorted by natural index
            //    so earlier targets are inserted first for correct positioning.
            foreach (var cond in m_visibilityConditions.OrderBy(c => c.NaturalIndex))
            {
                if (!cond.LastResult || cond.Target.IsTornDown || cond.Parent.Children.Any(c => c == cond.Target))
                {
                    continue;
                }

                // Compute insertion index from the natural child order
                int insertAt = ComputeInsertionIndex(cond);
                cond.Parent.ShowChild(insertAt, cond.Target);
            }

            // 3. Sync group header visibility - hide headers that lost all children
            //    and re-insert headers that gained a visible child.
            AdjustGroupHeaderVisibility();

            return anyChanged;
        }

        /// <summary>
        /// Call when the rows under a target were made again, for another sub-object or a changed list: links the new rows'
        /// ShowIf/HideIf conditions in place of the old ones', and hides those that don't show.
        /// </summary>
        internal void LinkRebuiltRows (PropertyEditTarget target)
        {
            m_visibilityConditions.RemoveAll(c => c.Target.IsTornDown);
            foreach (PropertyEditTarget parent in m_naturalChildOrder.Keys.Where(p => p.IsTornDown || p == target).ToList())
            {
                m_naturalChildOrder.Remove(parent);
            }

            this.LinkConditionsUnder(target);
        }

        /// <summary>
        /// Serializes the current expansion state to a string so it can be saved across
        /// application sessions. Pass the returned string to <see cref="RestoreExpandedState"/>
        /// on the next launch before the first <see cref="RebuildEditTargets"/> call.
        /// </summary>
        public string SaveExpandedState ()
        {
            // Merge live tree state into the snapshot dictionary first.
            this.SnapshotExpandedStates();

            List<string> expandedPaths = m_expandedStates
                .Where(kvp => kvp.Value)
                .Select(kvp => kvp.Key)
                .ToList();

            return JsonHelper.BuildJsonForObject(expandedPaths)?.Data?.ToString() ?? string.Empty;
        }

        /// <summary>
        /// Restores expansion state from a string previously produced by <see cref="SaveExpandedState"/>.
        /// Call this before <see cref="RebuildEditTargets"/> to have the restored state applied
        /// when the tree is first built.
        /// </summary>
        public void RestoreExpandedState (string savedState)
        {
            if (string.IsNullOrEmpty(savedState))
            {
                return;
            }

            List<string> paths = JsonHelper.BuildObjectForJson<List<string>>(JsonHelper.ParseText(savedState));
            if (paths == null)
            {
                return;
            }

            m_expandedStates.Clear();
            foreach (string path in paths)
            {
                m_expandedStates[path] = true;
            }
        }

        // ===========[ Private helpers ]==========================================

        private void BuildAndApplyVisibilityConditions (PropertyEditTarget root)
        {
            // 1. Snapshot the natural child order of the parents of tracked group headers, while every row is still in, so
            //    AdjustGroupHeaderVisibility can find the natural insertion slot when re-adding a previously hidden header.
            foreach (var groupInfo in m_groupHeaders)
            {
                this.SnapshotNaturalChildOrder(groupInfo.Parent);
            }

            // 2. Link the conditions, and remove hidden targets.
            this.LinkConditionsUnder(root);

            // 3. Remove any group header whose children all evaluated hidden.
            this.AdjustGroupHeaderVisibility();
        }

        // Links every row at any depth that carries PendingShowIf / PendingHideIf (attached during GenerateForPropertiesOf or
        // GenerateButtonsForMethodsOf), then hides the ones that don't show. This works regardless of whether the PropertyGrid
        // source is the object itself or an IPropertyEditManager that delegates to a different object.
        private void LinkConditionsUnder (PropertyEditTarget parent)
        {
            // 1. Link them all while every row is still in the tree, so each knows its natural place
            var linked = new List<VisibilityCondition>();
            foreach (PropertyEditTarget target in TreeTraversal<IObservableTreeNode>.All(parent).OfType<PropertyEditTarget>())
            {
                if (target != parent && target.HasVisibilityCondition)
                {
                    linked.Add(this.AddLinkedCondition(target));
                    this.SnapshotNaturalChildOrder((PropertyEditTarget)target.Parent);
                }
            }

            // 2. Evaluate initial visibility and remove hidden targets
            foreach (VisibilityCondition cond in linked)
            {
                cond.LastResult = cond.IsVisible();
                if (!cond.LastResult)
                {
                    cond.Parent.HideChild(cond.Target);
                }
            }
        }

        private void SnapshotNaturalChildOrder (PropertyEditTarget parent)
        {
            if (!m_naturalChildOrder.ContainsKey(parent))
            {
                m_naturalChildOrder[parent] = parent.Children.OfType<PropertyEditTarget>().ToList();
            }
        }

        private VisibilityCondition AddLinkedCondition (PropertyEditTarget target)
        {
            m_hasConditionalVisibility = true;

            PropertyEditTarget? parent = target.Parent as PropertyEditTarget;
            int naturalIndex = 0;
            if (parent != null)
            {
                for (int i = 0; i < parent.Children.Count; ++i)
                {
                    if (parent.Children[i] == target)
                    {
                        naturalIndex = i;
                        break;
                    }
                }
            }

            var condition = new VisibilityCondition
            {
                Target = target,
                Parent = parent,
                NaturalIndex = naturalIndex,
                IsVisible = target.AreVisibilityConditionsMet,
            };
            m_visibilityConditions.Add(condition);
            return condition;
        }

        private int ComputeInsertionIndex (VisibilityCondition cond)
        {
            if (!m_naturalChildOrder.TryGetValue(cond.Parent, out List<PropertyEditTarget>? order))
            {
                return cond.Parent.Children.Count;
            }

            // Count how many targets that come before this one in the natural
            // order are currently present in the parent's children.
            int insertAt = 0;
            foreach (PropertyEditTarget child in order)
            {
                if (child == cond.Target)
                {
                    break;
                }

                if (cond.Parent.Children.Any(c => c == child))
                {
                    ++insertAt;
                }
            }

            return insertAt;
        }

        // Synthetic $group_* headers only make sense when they actually contain
        // visible rows. When every member of a group is conditional and all
        // predicates are currently false, the header would otherwise render as a
        // label with no content underneath it. Pull the header out in that case
        // and re-insert it at its natural slot as soon as a child returns.
        private void AdjustGroupHeaderVisibility ()
        {
            foreach (GroupHeaderInfo info in m_groupHeaders)
            {
                bool hasVisibleChildren = info.Header.Children.Count > 0;
                bool isInParent = info.Parent.Children.Any(c => c == info.Header);

                if (hasVisibleChildren && !isInParent)
                {
                    int insertAt = ComputeGroupHeaderInsertionIndex(info);
                    info.Parent.ShowChild(insertAt, info.Header);
                }
                else if (!hasVisibleChildren && isInParent)
                {
                    info.Parent.HideChild(info.Header);
                }
            }
        }

        private int ComputeGroupHeaderInsertionIndex (GroupHeaderInfo info)
        {
            if (!m_naturalChildOrder.TryGetValue(info.Parent, out List<PropertyEditTarget> order))
            {
                return Math.Min(info.NaturalIndex, info.Parent.Children.Count);
            }

            int insertAt = 0;
            foreach (PropertyEditTarget child in order)
            {
                if (child == info.Header)
                {
                    break;
                }

                if (info.Parent.Children.Any(c => c == child))
                {
                    ++insertAt;
                }
            }

            return insertAt;
        }

        private void SnapshotExpandedStates ()
        {
            if (this.RootNode == null)
            {
                return;
            }

            foreach (PropertyEditTarget target in TreeTraversal<IObservableTreeNode>.All(this.RootNode).OfType<PropertyEditTarget>())
            {
                string path = BuildPropertyPath(target);
                if (!string.IsNullOrEmpty(path))
                {
                    m_expandedStates[path] = target.IsExpanded;
                }
            }
        }

        private void RestoreExpandedStates (PropertyEditTarget root)
        {
            if (m_expandedStates.Count == 0)
            {
                return;
            }

            foreach (PropertyEditTarget target in TreeTraversal<IObservableTreeNode>.All(root).OfType<PropertyEditTarget>())
            {
                string path = BuildPropertyPath(target);
                if (path != null && m_expandedStates.TryGetValue(path, out bool wasExpanded))
                {
                    target.IsExpanded = wasExpanded;
                }
            }
        }

        private static string BuildPropertyPath (PropertyEditTarget target)
        {
            // Walk up the parent chain to construct a full dotted path, excluding the hidden root.
            var parts = new List<string>();
            PropertyEditTarget current = target;
            while (current != null && current.PropertyPathTarget != "$_root_")
            {
                parts.Insert(0, current.PropertyPathTarget);
                current = current.Parent as PropertyEditTarget;
            }

            return parts.Count > 0 ? string.Join(".", parts) : null;
        }

        // ===========[ Subclasses ]==========================================

        private class VisibilityCondition
        {
            public PropertyEditTarget Target;
            public PropertyEditTarget Parent;
            public int NaturalIndex;
            public Func<bool> IsVisible;
            public bool LastResult;
        }

        private class GroupHeaderInfo
        {
            public PropertyEditTarget Header;
            public PropertyEditTarget Parent;
            public int NaturalIndex;
        }
    }
}
