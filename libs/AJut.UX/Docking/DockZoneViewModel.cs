namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.TypeManagement;

    /// <summary>
    /// The view model used to populate a DockZone control. Platform-agnostic - works with
    /// both the WPF and WinUI3 DockZone controls via the <see cref="IDockZoneUI"/> interface.
    /// </summary>
    public sealed class DockZoneViewModel : NotifyPropertyChanged
    {
        // ===========[ Fields ]===================================
        private readonly ObservableCollection<DockingContentAdapterModel> m_dockedContent = new();
        private readonly ObservableCollection<DockZoneViewModel> m_children = new();
        private IDockingManager m_manager;
        private DockZoneViewModel m_parent;
        private eDockOrientation m_orientation = eDockOrientation.Empty;
        private int m_selectedIndex;
        private IDockZoneUI m_ui;
        private bool m_isActivelyAttemptingClose;
        private DockZoneSize? m_internalStorageOfPassAlongUISize;

        private static int g_debugTrackingCounter = 0;
        private string m_debugTrackingMoniker = $"Dock Zone VM: #{++g_debugTrackingCounter}";

        // ===========[ Construction ]===================================
        static DockZoneViewModel ()
        {
            TreeTraversal<DockZoneViewModel>.SetupDefaults(dzvm => dzvm.Children, dzvm => dzvm.Parent);
        }

        private DockZoneViewModel ()
        {
            this.DockedContent = new ReadOnlyObservableCollection<DockingContentAdapterModel>(m_dockedContent);
            this.Children = new ReadOnlyObservableCollection<DockZoneViewModel>(m_children);

            // Both collections are this zone's own; Teardown drops these
            m_dockedContent.CollectionChanged += this.OnLayoutCollectionChanged;
            m_children.CollectionChanged += this.OnLayoutCollectionChanged;
        }

        public DockZoneViewModel (IDockingManager manager) : this()
        {
            this.Manager = manager;
        }

        public override string ToString () => m_debugTrackingMoniker ?? base.ToString();

        public string DebugZoneId ()
        {
            if (m_debugTrackingMoniker != null)
            {
                return m_debugTrackingMoniker;
            }

            string content = m_dockedContent.Count > 0
                ? string.Join(",", m_dockedContent.Select(c => c.TitleContent ?? "?"))
                : $"{this.Orientation}({m_children.Count}ch)";
            return content;
        }

        // ===========[ Properties ]===================================

        /// <summary>
        /// Optional debug name - not guaranteed unique; overrides ToString when set.
        /// </summary>
        public string DebugTrackingMoniker
        {
            get => m_debugTrackingMoniker;
            set => this.SetAndRaiseIfChanged(ref m_debugTrackingMoniker, value);
        }

        public IDockingManager Manager
        {
            get => m_manager;
            set => this.SetAndRaiseIfChanged(ref m_manager, value);
        }

        public DockZoneViewModel Parent
        {
            get => m_parent;
            set => this.SetAndRaiseIfChanged(ref m_parent, value, nameof(Parent), nameof(HasParent));
        }

        public bool HasParent => m_parent != null;

        public ReadOnlyObservableCollection<DockingContentAdapterModel> DockedContent { get; }
        public ReadOnlyObservableCollection<DockZoneViewModel> Children { get; }

        public eDockOrientation Orientation
        {
            get => m_orientation;
            private set => this.SetAndRaiseIfChanged(ref m_orientation, value);
        }

        public int SelectedIndex
        {
            get => m_selectedIndex;
            set => this.SetAndRaiseIfChanged(ref m_selectedIndex, value);
        }

        public IDockZoneUI UI
        {
            get => m_ui;
            set => this.SetAndRaiseIfChanged(ref m_ui, value);
        }

        public bool IsActivelyAttemptingClose
        {
            get => m_isActivelyAttemptingClose;
            private set => this.SetAndRaiseIfChanged(ref m_isActivelyAttemptingClose, value);
        }

        // ===========[ Pass-Along Size (for tearoff / layout handoff) ]===================================

        /// <summary>
        /// [INTERNAL] Store the UI size for passalong during tearoff or serialization-driven construction.
        /// </summary>
        public void StorePassAlongUISize (DockZoneSize size)
        {
            Logger.LogInfo($"[DOCK-SIZE] StorePassAlong on [{this.DebugZoneId()}]: {size.Width:F0}x{size.Height:F0}", eLogVerbosity.Verbose);
            m_internalStorageOfPassAlongUISize = size;
        }

        /// <summary>
        /// [INTERNAL] Take and clear the stored pass-along size. Returns false if none was stored.
        /// </summary>
        public bool TakePassAlongUISize (out DockZoneSize size)
        {
            if (m_internalStorageOfPassAlongUISize != null)
            {
                size = m_internalStorageOfPassAlongUISize.Value;
                m_internalStorageOfPassAlongUISize = null;
                Logger.LogInfo($"[DOCK-SIZE] TakePassAlong on [{this.DebugZoneId()}]: {size.Width:F0}x{size.Height:F0}", eLogVerbosity.Verbose);
                return true;
            }

            size = DockZoneSize.Empty;
            Logger.LogInfo($"[DOCK-SIZE] TakePassAlong on [{this.DebugZoneId()}]: NONE", eLogVerbosity.Verbose);
            return false;
        }

        public bool HasPassAlongUISize => m_internalStorageOfPassAlongUISize != null;

        public void ClearPassAlongUISize ()
        {
            m_internalStorageOfPassAlongUISize = null;
        }

        // ===========[ Public Interface Methods ]===================================

        public void CopyIntoAndClear (DockZoneViewModel zoneVm)
        {
            // 1. Copy aside to avoid parenting issues during move
            var locallyDockedElementsCopy = m_dockedContent.ToList();
            var childZonesCopy = m_children.ToList();
            var orientation = this.Orientation;
            var selectedIndex = this.SelectedIndex;
            var sizeOnParent = this.UI?.RenderSize ?? DockZoneSize.Empty;

            // 2. Clear both
            this.InternalClearAllSilently();
            zoneVm.InternalClearAllSilently();

            // 3. Populate destination. A split takes its orientation before its children, since a zone
            //    only takes children once it is a split.
            if (IsSplit(orientation))
            {
                zoneVm.Orientation = orientation;
                childZonesCopy.ForEach(c => zoneVm.AddChild(c));
            }
            else
            {
                locallyDockedElementsCopy.ForEach(c => zoneVm.AddDockedContent(c));
            }

            zoneVm.Orientation = orientation;
            zoneVm.SelectedIndex = selectedIndex;
            zoneVm.StorePassAlongUISize(sizeOnParent);
        }

        public DockZoneViewModel DuplicateAndClear ()
        {
            // The dupe belongs to the same manager. A root zone torn off whole moves into it and it becomes the tearoff's
            //  root, and a stack that only registers a tearoff root zone made for its own manager refuses one made for none.
            var dupe = new DockZoneViewModel(this.Manager)
            {
                Orientation = this.Orientation,
                SelectedIndex = this.SelectedIndex,
            };

            dupe.StorePassAlongUISize(this.UI?.RenderSize ?? DockZoneSize.Empty);

            // Copy over docked content
            dupe.m_dockedContent.AddEach(m_dockedContent);
            foreach (var dockedContent in m_dockedContent)
            {
                dockedContent.SetNewLocation(dupe);
            }

            // Move children to the dupe
            List<DockZoneViewModel> childrenCopy = m_children.ToList();
            m_children.Clear();
            foreach (DockZoneViewModel child in childrenCopy)
            {
                child.InternallyReparentAndCleanup(dupe);
            }

            this.InternalClearAllSilently();
            return dupe;
        }

        /// <summary>
        /// Requests close of all docked content, and clears entire dock zone. If any panel vetoes close, none are closed.
        /// </summary>
        public Result<List<DockingContentAdapterModel>> RequestCloseAllAndClear (bool bailAtFirstFailure = true)
        {
            this.IsActivelyAttemptingClose = true;
            try
            {
                var cantClose = new List<DockingContentAdapterModel>();
                var allDockedContent = TreeTraversal<DockZoneViewModel>.All(this).SelectMany(z => z.DockedContent).ToList();
                foreach (DockingContentAdapterModel dockedContent in allDockedContent)
                {
                    if (!dockedContent.CheckCanClose())
                    {
                        cantClose.Add(dockedContent);
                        if (bailAtFirstFailure)
                        {
                            break;
                        }
                    }
                }

                if (cantClose.Count > 0)
                {
                    var result = new Result<List<DockingContentAdapterModel>>(cantClose);
                    result.AddError("Several docked elements could not close");
                    foreach (var content in cantClose)
                    {
                        result.AddError($"  > Can't close: {content.TitleContent ?? content.GetType().Name}");
                    }

                    return result;
                }

                this.ForceCloseAllAndClear();
                return Result<List<DockingContentAdapterModel>>.Success(null);
            }
            finally
            {
                this.IsActivelyAttemptingClose = false;
            }
        }

        /// <summary>
        /// Asks every docked panel that <paramref name="isClosing"/> picks whether it can close, closing none of them. Stops at
        /// the first that can't.
        /// </summary>
        internal bool CheckAllCanClose (Predicate<DockingContentAdapterModel> isClosing)
        {
            this.IsActivelyAttemptingClose = true;
            try
            {
                List<DockingContentAdapterModel> closing = TreeTraversal<DockZoneViewModel>.All(this)
                    .SelectMany(z => z.DockedContent)
                    .Where(content => isClosing(content))
                    .ToList();
                return closing.TrueForAll(content => content.CheckCanClose());
            }
            finally
            {
                this.IsActivelyAttemptingClose = false;
            }
        }

        /// <summary>
        /// Recursively (leaf-up) closes all docked content then clears. Does not ask permission - use
        /// <see cref="RequestCloseAllAndClear"/> to check first.
        /// </summary>
        public void ForceCloseAllAndClear ()
        {
            foreach (var child in m_children)
            {
                child.ForceCloseAllAndClear();
            }

            foreach (var dockedContent in m_dockedContent)
            {
                dockedContent.InternalClose(true);
                dockedContent.SetNewLocation(null);
                dockedContent.Dispose();
            }

            if (this.Parent != null)
            {
                this.InternallyReparentAndCleanup(null);
            }

            this.InternalClearAllSilently();
        }

        public void Configure (eDockOrientation orientation)
        {
            if (orientation == eDockOrientation.Empty)
            {
                this.ForceCloseAllAndClear();
            }
            else if (orientation.IsFlagInGroup(eDockOrientation.AnyLeafDisplay))
            {
                m_children.Clear();
            }
            else if (orientation.IsFlagInGroup(eDockOrientation.AnySplitOrientation))
            {
                // Detach each adapter before dropping it so it releases its back-reference to this
                // zone (Location + the DockedContent CollectionChanged sub) instead of being orphaned
                // with a live link. A split zone holds no docked content of its own.
                foreach (var adapter in m_dockedContent.ToList())
                {
                    adapter.SetNewLocation(null);
                }

                m_dockedContent.Clear();
            }

            this.Orientation = orientation;
        }

        public bool AddChild (DockZoneViewModel child) => this.InsertChild(m_children.Count, child);

        public bool InsertChild (int index, DockZoneViewModel child)
        {
            if (!IsSplit(this.Orientation))
            {
                Logger.LogError("Attempted to add child zone to a non-split display (leaf display)");
                return false;
            }

            child.Parent?.RunChildZoneRemoval(child);
            child.Parent = this;
            child.Manager = this.Manager;
            m_children.Insert(index, child);
            return true;
        }

        public bool RemoveChild (DockZoneViewModel child)
        {
            Logger.LogInfo($"[DOCK-SIZE] RemoveChild [{child.DebugZoneId()}] from [{this.DebugZoneId()}] (orientation={this.Orientation}, childCount={m_children.Count})", eLogVerbosity.Detailed);
            bool result = this.RunChildZoneRemoval(child);
            if (result && m_children.Count == 1)
            {
                var lastRemainingChild = m_children[0];
                Logger.LogInfo($"[DOCK-SIZE] COLLAPSE: [{this.DebugZoneId()}] has 1 child [{lastRemainingChild.DebugZoneId()}], parent={this.Parent != null}", eLogVerbosity.Detailed);
                if (this.Parent != null)
                {
                    this.Parent.InsertChild(this.Parent.Children.IndexOf(this), lastRemainingChild);
                    this.Parent.RemoveChild(this);
                }
                else
                {
                    lastRemainingChild.CopyIntoAndClear(this);
                }
            }

            return result;
        }

        public void DestroyUIReference ()
        {
            TreeTraversal<DockZoneViewModel>.All(this).ForEach(_DoDestroyReference);

            static void _DoDestroyReference (DockZoneViewModel zone)
            {
                if (zone.UI != null)
                {
                    if (!zone.HasPassAlongUISize)
                    {
                        Logger.LogInfo($"[DOCK-SIZE] DestroyUIRef [{zone.DebugZoneId()}]: storing UI.RenderSize {zone.UI.RenderSize.Width:F0}x{zone.UI.RenderSize.Height:F0}", eLogVerbosity.Verbose);
                        zone.StorePassAlongUISize(zone.UI.RenderSize);
                    }
                    else
                    {
                        Logger.LogInfo($"[DOCK-SIZE] DestroyUIRef [{zone.DebugZoneId()}]: SKIPPED (already has pass-along)", eLogVerbosity.Verbose);
                    }

                    zone.UI = null;
                }
            }
        }

        /// <summary>
        /// Terminal teardown for a zone the docking manager is permanently dropping (its Dispose, or a
        /// tearoff window closing for good). Severs every zone in this subtree from the manager, its
        /// parent, and its UI so a zone whose native peer - or a stray delegate - outlives the logical
        /// tree can no longer root the manager (and through it the whole docked graph). Any content still
        /// docked is closed and disposed so its adapter releases its subscribers.
        ///
        /// This is deliberately NOT one of the move/reconfigure helpers (<see cref="RunChildZoneRemoval"/>,
        /// <see cref="DestroyUIReference"/>, <see cref="ForceCloseAllAndClear"/>) - those are reused to
        /// detach-then-rehome a zone and must leave Manager/Parent intact. Only call this when the zone is
        /// gone for good.
        /// </summary>
        public void Teardown ()
        {
            // Snapshot the whole subtree first - the per-zone clear below drops the Parent/Children links,
            // so a walk afterward would strand (and fail to sever) the deeper zones. This also means the
            // caller can hand us a tree a close path has already partly dismantled and we still cover it.
            foreach (DockZoneViewModel zone in TreeTraversal<DockZoneViewModel>.All(this).ToList())
            {
                foreach (DockingContentAdapterModel adapter in zone.m_dockedContent.ToList())
                {
                    adapter.InternalClose(true);
                    adapter.SetNewLocation(null);
                    adapter.Dispose();
                }

                zone.m_dockedContent.Clear();
                zone.m_children.Clear();
                zone.Orientation = eDockOrientation.Empty;
                zone.m_dockedContent.CollectionChanged -= zone.OnLayoutCollectionChanged;
                zone.m_children.CollectionChanged -= zone.OnLayoutCollectionChanged;
                zone.UI = null;
                zone.Parent = null;
                zone.Manager = null;
            }
        }

        public bool RemoveDockedContent (DockingContentAdapterModel contentAdapter)
        {
            bool orphanedAfter = m_manager.IsTearoffRootThatWouldOrphan(this);

            if (m_dockedContent.Contains(contentAdapter))
            {
                bool removeSuccess = this.DoRemoveContent(contentAdapter);
                if (removeSuccess && orphanedAfter)
                {
                    m_manager.CloseTearoffForRootZone(this);
                }

                return removeSuccess;
            }

            return false;
        }

        public bool RequestCloseAndRemoveDockedContent (DockingContentAdapterModel panelAdapter)
        {
            // HideDontClose panels must go through the manager's CloseOrHidePanel so they
            // get properly hidden (not destroyed) and the UISyncVM toggle state stays correct.
            if (panelAdapter.HideDontClose && m_manager != null)
            {
                m_manager.RemoveOrHidePanel(panelAdapter);
                return true;
            }

            if (m_dockedContent.Contains(panelAdapter) && panelAdapter.Close())
            {
                bool removed = this.DoRemoveContent(panelAdapter);
                if (removed)
                {
                    // The panel was actually closed and removed (tearoff / relocation re-homes via
                    // SetNewLocation and never calls Close, so it never lands here). Release the
                    // adapter's event subscribers now that it is permanently gone, and let the toolbar
                    // and menu know it is gone.
                    panelAdapter.Dispose();
                    m_manager?.UISyncVM?.RecountActiveInstances();
                }

                return removed;
            }

            return false;
        }

        public bool AddDockedContent (IDockableDisplayElement panel) => this.AddDockedContent(panel.DockingAdapter);

        public bool AddDockedContent (DockingContentAdapterModel adapter) => this.InsertDockedContent(m_dockedContent.Count, adapter);

        /// <summary>Adds a panel at a place in this zone's tabs. The tab that was selected stays selected.</summary>
        internal bool InsertDockedContent (int index, DockingContentAdapterModel adapter)
        {
            if (!this.Orientation.IsFlagInGroup(eDockOrientation.AnyLeafDisplay))
            {
                Logger.LogError("Attempted to add docked content to non-leaf display");
                return false;
            }

            bool movesSelectedTab = index < m_dockedContent.Count && index <= this.SelectedIndex;
            m_dockedContent.Insert(index, adapter);
            adapter.SetNewLocation(this);
            this.Orientation = m_dockedContent.Count == 1 ? eDockOrientation.Single : eDockOrientation.Tabbed;
            if (movesSelectedTab)
            {
                ++this.SelectedIndex;
            }

            return true;
        }

        public bool DropAddSiblingIntoDock (DockZoneViewModel newSibling, eDockInsertionDirection insertionDirection)
        {
            eDockOrientation orientation;
            int indexOffset = 0;
            switch (insertionDirection)
            {
                case eDockInsertionDirection.Left:
                    orientation = eDockOrientation.Horizontal;
                    break;

                case eDockInsertionDirection.Right:
                    indexOffset = 1;
                    orientation = eDockOrientation.Horizontal;
                    break;

                case eDockInsertionDirection.Top:
                    orientation = eDockOrientation.Vertical;
                    break;

                case eDockInsertionDirection.Bottom:
                    indexOffset = 1;
                    orientation = eDockOrientation.Vertical;
                    break;

                case eDockInsertionDirection.AddToTabbedDisplay:
                    orientation = eDockOrientation.Tabbed;
                    break;

                default:
                    return false;
            }

            // ==== Scenario 1: Insert as tab =====
            if (orientation == eDockOrientation.Tabbed)
            {
                if (this.Orientation == eDockOrientation.Empty)
                {
                    // Dropped on empty zone - copy the entire source in and rescale
                    List<DockZoneSize> sizes = newSibling.Children.Select(c => c.UI?.RenderSize ?? DockZoneSize.Empty).ToList();
                    newSibling.CopyIntoAndClear(this);
                    if (IsSplit(this.Orientation))
                    {
                        DockZoneSize rootSize = this.UI?.RenderSize ?? DockZoneSize.Empty;
                        double minDim = this.Manager?.MinPanelDimension ?? 50.0;
                        if (this.Orientation == eDockOrientation.Horizontal)
                        {
                            List<double> horizontalSizes = ProportionalShares(sizes.Select(s => s.Width).ToList(), rootSize.Width);
                            EnforceMinPanelDimensions(horizontalSizes, rootSize.Width, minDim);
                            this.UI?.SetTargetSizeAsync(horizontalSizes);
                        }
                        else
                        {
                            List<double> verticalSizes = ProportionalShares(sizes.Select(s => s.Height).ToList(), rootSize.Height);
                            EnforceMinPanelDimensions(verticalSizes, rootSize.Height, minDim);
                            this.UI?.SetTargetSizeAsync(verticalSizes);
                        }
                    }
                }
                else if (this.Orientation.IsFlagInGroup(eDockOrientation.AnyLeafDisplay))
                {
                    // Merge all docked content from the source into this leaf zone's tabs
                    bool addedAnything = false;
                    foreach (DockingContentAdapterModel content in TreeTraversal<DockZoneViewModel>.All(newSibling).SelectMany(z => z.DockedContent).ToList())
                    {
                        addedAnything = true;
                        this.AddDockedContent(content);
                    }

                    // Clear the source so adapters don't linger in both zones
                    newSibling.InternalClearAllSilently();

                    if (addedAnything)
                    {
                        this.SelectedIndex = m_dockedContent.Count - 1;
                    }
                }
                else
                {
                    Logger.LogError("Docking: Attempted to tab-drop onto a non-leaf zone (must split first)");
                    return false;
                }
            }

            // ==== Scenario 2: Insert into parent's child zones at the correct orientation =====
            else if (this.Parent != null && orientation == this.Parent.Orientation)
            {
                int insertIndex = this.Parent.Children.IndexOf(this);
                if (insertIndex == -1)
                {
                    Logger.LogError("Docking: child zone could not be found on parent");
                    return false;
                }

                // Capture existing siblings' render sizes so the UI can redistribute proportionally
                _StorePassAlongSizesForExistingSiblings(this.Parent, orientation, newSibling);

                insertIndex += indexOffset;
                this.Parent.InsertChild(insertIndex, newSibling);
            }

            // ==== Scenario 3: Clone this zone and insert both as siblings =====
            else
            {
                // Ensure newSibling has a pass-along size so the proportional redistribution
                // gives it a reasonable share rather than an equal split with the existing content
                if (!newSibling.HasPassAlongUISize)
                {
                    DockZoneSize currentSize = this.UI?.RenderSize ?? DockZoneSize.Empty;
                    newSibling.StorePassAlongUISize(currentSize);
                }

                var dupe = this.DuplicateAndClear();
                this.Orientation = orientation;
                this.InsertChild(0, dupe);
                this.InsertChild(indexOffset, newSibling);
            }

            return true;
        }

        public bool SwapDockedContentOrder (int moveFromIndex, int moveToIndex)
        {
            return m_dockedContent.Relocate(moveFromIndex, moveToIndex);
        }

        /// <summary>
        /// Build a new display element of type <typeparamref name="T"/> via the manager's factory and add it to this zone.
        /// </summary>
        public void GenerateAndAdd<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T> (object state = null) where T : IDockableDisplayElement
        {
            if (this.Manager.BuildNewDisplayElement(typeof(T)) is T panel)
            {
                this.AddDockedContent(panel);
                panel.DockingAdapter.FinalizeSetup(state);
            }
        }

        // ===========[ Serialization ]===================================

        public DockZoneSerializationData GenerateSerializationState ()
        {
            var data = new DockZoneSerializationData(this.Orientation);
            if (this.Orientation.IsFlagInGroup(eDockOrientation.AnyLeafDisplay))
            {
                UnloadedDockPanels? unloadedPanels = (this.Manager as IDockUnloadedPanelOwner)?.UnloadedPanels;
                List<DockDisplaySerializationData> panels = this.DockedContent
                    .Select(adapter =>
                    {
                        object state = adapter.Display.GenerateState();
                        return new DockDisplaySerializationData
                        {
                            TypeId = GetSavedTypeId(adapter.Display),
                            State = unloadedPanels?.PickStateToSave(adapter, state) ?? state,
                        };
                    })
                    .ToList();

                data.SelectedIndex = this.SelectedIndex;
                if (unloadedPanels != null)
                {
                    this.AddUnloadedPanelsTo(data, panels, unloadedPanels.FindPanelsToSaveIn(this));
                }

                data.DisplayState = panels.ToArray();
                data.SizeOnParent = this.UI?.RenderSize ?? DockZoneSize.Empty;
            }
            else
            {
                m_children.Select(z => z.GenerateSerializationState()).ForEach(data.ChildZones.Add);
                if (data.SizeOnParent.IsEmpty)
                {
                    data.SizeOnParent = this.UI?.RenderSize ?? DockZoneSize.Empty;
                }
            }

            return data;
        }

        /// <summary>What a layout names a panel's type by: its registered type id, or else its full type name</summary>
        internal static string GetSavedTypeId (IDockableDisplayElement display)
            => TypeIdRegistrar.GetTypeIdFor(display.GetType()) ?? display.GetType().FullName;

        /// <summary>
        /// Rebuild this zone's tree from serialized state. The <paramref name="displayFactory"/> is called
        /// for each stored display element - it creates the display and returns its adapter, or null to skip.
        /// </summary>
        public void BuildFromState (
            DockZoneSerializationData data,
            Func<DockDisplaySerializationData, DockingContentAdapterModel> displayFactory)
        {
            this.BuildFromState(data, displayFactory, onPanelNotLoaded: null);
        }

        /// <summary>
        /// Rebuilds this zone's tree from serialized state, the way the public one does, for a caller that wants to know what
        /// didn't load. <paramref name="onPanelNotLoaded"/> is given each display element that was skipped, with the zone it
        /// was in and its place in that zone's tabs, once the rest of that zone is built. With it given, one that throws as it
        /// is created or docked is skipped too, rather than ending the build.
        /// </summary>
        internal void BuildFromState (
            DockZoneSerializationData data,
            Func<DockDisplaySerializationData, DockingContentAdapterModel?> displayFactory,
            Action<DockZoneViewModel, int, DockDisplaySerializationData>? onPanelNotLoaded)
        {
            this.ForceCloseAllAndClear();

            if (data.ChildZones.IsNotNullOrEmpty())
            {
                // A zone only takes children once it is a split. When the file's value for the direction can't be read it comes
                //  back as no split at all, and every panel below would be left out with it. Which way the panes go is the
                //  smaller loss, so they go side by side.
                this.Orientation = data.Orientation;
                if (!IsSplit(data.Orientation))
                {
                    Logger.LogError($"Dock Loading Error: A zone with {data.ChildZones.Count} zones in it says it is {data.Orientation}, not a split - they are put side by side");
                    this.Orientation = eDockOrientation.Horizontal;
                }

                foreach (DockZoneSerializationData childData in data.ChildZones)
                {
                    var child = new DockZoneViewModel(this.Manager);
                    // Store the child's serialized size so the UI can restore proportions when it's created
                    child.StorePassAlongUISize(childData.SizeOnParent);
                    child.BuildFromState(childData, displayFactory, onPanelNotLoaded);
                    this.AddChild(child);
                }
            }
            else if (data.DisplayState.IsNotNullOrEmpty())
            {
                // A panel the factory can't build (its type id resolves to nothing) is skipped. The saved selection is an
                // index among every panel the state named, so it follows the selected panel to where it landed, or falls
                // on the nearest panel before it that loaded when the selected one was skipped.
                int selectedIndex = 0;
                var notLoaded = new List<int>();
                for (int savedIndex = 0; savedIndex < data.DisplayState.Length; ++savedIndex)
                {
                    if (!this.TryDockFromState(data.DisplayState[savedIndex], displayFactory, skipIfItThrows: onPanelNotLoaded != null))
                    {
                        notLoaded.Add(savedIndex);
                    }
                    else if (savedIndex <= data.SelectedIndex)
                    {
                        selectedIndex = this.DockedContent.Count - 1;
                    }
                }

                this.SelectedIndex = selectedIndex;
                notLoaded.ForEach(savedIndex => onPanelNotLoaded?.Invoke(this, savedIndex, data.DisplayState[savedIndex]));
            }

            // Docking each panel set the orientation from how many there are, which can be fewer than were saved. A zone that
            //  none of them loaded into stays Empty, since either of the others needs a panel to show.
        }

        /// <summary>
        /// Adds every panel in another zone's serialized state to this one's tabs, after the ones it has, whatever zones they
        /// were in there. The tab that was selected stays selected. <paramref name="onPanelNotLoaded"/> is given each display
        /// element that was skipped, as in <see cref="BuildFromState(DockZoneSerializationData, Func{DockDisplaySerializationData, DockingContentAdapterModel}, Action{DockZoneViewModel, int, DockDisplaySerializationData})"/>.
        /// </summary>
        internal void AddPanelsFromState (
            DockZoneSerializationData data,
            Func<DockDisplaySerializationData, DockingContentAdapterModel?> displayFactory,
            Action<DockZoneViewModel, int, DockDisplaySerializationData> onPanelNotLoaded)
        {
            foreach (DockDisplaySerializationData panelData in data.DisplayState ?? Array.Empty<DockDisplaySerializationData>())
            {
                if (!this.TryDockFromState(panelData, displayFactory, skipIfItThrows: true))
                {
                    onPanelNotLoaded(this, this.DockedContent.Count, panelData);
                }
            }

            foreach (DockZoneSerializationData childData in data.ChildZones ?? new List<DockZoneSerializationData>())
            {
                this.AddPanelsFromState(childData, displayFactory, onPanelNotLoaded);
            }
        }

        public bool RunChildZoneRemoval (DockZoneViewModel child)
        {
            if (m_children.Remove(child))
            {
                child.DestroyUIReference();
                return true;
            }

            return false;
        }

        public bool UnparentAndDistributeSibling ()
        {
            var parent = this.Parent;
            if (parent == null)
            {
                return false;
            }

            parent.RemoveChild(this);
            this.Parent = null;
            return true;
        }

        /// <summary>The zone at the top of the tree this one is in, itself when it has no parent</summary>
        internal DockZoneViewModel FindRoot ()
        {
            DockZoneViewModel root = this;
            while (root.Parent != null)
            {
                root = root.Parent;
            }

            return root;
        }

        // ===========[ Private Helpers ]===================================

        // The orientation and selected tab are part of what a layout saves; nothing else this raises a change for is
        protected override void OnPropertyChanged (string propertyName)
        {
            if ((propertyName == nameof(Orientation))
                || (propertyName == nameof(SelectedIndex)))
            {
                this.ReportLayoutChanged();
            }
        }

        private void OnLayoutCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.ReportLayoutChanged();

        // Tells this zone's manager that what a layout saves of it changed, so a manager that auto-saves saves it
        private void ReportLayoutChanged () => (this.Manager as IDockLayoutChangeListener)?.OnDockLayoutChanged();

        private static void _StorePassAlongSizesForExistingSiblings (DockZoneViewModel parent, eDockOrientation orientation, DockZoneViewModel newSibling)
        {
            // 1. Snapshot every existing child's current render size
            foreach (DockZoneViewModel sibling in parent.Children)
            {
                sibling.StorePassAlongUISize(sibling.UI?.RenderSize ?? DockZoneSize.Empty);
            }

            // 2. If the new sibling has no size hint (e.g. programmatic add), give it
            //    an equal share so the proportional formula treats it fairly
            if (!newSibling.HasPassAlongUISize)
            {
                bool isHorizontal = orientation == eDockOrientation.Horizontal;
                double totalExisting = parent.Children.Sum(c =>
                    isHorizontal
                        ? (c.UI?.RenderSize.Width ?? 0)
                        : (c.UI?.RenderSize.Height ?? 0)
                );

                double average = parent.Children.Count > 0
                    ? totalExisting / parent.Children.Count
                    : 0;

                newSibling.StorePassAlongUISize(isHorizontal
                    ? new DockZoneSize(average, parent.UI?.RenderSize.Height ?? 0)
                    : new DockZoneSize(parent.UI?.RenderSize.Width ?? 0, average)
                );
            }
        }

        // Horizontal or vertical. Empty is 0, so a flag group test (HasFlag) would count it as part of
        // every group, which is never what a split check means.
        private static bool IsSplit (eDockOrientation orientation)
            => orientation == eDockOrientation.Horizontal || orientation == eDockOrientation.Vertical;

        // Each measured size's share of total. With nothing measured yet (every size 0), each gets an
        // equal share rather than 0/0.
        private static List<double> ProportionalShares (List<double> measured, double total)
        {
            double measuredTotal = measured.Sum();
            if (measuredTotal <= 0.0)
            {
                return measured.Select(_ => measured.Count > 0 ? total / measured.Count : 0.0).ToList();
            }

            return measured.Select(m => total * (m / measuredTotal)).ToList();
        }

        // Adds the panels the last layout load could not bring back to what this zone is about to save, each at its place in the
        //  tabs, so the file goes on holding them. The selected tab is still the one showing.
        private void AddUnloadedPanelsTo (DockZoneSerializationData data, List<DockDisplaySerializationData> panels, IReadOnlyList<UnloadedDockPanels.UnloadedPanel> unloadedPanels)
        {
            if (unloadedPanels.Count == 0)
            {
                return;
            }

            foreach (UnloadedDockPanels.UnloadedPanel unloaded in unloadedPanels)
            {
                int index = Math.Min(unloaded.SavedIndex, panels.Count);
                if ((index <= data.SelectedIndex) && (this.DockedContent.Count > 0))
                {
                    ++data.SelectedIndex;
                }

                panels.Insert(index, unloaded.Entry);
            }

            data.Orientation = OrientationFor(panels.Count);
        }

        // Builds and docks one panel from its saved state. False when there's none to dock, or when it threw and
        //  skipIfItThrows says to go on without it.
        private bool TryDockFromState (
            DockDisplaySerializationData panelData,
            Func<DockDisplaySerializationData, DockingContentAdapterModel?> displayFactory,
            bool skipIfItThrows)
        {
            DockingContentAdapterModel? adapter = null;
            try
            {
                adapter = displayFactory(panelData);
                return adapter != null && this.AddDockedContent(adapter);
            }
            catch (Exception ex) when (skipIfItThrows)
            {
                // Everything a panel runs as it loads is the app's code: its factory and constructor, Setup, ApplyState and
                //  its Docked handlers. One of them failing says nothing about the other panels, so they still load.
                Logger.LogError($"Dock Loading Error: Panel '{panelData?.TypeId}' failed to load, so it is left out - its entry stays in the layout", ex);
                if (adapter != null)
                {
                    adapter.SetNewLocation(null);
                    m_dockedContent.Remove(adapter);
                    this.Orientation = OrientationFor(m_dockedContent.Count);
                    adapter.CloseDuringLoad();
                }

                return false;
            }
        }

        // The orientation of a zone that shows this many panels
        private static eDockOrientation OrientationFor (int panelCount) => panelCount switch
        {
            0 => eDockOrientation.Empty,
            1 => eDockOrientation.Single,
            _ => eDockOrientation.Tabbed,
        };

        private void InternallyReparentAndCleanup (DockZoneViewModel newParent)
        {
            this.DestroyUIReference();
            newParent?.m_children.Add(this);
            this.Parent = newParent;
        }

        private void InternalClearAllSilently ()
        {
            m_dockedContent.Clear();
            m_children.Clear();
            this.Orientation = eDockOrientation.Empty;
        }

        /// <summary>
        /// Ensures no entry in <paramref name="pixelSizes"/> is smaller than <paramref name="min"/>.
        /// Panels below the minimum are raised to it; the excess is taken proportionally from panels above it.
        /// </summary>
        public static void EnforceMinPanelDimensions (List<double> pixelSizes, double totalAvailable, double min)
        {
            if (pixelSizes.Count <= 1 || min <= 0)
            {
                return;
            }

            double effectiveMin = Math.Min(min, totalAvailable / pixelSizes.Count);

            double deficit = 0;
            double surplusPool = 0;

            for (int i = 0; i < pixelSizes.Count; i++)
            {
                if (pixelSizes[i] < effectiveMin)
                {
                    deficit += effectiveMin - pixelSizes[i];
                    pixelSizes[i] = effectiveMin;
                }
                else
                {
                    surplusPool += pixelSizes[i] - effectiveMin;
                }
            }

            if (deficit > 0 && surplusPool > 0)
            {
                double ratio = deficit / surplusPool;
                for (int i = 0; i < pixelSizes.Count; i++)
                {
                    double surplus = pixelSizes[i] - effectiveMin;
                    if (surplus > 0)
                    {
                        pixelSizes[i] -= surplus * ratio;
                    }
                }
            }
        }

        private bool DoRemoveContent (DockingContentAdapterModel dockedContent)
        {
            if (dockedContent.Location == this)
            {
                dockedContent.SetNewLocation(null);
            }

            int currentIndex = m_dockedContent.IndexOf(dockedContent);
            bool result = m_dockedContent.Remove(dockedContent);
            switch (m_dockedContent.Count)
            {
                case 0:
                    if (this.Parent == null)
                    {
                        this.Orientation = eDockOrientation.Empty;
                    }
                    else
                    {
                        this.Parent.RemoveChild(this);
                    }

                    break;

                case 1:
                    this.Orientation = eDockOrientation.Single;
                    break;
            }

            // Keep the same tab selected: one before it going shifts it down, and the selected one going
            // selects the tab before it
            if (currentIndex == this.SelectedIndex)
            {
                this.SelectedIndex = Math.Max(0, currentIndex - 1);
            }
            else if (currentIndex >= 0 && currentIndex < this.SelectedIndex)
            {
                this.SelectedIndex = this.SelectedIndex - 1;
            }

            return result;
        }
    }
}
