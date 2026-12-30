namespace AJut.UX.PropertyInteraction
{
    using AJut;
    using AJut.Storage;
    using AJut.Text.AJson;
    using AJut.TypeManagement;
    using AJut.UX;
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using System.Threading;

    [RequiresUnreferencedCode(PropertyGridTrimming.kMessage)]
    [RequiresDynamicCode(PropertyGridTrimming.kListMessage)]
    public class PropertyEditTarget : ObservableTreeNode, IExpandableNode
    {
        public delegate object? GetValue();
        public delegate void SetValue(object? value);

        private readonly GetValue m_getValue;
        private readonly SetValue? m_setValue;
        private Func<object, object> m_coerceValue;
        private object m_defaultValue;
        private bool m_hasDefaultValue;
        private IPropertyGridTypeAliasing? m_aliasing;
        private PropertyEditTarget m_elevatedChildTarget;
        private INotifyPropertyChanged m_elevatedSubObject;
        private INotifyPropertyChanged m_editValueINPC;
        private string m_listElementHeaderText;
        private Func<string> m_listElementHeaderResolver;
        private bool m_listElementHeaderShownWhenExpanded = true;
        private INotifyPropertyChanged m_listElementHeaderSource;

        public PropertyEditTarget(string propertyPathTarget, GetValue getValue, SetValue? setValue = null)
        {
            this.PropertyPathTarget = propertyPathTarget;
            m_getValue = getValue;
            m_setValue = setValue;
        }

        public string PropertyPathTarget { get; }

        public bool IsReadOnly => m_setValue == null;
        public string[] AdditionalEvalTargets { get; set; }

        /// <summary>
        /// Set when either elevation attribute is found on this or a child property.
        /// Non-null means this row is non-expandable; the elevated child's editor shows inline.
        /// Default-value tracking and reset are delegated to the child when this is set.
        /// </summary>
        public PropertyEditTarget ElevatedChildTarget
        {
            get => m_elevatedChildTarget;
            private set
            {
                if (m_elevatedChildTarget != null)
                {
                    m_elevatedChildTarget.PropertyChanged -= this.OnElevatedChildPropertyChanged;
                }

                m_elevatedChildTarget = value;

                if (m_elevatedChildTarget != null)
                {
                    m_elevatedChildTarget.PropertyChanged += this.OnElevatedChildPropertyChanged;
                }
            }
        }

        /// <summary>True when this target represents a list/array/collection parent with [PGList].</summary>
        public bool IsListEditor { get; set; }

        /// <summary>True when this target is a child element of a list property.</summary>
        public bool IsListElement => this.EditContext is PropertyGridListElementContext;

        /// <summary>True when this is a removable list element (non-null only when IsListElement and CanRemove).</summary>
        public bool CanRemoveFromList => this.EditContext is PropertyGridListElementContext { CanRemove: true };

        /// <summary>The remove command for list elements (null when not a removable list element).</summary>
        public System.Windows.Input.ICommand ListElementRemoveCommand => (this.EditContext as PropertyGridListElementContext)?.RemoveCommand;

        /// <summary>
        /// The discrete source object this row stands in for. For a list element row this is the element
        /// instance currently at the row's index - read live, so it tracks reorders and replacements. For
        /// every other row it is null, since those rows edit a property value rather than representing an
        /// object. The PropertyGrid walks up from the selected row to the nearest row with a non-null
        /// SourceObject to answer "which element owns this row".
        /// </summary>
        public object? SourceObject => this.IsListElement ? m_getValue?.Invoke() : null;

        /// <summary>True when this row should show an inline editor.</summary>
        public bool HasInlineEditor => !this.IsExpandable || this.ElevatedChildTarget != null || this.IsListEditor;

        /// <summary>Returns ElevatedChildTarget if set, otherwise self. Used as ContentControl.Content.</summary>
        public PropertyEditTarget EffectiveEditorTarget => this.ElevatedChildTarget ?? this;

        private bool m_isExpandable;
        public bool IsExpandable
        {
            get => m_isExpandable;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_isExpandable, value))
                {
                    // Keep IObservableTreeNode.CanHaveChildren in sync so FlatTreeItem
                    // shows/hides the expand toggle correctly.
                    this.CanHaveChildren = value;
                }
            }
        }

        private bool m_isExpanded;

        /// <summary>
        /// Tracks whether this node is expanded in the property tree. Persisted across
        /// <see cref="PropertyGridManager.RebuildEditTargets"/> calls via <see cref="IExpandableNode"/>
        /// integration with <see cref="FlatTreeItem"/>.
        /// </summary>
        public bool IsExpanded
        {
            get => m_isExpanded;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_isExpanded, value))
                {
                    // A collapse can follow an edit made while the row was expanded, so re-resolve the
                    // element header to pick up the latest value, then refresh its visibility either way
                    // (a "when collapsed" header toggles in/out as the row expands and collapses).
                    this.RefreshListElementHeader();
                    this.RaisePropertyChanged(nameof(IsListElementHeaderVisible));
                }
            }
        }

        private string m_editor;
        public string Editor
        {
            get => m_editor;
            set => this.SetAndRaiseIfChanged(ref m_editor, value);
        }

        private string m_displayName;
        public string DisplayName
        {
            get => m_displayName;
            set => this.SetAndRaiseIfChanged(ref m_displayName, value);
        }

        private string m_subtitle;
        public string Subtitle
        {
            get => m_subtitle;
            set => this.SetAndRaiseIfChanged(ref m_subtitle, value);
        }

        /// <summary>
        /// For a list element row, the text shown in the value column beside the "[index]" label,
        /// resolved from [PGList]'s ElementDisplayMemberName. Null/empty when no header is configured.
        /// </summary>
        public string ListElementHeaderText
        {
            get => m_listElementHeaderText;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_listElementHeaderText, value))
                {
                    this.RaisePropertyChanged(nameof(IsListElementHeaderVisible));
                }
            }
        }

        /// <summary>
        /// True when the element header should currently render: it has text, this row has no inline
        /// editor occupying the value column, and the configured display mode allows it in the row's
        /// current expand state. Recomputed live; change is raised from the text and IsExpanded setters.
        /// </summary>
        public bool IsListElementHeaderVisible
            => !string.IsNullOrEmpty(this.ListElementHeaderText)
                && !this.HasInlineEditor
                && (m_listElementHeaderShownWhenExpanded || !this.IsExpanded);

        private string m_toolTip;

        /// <summary>
        /// The tooltip text for this row. Null means "not set" - in that case <see cref="EffectiveToolTip"/>
        /// falls back to the display name. Settable so hand-built targets can supply a tooltip without
        /// relying on the [PGToolTip] attribute.
        /// </summary>
        public string ToolTip
        {
            get => m_toolTip;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_toolTip, value))
                {
                    this.RaisePropertiesChanged(nameof(EffectiveToolTip));
                }
            }
        }

        /// <summary>The tooltip text actually shown: <see cref="ToolTip"/> when set, otherwise the display name.</summary>
        public string EffectiveToolTip => m_toolTip ?? this.DisplayName;

        private string m_iconSource;
        public string IconSource
        {
            get => m_iconSource;
            set => this.SetAndRaiseIfChanged(ref m_iconSource, value);
        }

        private float m_iconMargin;
        public float IconMargin
        {
            get => m_iconMargin;
            set => this.SetAndRaiseIfChanged(ref m_iconMargin, value);
        }

        public string GroupId { get; set; }

        /// <summary>
        /// Optional explicit ordering pulled from [PGMemberOrder] (or core [MemberOrder] as a fallback).
        /// The grid sorts rows by this value flexbox-style: a row with no value is treated as order 0,
        /// so negative values pull ahead of unordered rows and positive values fall behind them. Set for
        /// both property rows and [PGButton] rows so the two interleave on one axis.
        /// </summary>
        public int? MemberSortOrder { get; set; }

        /// <summary>
        /// The natural (declaration / emission) position of this row, stamped in one pass as targets are
        /// collected. Used as the ordering tiebreaker so unordered rows (effective order 0) and rows that
        /// share an order value fall back to declaration order rather than an arbitrary one.
        /// </summary>
        public int NaturalOrder { get; set; }

        /// <summary>
        /// The object on which ShowIf/HideIf condition members are evaluated.
        /// Set during GenerateForPropertiesOf / GenerateButtonsForMethodsOf so that
        /// PropertyGridManager can link conditions even when the PropertyGrid source
        /// is an IPropertyEditManager that delegates to a different object.
        /// </summary>
        internal object ConditionSourceItem { get; set; }

        /// <summary>Attached during target generation so PropertyGridManager can link conditions from the target itself.</summary>
        internal PGShowIfAttribute PendingShowIf { get; set; }

        /// <summary>Attached during target generation so PropertyGridManager can link conditions from the target itself.</summary>
        internal PGHideIfAttribute PendingHideIf { get; set; }

        /// <summary>
        /// Raised (as a PropertyChanged notification) after m_setValue commits the new value to the
        /// backing source object. Distinct from "EditValue" which fires inside SetAndRaiseIfChanged
        /// BEFORE m_setValue runs. PropertyGrid subscribes to this name to fire PropertyTreeChanged
        /// only after the source is in sync, preventing the "always one behind" symptom.
        /// </summary>
        public const string SourceCommittedPropertyName = "SourceCommitted";

        private object m_editValue;
        public object EditValue
        {
            get => m_editValue;
            set
            {
                if (this.IsReadOnly)
                {
                    return;
                }

                // Apply attributed coercion (PGCoerce) before caching so the UI
                // displays the coerced value, not the raw editor output.
                object coerced = m_coerceValue != null ? m_coerceValue(value) : value;
                bool wasCoerced = m_coerceValue != null && !Equals(coerced, value);
                if (this.SetAndRaiseIfChanged(ref m_editValue, coerced))
                {
                    m_setValue(coerced);
                    wasCoerced |= this.TakeTheValueTheSourceKept(coerced);
                    this.UpdateIsAtDefaultValue();
                    this.RaisePropertyChanged(SourceCommittedPropertyName);
                }

                // When coercion changed the value, the binding framework suppresses
                // the synchronous PropertyChanged to avoid re-entrancy. Post a deferred
                // notification so the UI control picks up the coerced value.
                if (wasCoerced)
                {
                    SynchronizationContext.Current?.Post(_ => this.RaisePropertyChanged(nameof(EditValue)), null);
                }
            }
        }

        private object? m_editContext;
        public object? EditContext
        {
            get => m_editContext;
            set => this.SetAndRaiseIfChanged(ref m_editContext, value);
        }

        /// <summary>The default value for this property (CLR default or [PGOverrideDefault]).</summary>
        public object DefaultValue => m_defaultValue;

        /// <summary>True when a meaningful default has been established for this property.</summary>
        public bool HasDefaultValue => m_hasDefaultValue;

        private bool m_isAtDefaultValue;
        /// <summary>
        /// True when EditValue equals DefaultValue, or when there is no default (HasDefaultValue is false). Drives the
        /// DefaultValueLabelDataTemplate / ModifiedValueLabelDataTemplate switch on the PropertyGrid label. A row with
        /// no default (a list element, a button, a default method that did not resolve) has nothing to differ from and
        /// nothing to reset to, so the modified look only ever means "differs from a known default", which reset undoes.
        /// </summary>
        public bool IsAtDefaultValue
        {
            get => m_isAtDefaultValue;
            private set => this.SetAndRaiseIfChanged(ref m_isAtDefaultValue, value);
        }

        /// <summary>Resets EditValue to DefaultValue (no-op if HasDefaultValue is false).
        /// When an elevated child target is present, delegates to that child instead.</summary>
        public void ResetToDefault()
        {
            if (m_elevatedChildTarget != null)
            {
                m_elevatedChildTarget.ResetToDefault();
                return;
            }

            if (m_hasDefaultValue)
            {
                this.EditValue = m_defaultValue;
            }
        }

        public override string ToString () => this.DisplayName ?? base.ToString();

        public void RecacheEditValue()
        {
            bool changed = this.SetEditValue(m_getValue());
            if (changed && this.IsListEditor && this.EditContext is PropertyGridListContext listContext)
            {
                listContext.OnExternalCollectionReplaced();
            }

            m_elevatedChildTarget?.RecacheEditValue();
        }

        /// <summary>
        /// Wires up the element header for a list element row: stores the resolver and display mode, then
        /// resolves the initial value. When <paramref name="headerSource"/> implements INotifyPropertyChanged
        /// (the typical case - the element itself), subscribes so any property change on the element refreshes
        /// the header live. The subscription is dropped in <see cref="Teardown"/>, which the PropertyGrid
        /// runs for every target on rebuild and dispose. Non-INPC elements still refresh on rebuild and on
        /// expand/collapse (see <see cref="IsExpanded"/>).
        /// </summary>
        internal void ConfigureListElementHeader (object headerSource, Func<string> resolver, eElementHeaderDisplay visibility)
        {
            m_listElementHeaderResolver = resolver;
            m_listElementHeaderShownWhenExpanded = visibility == eElementHeaderDisplay.Always;

            if (m_listElementHeaderSource != null)
            {
                m_listElementHeaderSource.PropertyChanged -= this.OnListElementHeaderSourceChanged;
            }

            m_listElementHeaderSource = headerSource as INotifyPropertyChanged;
            if (m_listElementHeaderSource != null)
            {
                m_listElementHeaderSource.PropertyChanged += this.OnListElementHeaderSourceChanged;
            }

            this.RefreshListElementHeader();
        }

        /// <summary>Re-runs the element header resolver (if one was configured) and updates the text.</summary>
        public void RefreshListElementHeader ()
        {
            if (m_listElementHeaderResolver != null)
            {
                this.ListElementHeaderText = m_listElementHeaderResolver();
            }
        }

        // Any change on the element refreshes the header - property-name agnostic so it also covers
        // method- and field-derived headers (e.g. a header built from two of the element's properties).
        private void OnListElementHeaderSourceChanged (object sender, PropertyChangedEventArgs e)
        {
            this.RefreshListElementHeader();
        }

        /// <summary>
        /// Forces a SourceCommitted notification without going through the EditValue setter.
        /// Used by button targets to signal that sibling property values may have changed.
        /// </summary>
        public void ForceRaiseSourceCommitted()
        {
            this.RaisePropertyChanged(SourceCommittedPropertyName);
        }

        /// <summary>
        /// Unconditionally re-reads the source value and raises PropertyChanged("EditValue")
        /// even if the cached value hasn't changed. Used by NullableEditor to force the inner
        /// editor to refresh when the outer nullable target transitions between null and non-null
        /// states (null to 0 and 0 to 0 would both appear as "no change" to SetAndRaiseIfChanged).
        /// </summary>
        public void ForceRaiseEditValueChanged()
        {
            m_editValue = m_getValue?.Invoke();
            this.RaisePropertyChanged(nameof(EditValue));
            this.UpdateIsAtDefaultValue();
        }

        public bool SetEditValue(object editValue)
        {
            bool changed = this.SetAndRaiseIfChanged(ref m_editValue, editValue, nameof(EditValue));
            if (changed)
            {
                this.UpdateIsAtDefaultValue();
            }

            return changed;
        }

        public bool ShouldEvaluateFor(string propertyPath)
        {
            return this.PropertyPathTarget == propertyPath
                || (this.AdditionalEvalTargets?.Contains(propertyPath) ?? true);
        }

        public override int GetHashCode()
        {
            return this.PropertyPathTarget.GetHashCode();
        }

        /// <summary>
        /// Generates PropertyEditTarget nodes for every public, settable property on <paramref name="sourceItem"/>.
        /// For complex reference-type properties whose current value is non-null, child targets are recursively
        /// generated and attached so the property tree can be expanded in a FlatTreeListControl.
        /// Nullable&lt;T&gt; properties get Editor="Nullable" and EditContext=NullableEditorContext.
        /// </summary>
        public static IEnumerable<PropertyEditTarget> GenerateForPropertiesOf(object sourceItem, int maxDepth = 5, params string[] limtToTheseProperties)
        {
            return GenerateForPropertiesOf(sourceItem, depth: 0, maxDepth: maxDepth, limtToTheseProperties.Select(s => new PropertyMatcher(s)).ToArray());
        }

        private static IEnumerable<PropertyEditTarget> GenerateForPropertiesOf(object sourceItem, int depth, int maxDepth, PropertyMatcher[] limitToTheseProperties)
        {
            PropertyEditTarget[] _pendingCoerceHolder = null;
            foreach (PropertyInfo prop in _GetRelevantProperties(sourceItem))
            {
                var editorAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGEditorAttribute>(prop);
                var labelAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGLabelAttribute>(prop);
                string displayName = labelAttr?.Label
                    ?? TypeMetadataExtensionRegistrar.GetAttribute<DisplayNameAttribute>(prop)?.DisplayName;
                string subtitle = labelAttr?.Subtitle;
                string[] aliases = TypeMetadataExtensionRegistrar.GetAttribute<PGAltPropertyAliasAttribute>(prop)?.AltPropertyAliases;

                // Resolve the tooltip from [PGToolTip]. When ShowName is set the display name prefixes
                // the tooltip text ("$Name: $ToolTip"); with no attribute we leave ToolTip null so the
                // target's EffectiveToolTip falls back to the display name.
                string resolvedDisplayName = displayName ?? prop.Name.ConvertToFriendlyEn();
                var toolTipAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGToolTipAttribute>(prop);
                string toolTip = toolTipAttr == null
                    ? null
                    : (toolTipAttr.ShowName ? $"{resolvedDisplayName}: {toolTipAttr.ToolTip}" : toolTipAttr.ToolTip);

                // 1. Detect Nullable<T> and route to the "Nullable" editor
                Type underlyingNullable = Nullable.GetUnderlyingType(prop.PropertyType);
                bool isNullable = underlyingNullable != null;

                // 2. Detect [PGTypeAlias] for type-converting editors (e.g. a type alias to a different editor).
                //    Ignored when [PGEditor] or Nullable unwrapping already applies.
                var aliasAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGTypeAliasAttribute>(prop);
                IPropertyGridTypeAliasing? aliasing = (aliasAttr != null && !isNullable && editorAttr == null)
                    ? (IPropertyGridTypeAliasing)Activator.CreateInstance(aliasAttr.AliasingType)
                    : null;

                string editorKey;
                object editContext = null;
                if (isNullable && editorAttr == null)
                {
                    editorKey = "Nullable";
                    editContext = new NullableEditorContext(underlyingNullable.Name, underlyingNullable);
                }
                else if (aliasing != null)
                {
                    editorKey = aliasing.AliasType.Name;
                }
                else
                {
                    editorKey = editorAttr?.Editor ?? prop.PropertyType.Name;
                }

                GetValue getter = aliasing != null
                    ? () => aliasing.ConvertToAlias(prop.GetValue(sourceItem))
                    : () => prop.GetValue(sourceItem);

                // 2b. Build setter and optional [PGCoerce] delegate. A property shown by [PGShowReadonly] with no set
                //  accessor gets no setter, which is what makes its target read only: one built anyway throws
                //  "Property set method not found" on every edit, and leaves its editor taking edits it cannot keep.
                SetValue? setter;
                Func<object, object> coerceDelegate = null;
                if (prop.SetMethod == null)
                {
                    setter = null;
                }
                else if (aliasing != null)
                {
                    setter = v => prop.SetValue(sourceItem, aliasing.ConvertFromAlias(v));
                }
                else
                {
                    var coerceAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGCoerceAttribute>(prop);
                    MethodInfo coerceMethod = coerceAttr != null
                        ? ResolveCoerceMethod(sourceItem.GetType(), coerceAttr.MemberName)
                        : null;

                    if (coerceMethod != null)
                    {
                        // Mutable holder for the PropertyEditTarget reference (set after construction)
                        var targetHolder = new PropertyEditTarget[1];
                        var coerceParams = coerceMethod.GetParameters();
                        if (coerceParams.Length == 2 && coerceParams[1].ParameterType == typeof(PropertyEditTarget))
                        {
                            coerceDelegate = v => coerceMethod.Invoke(
                                coerceMethod.IsStatic ? null : sourceItem,
                                new object[] { v, targetHolder[0] }
                            );
                        }
                        else
                        {
                            coerceDelegate = v => coerceMethod.Invoke(
                                coerceMethod.IsStatic ? null : sourceItem,
                                new object[] { v }
                            );
                        }

                        // Setter is plain - coercion is applied in EditValue before this runs
                        setter = v => prop.SetValue(sourceItem, v);
                        _pendingCoerceHolder = targetHolder;
                    }
                    else
                    {
                        _pendingCoerceHolder = null;
                        setter = v => prop.SetValue(sourceItem, CoerceValueType(v, prop.PropertyType));
                    }
                }

                // 3. Build EditContext from [PGEditContextBuilder] if present and no context was set above
                if (editContext == null)
                {
                    var ctxBuilderAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGEditContextBuilderAttribute>(prop);
                    if (ctxBuilderAttr != null)
                    {
                        editContext = _BuildEditContext(ctxBuilderAttr);
                    }
                }

                var groupAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGGroupAttribute>(prop);

                var target = new PropertyEditTarget(prop.Name, getter, setter)
                {
                    DisplayName = resolvedDisplayName,
                    Subtitle = subtitle,
                    ToolTip = toolTip,
                    IconSource = labelAttr?.IconSource,
                    IconMargin = labelAttr?.IconMargin ?? 0f,
                    GroupId = groupAttr?.GroupId,
                    Editor = editorKey,
                    EditContext = editContext,
                    AdditionalEvalTargets = aliases,
                    m_aliasing = aliasing,
                    // [PGMemberOrder] wins; fall back to core [MemberOrder] so properties positioned
                    // with [MemberOrder] share one ordering axis with [PGMemberOrder] buttons.
                    MemberSortOrder = TypeMetadataExtensionRegistrar.GetAttribute<PGMemberOrderAttribute>(prop)?.Order
                        ?? TypeMetadataExtensionRegistrar.GetAttribute<MemberOrderAttribute>(prop)?.Order,
                };

                // 3b. Complete deferred coerce holder and coercion delegate assignment
                if (_pendingCoerceHolder != null)
                {
                    _pendingCoerceHolder[0] = target;
                    _pendingCoerceHolder = null;
                    target.m_coerceValue = coerceDelegate;
                }

                // 3c. Attach ShowIf/HideIf condition info so PropertyGridManager can
                //     link conditions from the target itself (required when the PropertyGrid
                //     source is an IPropertyEditManager that delegates to a different object).
                var showIfAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGShowIfAttribute>(prop);
                var hideIfAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGHideIfAttribute>(prop);
                if (showIfAttr != null || hideIfAttr != null)
                {
                    target.PendingShowIf = showIfAttr;
                    target.PendingHideIf = hideIfAttr;
                    target.ConditionSourceItem = sourceItem;
                }

                // 4. Compute default value
                ApplyDefault(target, prop, sourceItem);

                // 4b. Detect [PGList] on list/array/collection properties and generate
                //     an expandable parent with inline editor + element children.
                var listAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGListAttribute>(prop);
                if (listAttr != null && IsListType(prop.PropertyType, out Type listElementType))
                {
                    target.Editor = "List";
                    target.IsListEditor = true;
                    target.IsExpandable = true;

                    // Capture for lambda closures
                    var capturedTarget = target;
                    var capturedProp = prop;
                    var capturedSourceItem = sourceItem;
                    var capturedElementType = listElementType;
                    var capturedListAttr = listAttr;
                    int capturedDepth = depth;
                    int capturedMaxDepth = maxDepth;

                    var listContext = new PropertyGridListContext(
                        capturedSourceItem,
                        capturedProp,
                        capturedElementType,
                        capturedListAttr,
                        () => RebuildListChildren(capturedTarget, capturedSourceItem, capturedProp, capturedElementType, capturedListAttr, capturedDepth, capturedMaxDepth, limitToTheseProperties)
                    );

                    target.EditContext = listContext;

                    // Generate initial children for existing elements
                    BuildListChildren(target, sourceItem, prop, listElementType, listAttr, depth, maxDepth, limitToTheseProperties);

                    yield return target;
                    continue;
                }

                // 5. For complex reference types, check for elevation attributes (which work even with
                // [PGEditor]), and fall back to normal sub-property recursion when no elevation is found
                // and no [PGEditor] overrides the type.
                if (!isNullable && aliasing == null && depth < maxDepth && IsComplexObjectType(prop.PropertyType))
                {
                    object? subValue = prop.GetValue(sourceItem);
                    if (subValue != null && _GetRelevantProperties(subValue).Any())
                    {
                        // Check for [PGElevateChildProperty("X")] on the property itself.
                        var elevateChildAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGElevateChildPropertyAttribute>(prop);
                        if (elevateChildAttr != null)
                        {
                            PropertyInfo? childProp = prop.PropertyType.GetProperty(elevateChildAttr.ChildPropertyName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty);
                            if (childProp != null)
                            {
                                var childCtxAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGEditContextBuilderAttribute>(childProp);
                                object childEditContext = childCtxAttr != null ? _BuildEditContext(childCtxAttr) : null;

                                var childTarget = new PropertyEditTarget(
                                    childProp.Name,
                                    () => childProp.GetValue(prop.GetValue(sourceItem)),
                                    childProp.SetMethod != null ? v => childProp.SetValue(prop.GetValue(sourceItem), CoerceValueType(v, childProp.PropertyType)) : (SetValue?)null
                                )
                                {
                                    DisplayName = _GetDisplayName(childProp, prop.Name.ConvertToFriendlyEn()),
                                    Editor = _GetEditorKey(childProp, childProp.PropertyType.Name),
                                    EditContext = childEditContext,
                                };
                                ApplyDefault(childTarget, childProp, subValue);
                                childTarget.Setup();
                                target.ElevatedChildTarget = childTarget;
                                target.IsExpandable = false;
                                target.WireUpElevatedSubObjectINPC(subValue);
                            }
                        }
                        else
                        {
                            // Check if any property of the sub-type has [PGElevateAsParent].
                            PropertyInfo? elevatedProp = prop.PropertyType
                                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty)
                                .FirstOrDefault(p => TypeMetadataExtensionRegistrar.HasAttribute<PGElevateAsParentAttribute>(p));
                            if (elevatedProp != null)
                            {
                                var elevateToParentAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGElevateAsParentAttribute>(elevatedProp);
                                PropertyInfo attributeSourceProperty = elevateToParentAttr.DeferPGAttributesToParent ? prop : elevatedProp;

                                // Resolve EditContext for the elevated target: when deferring to
                                // the parent property, reuse the already-built context; otherwise
                                // check the elevated property for its own PGEditContextBuilder.
                                object elevatedEditContext;
                                if (elevateToParentAttr.DeferPGAttributesToParent)
                                {
                                    elevatedEditContext = editContext;
                                }
                                else
                                {
                                    var elevCtxAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGEditContextBuilderAttribute>(elevatedProp);
                                    elevatedEditContext = elevCtxAttr != null ? _BuildEditContext(elevCtxAttr) : null;
                                }

                                var childTarget = new PropertyEditTarget(
                                    elevatedProp.Name,
                                    () => elevatedProp.GetValue(prop.GetValue(sourceItem)),
                                    elevatedProp.SetMethod != null ? v => elevatedProp.SetValue(prop.GetValue(sourceItem), CoerceValueType(v, elevatedProp.PropertyType)) : (SetValue?)null
                                )
                                {
                                    DisplayName = _GetDisplayName(attributeSourceProperty, $"{prop.Name.ConvertToFriendlyEn()}+{elevatedProp.Name.ConvertToFriendlyEn()}"),
                                    Editor = _GetEditorKey(attributeSourceProperty, elevatedProp.PropertyType.Name),
                                    EditContext = elevatedEditContext,
                                };
                                ApplyDefault(childTarget, elevatedProp, subValue);
                                childTarget.Setup();
                                target.ElevatedChildTarget = childTarget;
                                target.IsExpandable = false;
                                target.WireUpElevatedSubObjectINPC(subValue);
                            }
                            else if (editorAttr == null)
                            {
                                // Normal expandable sub-object - only when no [PGEditor] overrides the type.
                                target.IsExpandable = true;
                                foreach (PropertyEditTarget child in GenerateForPropertiesOf(subValue, depth + 1, maxDepth, limitToTheseProperties))
                                {
                                    child.Setup();
                                    target.InsertChild(target.Children.Count, child);
                                }
                            }
                            else if (subValue is INotifyPropertyChanged)
                            {
                                // [PGEditor] with no elevation: the template binds into
                                // sub-properties of EditValue. Wire up INPC so those writes
                                // raise SourceCommitted.
                                target.WireUpEditValueINPC(subValue);
                            }
                        }
                    }
                }

                yield return target;
            }

            string _GetDisplayName(PropertyInfo prop, string fallback)
            {
                return TypeMetadataExtensionRegistrar.GetAttribute<DisplayNameAttribute>(prop)?.DisplayName ?? fallback;
            }

            string _GetEditorKey(PropertyInfo prop, string fallback)
            {
                return TypeMetadataExtensionRegistrar.GetAttribute<PGEditorAttribute>(prop)?.Editor ?? fallback;
            }

            IEnumerable<PropertyInfo> _GetRelevantProperties(object _item)
            {
                bool showReadOnly = _item.GetType().IsTaggedWithAttribute<PGShowReadonlyAttribute>();
                return TypeMetadataExtensionRegistrar.GetOrderedProperties(
                    _item.GetType(),
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty
                ).Where(_Filter);

                bool _Filter(PropertyInfo _prop)
                {
                    if (limitToTheseProperties.Length > 0 && !limitToTheseProperties.Any(tester => tester.IsMatch(_prop)))
                    {
                        return false;
                    }

                    // Global registry hide takes priority, then [PGHidden] attribute.
                    if (TypeMetadataExtensionRegistrar.IsHidden(_prop)
                        || TypeMetadataExtensionRegistrar.HasAttribute<PGHiddenAttribute>(_prop))
                    {
                        return false;
                    }

                    // ShowIf/HideIf filtering is handled by PropertyGridManager after
                    // tree construction - targets are always generated so they can be
                    // toggled in/out without a full rebuild.

                    if (showReadOnly)
                    {
                        return true;
                    }

                    return _prop.SetMethod != null
                        || TypeMetadataExtensionRegistrar.HasAttribute<PGShowReadonlyAttribute>(_prop);
                }
            }
        }

        /// <summary>
        /// Resolves a display string from a named member on a list element. The member may be a
        /// property, a field, or a zero-parameter method - instance or static. Returns the value's
        /// ToString, or null when the member is missing, the value is null, or an instance member was
        /// asked for with no element to read from.
        /// </summary>
        internal static string ResolveDisplayMember (Type elementType, object element, string memberName)
        {
            if (elementType == null || string.IsNullOrEmpty(memberName))
            {
                return null;
            }

            const BindingFlags kFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            // 1. Property
            PropertyInfo prop = elementType.GetProperty(memberName, kFlags);
            if (prop != null)
            {
                bool isStatic = prop.GetGetMethod(true)?.IsStatic == true;
                if (!isStatic && element == null)
                {
                    return null;
                }

                return prop.GetValue(isStatic ? null : element)?.ToString();
            }

            // 2. Field
            FieldInfo field = elementType.GetField(memberName, kFlags);
            if (field != null)
            {
                if (!field.IsStatic && element == null)
                {
                    return null;
                }

                return field.GetValue(field.IsStatic ? null : element)?.ToString();
            }

            // 3. Zero-parameter method
            MethodInfo method = elementType.GetMethod(memberName, kFlags, null, Type.EmptyTypes, null);
            if (method != null)
            {
                if (!method.IsStatic && element == null)
                {
                    return null;
                }

                return method.Invoke(method.IsStatic ? null : element, null)?.ToString();
            }

            Logger.LogError($"PGList: ElementDisplayMemberName member '{memberName}' not found on '{elementType.Name}'");
            return null;
        }

        /// <summary>
        /// Evaluates a boolean member (property or method) on the source item.
        /// Methods may optionally take a single <see cref="PropertyEditTarget"/> parameter.
        /// Returns false if the member is not found or does not return a boolean.
        /// </summary>
        internal static bool EvaluateBoolMember(object sourceItem, string memberName, PropertyEditTarget target = null)
        {
            Type type = sourceItem.GetType();

            // 1. Try property (walks hierarchy via GetProperty with NonPublic)
            PropertyInfo prop = type.GetProperty(
                memberName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
            );
            if (prop != null)
            {
                object instance = (prop.GetGetMethod(true)?.IsStatic == true) ? null : sourceItem;
                return prop.GetValue(instance) is bool b && b;
            }

            // 2. Try zero-parameter method, walking base types for private methods
            MethodInfo method = _FindMethod(type, memberName, Type.EmptyTypes);

            // 3. Try one-parameter method (PropertyEditTarget)
            if (method == null)
            {
                method = _FindMethod(type, memberName, new[] { typeof(PropertyEditTarget) });
            }

            if (method != null)
            {
                object instance = method.IsStatic ? null : sourceItem;
                var parameters = method.GetParameters();
                object result;
                if (parameters.Length == 1 && parameters[0].ParameterType == typeof(PropertyEditTarget))
                {
                    result = method.Invoke(instance, new object[] { target });
                }
                else
                {
                    result = method.Invoke(instance, null);
                }

                return result is bool bResult && bResult;
            }

            Logger.LogError($"PGShowIf/PGHideIf: member '{memberName}' not found on '{type.Name}'");
            return false;
        }

        /// <summary>
        /// Walks the type hierarchy to find a method, including private methods on base classes
        /// which Type.GetMethod with NonPublic does not return for derived types.
        /// </summary>
        private static MethodInfo _FindMethod (Type type, string name, Type[] parameterTypes)
        {
            const BindingFlags kFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Type current = type;
            while (current != null && current != typeof(object))
            {
                MethodInfo method = current.GetMethod(name, kFlags | BindingFlags.DeclaredOnly, null, parameterTypes, null);
                if (method != null)
                {
                    return method;
                }

                current = current.BaseType;
            }

            return null;
        }

        /// <summary>
        /// Scans the source item's methods for [PGButton] and generates a PropertyEditTarget
        /// for each. The target's Editor is "Button", EditValue is the button label, and
        /// EditContext is an <see cref="ActionCommand"/> that invokes the method.
        ///
        /// The PropertyGrid auto-harvests buttons from the source object it is handed. When that
        /// source is an <see cref="IPropertyEditManager"/> that delegates target generation to a
        /// different inner object, the inner object's buttons are NOT seen automatically - the
        /// manager must call this for its inner object(s) and include the results in
        /// <see cref="IPropertyEditManager.GenerateEditTargets"/>.
        /// </summary>
        public static IEnumerable<PropertyEditTarget> GenerateButtonsForMethodsOf(object sourceItem)
        {
            Type type = sourceItem.GetType();
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                var buttonAttr = method.GetCustomAttribute<PGButtonAttribute>();
                if (buttonAttr == null)
                {
                    continue;
                }

                // ShowIf/HideIf filtering is handled by PropertyGridManager after
                // tree construction - button targets are always generated so they can
                // be toggled in/out without a full rebuild.

                string buttonName = !string.IsNullOrEmpty(buttonAttr.ButtonName)
                    ? buttonAttr.ButtonName
                    : method.Name.ConvertToFriendlyEn();

                var capturedMethod = method;
                var capturedItem = sourceItem;

                var target = CreateButton(
                    buttonName,
                    () => capturedMethod.Invoke(capturedMethod.IsStatic ? null : capturedItem, null),
                    method.Name
                );
                target.GroupId = method.GetCustomAttribute<PGGroupAttribute>()?.GroupId;
                target.MemberSortOrder = method.GetCustomAttribute<PGMemberOrderAttribute>()?.Order;

                // Attach ShowIf/HideIf condition info for PropertyGridManager
                var buttonShowIf = method.GetCustomAttribute<PGShowIfAttribute>();
                var buttonHideIf = method.GetCustomAttribute<PGHideIfAttribute>();
                if (buttonShowIf != null || buttonHideIf != null)
                {
                    target.PendingShowIf = buttonShowIf;
                    target.PendingHideIf = buttonHideIf;
                    target.ConditionSourceItem = sourceItem;
                }

                yield return target;
            }
        }

        /// <summary>
        /// Builds a button row for hand-assembled target lists - i.e. <see cref="IPropertyEditManager"/>
        /// implementations that construct their own targets instead of reflecting over [PGButton] methods.
        /// The result behaves exactly like a [PGButton]-generated row: <see cref="Editor"/> is "Button",
        /// the label is shown, and clicking runs <paramref name="onClick"/> then raises SourceCommitted so
        /// the grid refreshes dependent rows and fires PropertyTreeChanged.
        /// </summary>
        /// <param name="label">Button text, also used as the row display name.</param>
        /// <param name="onClick">Invoked when the button is clicked.</param>
        /// <param name="pathTarget">Optional unique key for the row; defaults to <paramref name="label"/>.</param>
        public static PropertyEditTarget CreateButton (string label, Action onClick, string pathTarget = null)
        {
            var target = new PropertyEditTarget(pathTarget ?? label, () => label, null)
            {
                DisplayName = label,
                Editor = "Button",
            };

            target.EditContext = new ActionCommand(() =>
            {
                onClick?.Invoke();
                target.ForceRaiseSourceCommitted();
            });

            return target;
        }

        /// <summary>
        /// Returns true if the source type has any properties with [PGShowIf], [PGHideIf],
        /// or methods with [PGButton] + visibility attributes. Used by PropertyGridManager
        /// to decide whether to re-evaluate visibility on property changes.
        /// </summary>
        internal static bool HasConditionalVisibility(object sourceItem)
        {
            Type type = sourceItem.GetType();

            foreach (PropertyInfo prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (TypeMetadataExtensionRegistrar.HasAttribute<PGShowIfAttribute>(prop)
                    || TypeMetadataExtensionRegistrar.HasAttribute<PGHideIfAttribute>(prop))
                {
                    return true;
                }
            }

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                if (method.GetCustomAttribute<PGButtonAttribute>() != null
                    && (method.GetCustomAttribute<PGShowIfAttribute>() != null
                        || method.GetCustomAttribute<PGHideIfAttribute>() != null))
                {
                    return true;
                }
            }

            return false;
        }

        private static MethodInfo ResolveCoerceMethod(Type type, string memberName)
        {
            foreach (MethodInfo m in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                if (m.Name != memberName)
                {
                    continue;
                }

                var parameters = m.GetParameters();
                if (parameters.Length == 1
                    || (parameters.Length == 2 && parameters[1].ParameterType == typeof(PropertyEditTarget)))
                {
                    return m;
                }
            }

            Logger.LogError($"PGCoerce: method '{memberName}' with signature (object) or (object, PropertyEditTarget) not found on '{type.Name}'");
            return null;
        }

        private static void ApplyDefault(PropertyEditTarget target, PropertyInfo prop, object sourceItem)
        {
            var overrideAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGOverrideDefaultAttribute>(prop);
            if (overrideAttr != null)
            {
                if (overrideAttr.IsMethodBased)
                {
                    // Locate the method (public or non-public, instance or static, zero parameters).
                    MethodInfo method = sourceItem?.GetType().GetMethod(
                        overrideAttr.MethodName,
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static,
                        null,
                        Type.EmptyTypes,
                        null
                    );

                    if (method != null)
                    {
                        try
                        {
                            target.m_defaultValue = method.Invoke(method.IsStatic ? null : sourceItem, null);
                            target.m_hasDefaultValue = true;
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError($"[WARNING] PGOverrideDefault method '{overrideAttr.MethodName}' threw during default value resolution", ex);
                        }
                    }
                    else
                    {
                        Logger.LogError($"[WARNING] PGOverrideDefault: method '{overrideAttr.MethodName}' not found on type '{sourceItem?.GetType().Name}'");
                    }
                }
                else
                {
                    target.m_defaultValue = overrideAttr.FixedDefaultValue;
                    target.m_hasDefaultValue = true;
                }
            }
            else
            {
                // Natural CLR default: null for reference/nullable types, default(T) for value types.
                target.m_defaultValue = prop.PropertyType.IsValueType ? Activator.CreateInstance(prop.PropertyType) : null;
                target.m_hasDefaultValue = true;
            }

            // An aliased row holds its value in the alias type, so a default in the property's own type is converted the same
            //  way, or the row would never match it, and a reset would hand the setter a type it can't convert back
            if (target.m_aliasing != null && prop.PropertyType.IsInstanceOfType(target.m_defaultValue))
            {
                target.m_defaultValue = target.m_aliasing.ConvertToAlias(target.m_defaultValue);
            }
        }

        /// <summary>
        /// A source's setter can keep something other than what it was given (a clamped number, trimmed text). One that raises
        /// PropertyChanged for it is read again then, but one that ends where it began has nothing to raise, so the row asks.
        /// Only values and text are compared, since a setter that keeps its own copy of an object hasn't changed the edit.
        /// </summary>
        private bool TakeTheValueTheSourceKept (object written)
        {
            object kept = m_getValue?.Invoke();
            if (kept is not (null or string or ValueType) || written is not (null or string or ValueType))
            {
                return false;
            }

            // An editor can write a type the property converts, and that is no change
            if (Equals(kept, kept == null ? written : CoerceValueType(written, kept.GetType())))
            {
                return false;
            }

            return this.SetAndRaiseIfChanged(ref m_editValue, kept, nameof(EditValue));
        }

        private static object CoerceValueType(object value, Type targetType)
        {
            if (value == null || targetType.IsInstanceOfType(value))
            {
                return value;
            }

            try
            {
                return Convert.ChangeType(value, targetType);
            }
            catch
            {
                return value;
            }
        }

        private static bool IsComplexObjectType(Type type)
        {
            return !type.IsValueType
                && type != typeof(string)
                && !type.IsEnum
                && !type.IsArray
                && !typeof(System.Collections.IEnumerable).IsAssignableFrom(type);
        }

        /// <summary>
        /// Returns true if the type is a supported list/array/collection type for [PGList],
        /// and outputs the element type.
        /// </summary>
        private static bool IsListType (Type type, out Type elementType)
        {
            // T[]
            if (type.IsArray)
            {
                elementType = type.GetElementType();
                return elementType != null;
            }

            // IList<T>, List<T>, ICollection<T>, IEnumerable<T>
            foreach (Type iface in type.GetInterfaces())
            {
                if (iface.IsGenericType)
                {
                    Type def = iface.GetGenericTypeDefinition();
                    if (def == typeof(IList<>) || def == typeof(ICollection<>) || def == typeof(IEnumerable<>))
                    {
                        elementType = iface.GetGenericArguments()[0];
                        return true;
                    }
                }
            }

            // Check the type itself (e.g. List<T> directly)
            if (type.IsGenericType)
            {
                Type def = type.GetGenericTypeDefinition();
                if (def == typeof(List<>) || def == typeof(IList<>) || def == typeof(ICollection<>))
                {
                    elementType = type.GetGenericArguments()[0];
                    return true;
                }
            }

            // Non-generic IList (ArrayList, etc.)
            if (typeof(System.Collections.IList).IsAssignableFrom(type))
            {
                elementType = typeof(object);
                return true;
            }

            elementType = null;
            return false;
        }

        /// <summary>
        /// Builds child PropertyEditTarget nodes for each element in a list property.
        /// Called during initial generation and on rebuild after add/remove.
        /// Cascades [PGEditor], [PGElevateChildProperty], and respects [PGElevateAsParent]
        /// on the element type so list children behave like normal complex-property rows.
        /// </summary>
        private static void BuildListChildren (
            PropertyEditTarget listParent,
            object sourceItem,
            PropertyInfo prop,
            Type elementType,
            PGListAttribute listAttr,
            int depth,
            int maxDepth,
            PropertyMatcher[] limitToTheseProperties)
        {
            object collection = prop.GetValue(sourceItem);
            if (collection == null)
            {
                return;
            }

            var listContext = listParent.EditContext as PropertyGridListContext;
            bool isSimpleType = elementType.IsValueType || elementType == typeof(string) || elementType.IsEnum;

            // ------ Read cascading attributes from the list property ------

            // [PGEditor] on the list: each element uses that editor, no recursion.
            var listEditorAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGEditorAttribute>(prop);
            string overrideEditor = listEditorAttr?.Editor;

            // [PGElevateChildProperty] on the list: elevate a named child of each element inline.
            var elevateChildAttr = (overrideEditor == null)
                ? TypeMetadataExtensionRegistrar.GetAttribute<PGElevateChildPropertyAttribute>(prop)
                : null;

            // [PGElevateAsParent] on the element type: discover once, apply to every element.
            PropertyInfo elevateAsParentProp = null;
            if (overrideEditor == null && elevateChildAttr == null && !isSimpleType && IsComplexObjectType(elementType))
            {
                elevateAsParentProp = elementType
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty)
                    .FirstOrDefault(p => TypeMetadataExtensionRegistrar.HasAttribute<PGElevateAsParentAttribute>(p));
            }

            int index = 0;
            foreach (object element in (System.Collections.IEnumerable)collection)
            {
                int capturedIndex = index;
                var capturedProp = prop;
                var capturedSource = sourceItem;

                string elementEditor = overrideEditor ?? elementType.Name;

                // For IList types, getter/setter work by index
                GetValue elemGetter;
                SetValue elemSetter = null;
                if (collection is System.Collections.IList)
                {
                    elemGetter = () =>
                    {
                        var list = capturedProp.GetValue(capturedSource) as System.Collections.IList;
                        return (list != null && capturedIndex < list.Count) ? list[capturedIndex] : null;
                    };

                    elemSetter = v =>
                    {
                        var list = capturedProp.GetValue(capturedSource) as System.Collections.IList;
                        if (list != null && capturedIndex < list.Count)
                        {
                            list[capturedIndex] = CoerceValueType(v, elementType);
                        }
                    };
                }
                else if (prop.PropertyType.IsArray)
                {
                    elemGetter = () =>
                    {
                        var arr = capturedProp.GetValue(capturedSource) as Array;
                        return (arr != null && capturedIndex < arr.Length) ? arr.GetValue(capturedIndex) : null;
                    };

                    elemSetter = v =>
                    {
                        var arr = capturedProp.GetValue(capturedSource) as Array;
                        if (arr != null && capturedIndex < arr.Length)
                        {
                            arr.SetValue(CoerceValueType(v, elementType), capturedIndex);
                        }
                    };
                }
                else
                {
                    // Non-indexed collection - read-only display of element value
                    object capturedElement = element;
                    elemGetter = () => capturedElement;
                }

                string childPath = $"{prop.Name}[{capturedIndex}]";
                var childTarget = new PropertyEditTarget(childPath, elemGetter, elemSetter)
                {
                    DisplayName = $"[{capturedIndex}]",
                    Editor = elementEditor,
                    EditContext = new PropertyGridListElementContext(listContext, capturedIndex),
                };

                // ------ Apply attribute cascading / elevation ------
                if (overrideEditor != null)
                {
                    // [PGEditor] override: custom editor handles the whole object, no recursion.
                    // Wire up INPC so sub-property edits via the template raise SourceCommitted.
                    if (element is INotifyPropertyChanged)
                    {
                        childTarget.WireUpEditValueINPC(element);
                    }
                }
                else if (elevateChildAttr != null && element != null)
                {
                    // [PGElevateChildProperty("X")] on the list property
                    PropertyInfo childProp = elementType.GetProperty(
                        elevateChildAttr.ChildPropertyName,
                        BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty
                    );

                    if (childProp != null)
                    {
                        _ElevatePropertyForListElement(childTarget, element, elementType, childProp, elemGetter, capturedProp, capturedSource, capturedIndex);
                    }
                }
                else if (elevateAsParentProp != null && element != null)
                {
                    // Element type has [PGElevateAsParent] on one of its properties
                    _ElevatePropertyForListElement(childTarget, element, elementType, elevateAsParentProp, elemGetter, capturedProp, capturedSource, capturedIndex);
                }
                else if (!isSimpleType && element != null && IsComplexObjectType(elementType))
                {
                    // Normal complex type: recurse into sub-properties
                    var subProps = TypeMetadataExtensionRegistrar.GetOrderedProperties(
                        elementType,
                        BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty
                    ).Where(p => p.SetMethod != null || p.GetCustomAttribute<PGShowReadonlyAttribute>() != null);

                    if (subProps.Any())
                    {
                        childTarget.IsExpandable = true;
                        foreach (PropertyEditTarget subChild in GenerateForPropertiesOf(element, depth + 1, maxDepth, limitToTheseProperties))
                        {
                            subChild.Setup();
                            childTarget.InsertChild(childTarget.Children.Count, subChild);
                        }
                    }
                }

                // ------ Element header: fill the otherwise-blank value column with a member-resolved label ------
                if (!string.IsNullOrEmpty(listAttr.ElementDisplayMemberName) && element != null)
                {
                    object capturedElement = element;
                    Type capturedHeaderType = elementType;
                    string capturedMember = listAttr.ElementDisplayMemberName;
                    childTarget.ConfigureListElementHeader(
                        capturedElement,
                        () => ResolveDisplayMember(capturedHeaderType, capturedElement, capturedMember),
                        listAttr.ElementDisplayMemberVisibility
                    );
                }

                childTarget.Setup();
                listParent.InsertChild(listParent.Children.Count, childTarget);
                ++index;
            }
        }

        /// <summary>
        /// Creates an elevated child target for a list element, making the element row non-expandable
        /// with the elevated property's editor shown inline. Handles struct write-back through the
        /// list when the element type is a value type.
        /// </summary>
        private static void _ElevatePropertyForListElement (
            PropertyEditTarget elementTarget,
            object element,
            Type elementType,
            PropertyInfo elevatedProp,
            GetValue elemGetter,
            PropertyInfo listProp,
            object sourceItem,
            int elementIndex)
        {
            var capturedProp = elevatedProp;
            var capturedElemGetter = elemGetter;
            var capturedListProp = listProp;
            var capturedSource = sourceItem;
            int capturedIndex = elementIndex;

            GetValue elevatedGetter = () =>
            {
                object elem = capturedElemGetter();
                return elem != null ? capturedProp.GetValue(elem) : null;
            };

            SetValue elevatedSetter = null;
            if (capturedProp.SetMethod != null)
            {
                if (elementType.IsValueType)
                {
                    // Struct: read from list, modify property, write back
                    elevatedSetter = v =>
                    {
                        object collection = capturedListProp.GetValue(capturedSource);
                        if (collection is System.Collections.IList list && capturedIndex < list.Count)
                        {
                            object elem = list[capturedIndex];
                            capturedProp.SetValue(elem, CoerceValueType(v, capturedProp.PropertyType));
                            list[capturedIndex] = elem;
                        }
                    };
                }
                else
                {
                    elevatedSetter = v =>
                    {
                        object elem = capturedElemGetter();
                        if (elem != null)
                        {
                            capturedProp.SetValue(elem, CoerceValueType(v, capturedProp.PropertyType));
                        }
                    };
                }
            }

            string elevatedEditor = TypeMetadataExtensionRegistrar.GetAttribute<PGEditorAttribute>(capturedProp)?.Editor
                ?? capturedProp.PropertyType.Name;

            var ctxBuilderAttr = TypeMetadataExtensionRegistrar.GetAttribute<PGEditContextBuilderAttribute>(capturedProp);
            object elevatedEditContext = ctxBuilderAttr != null ? _BuildEditContext(ctxBuilderAttr) : null;

            var elevatedTarget = new PropertyEditTarget(capturedProp.Name, elevatedGetter, elevatedSetter)
            {
                DisplayName = capturedProp.Name.ConvertToFriendlyEn(),
                Editor = elevatedEditor,
                EditContext = elevatedEditContext,
            };

            ApplyDefault(elevatedTarget, capturedProp, element);
            elevatedTarget.Setup();
            elementTarget.ElevatedChildTarget = elevatedTarget;
            elementTarget.IsExpandable = false;

            if (element is INotifyPropertyChanged)
            {
                elementTarget.WireUpElevatedSubObjectINPC(element);
            }
        }

        /// <summary>
        /// Rebuilds the child targets of a list parent after an add/remove/reorder.
        /// Clears existing children and regenerates from the current collection state.
        /// </summary>
        internal static void RebuildListChildren (
            PropertyEditTarget listParent,
            object sourceItem,
            PropertyInfo prop,
            Type elementType,
            PGListAttribute listAttr,
            int depth,
            int maxDepth,
            PropertyMatcher[] limitToTheseProperties)
        {
            // Teardown and remove existing children
            var existingChildren = listParent.Children.OfType<PropertyEditTarget>().ToList();
            foreach (var child in existingChildren)
            {
                child.Teardown();
                listParent.RemoveChild(child);
            }

            // Rebuild
            BuildListChildren(listParent, sourceItem, prop, elementType, listAttr, depth, maxDepth, limitToTheseProperties);

            // Signal that the source has been modified
            listParent.ForceRaiseSourceCommitted();
        }

        private static object _BuildEditContext(PGEditContextBuilderAttribute attr)
        {
            if (!TypeIdRegistrar.TryGetType(attr.TypeId, out Type contextType))
            {
                Logger.LogError($"PGEditContextBuilder: TypeId '{attr.TypeId}' not found in TypeIdRegistrar. Ensure the assembly containing this type has been registered.");
                return null;
            }

            try
            {
                Json parsed = JsonHelper.ParseText(attr.Json);
                if (parsed.HasErrors)
                {
                    Logger.LogError($"PGEditContextBuilder: Failed to parse JSON for TypeId '{attr.TypeId}': {parsed.GetErrorReport()}");
                    return null;
                }

                object context = JsonHelper.BuildObjectForJson(contextType, parsed);
                if (parsed.HasErrors)
                {
                    Logger.LogError($"PGEditContextBuilder: Part of the JSON for TypeId '{attr.TypeId}' could not be read: {parsed.GetErrorReport()}");
                }

                return context;
            }
            catch (Exception ex)
            {
                Logger.LogError($"PGEditContextBuilder: Failed to deserialize JSON for TypeId '{attr.TypeId}'", ex);
                return null;
            }
        }

        public void TakeOn(PropertyEditTarget target)
        {
            // Intentionally empty - merging of duplicate targets not yet implemented.
        }

        public void Setup()
        {
            if (this.DisplayName.IsNullOrEmpty())
            {
                this.DisplayName = this.PropertyPathTarget.ConvertToFriendlyEn();
            }

            if (this.EditValue == null)
            {
                m_editValue = m_getValue?.Invoke();
            }

            this.UpdateIsAtDefaultValue();
        }

        private void UpdateIsAtDefaultValue()
        {
            if (m_elevatedChildTarget != null)
            {
                this.IsAtDefaultValue = m_elevatedChildTarget.IsAtDefaultValue;
                return;
            }

            this.IsAtDefaultValue = !m_hasDefaultValue || object.Equals(m_editValue, m_defaultValue);
        }

        private void OnElevatedChildPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IsAtDefaultValue))
            {
                this.IsAtDefaultValue = m_elevatedChildTarget.IsAtDefaultValue;
            }
        }

        /// <summary>
        /// When the sub-object behind an elevated child implements INotifyPropertyChanged,
        /// subscribe so that external changes to the elevated property automatically recache
        /// without requiring the top-level source to fire PropertyChanged.
        /// </summary>
        internal void WireUpElevatedSubObjectINPC (object subObject)
        {
            if (m_elevatedSubObject != null)
            {
                m_elevatedSubObject.PropertyChanged -= this.OnElevatedSubObjectPropertyChanged;
            }

            m_elevatedSubObject = subObject as INotifyPropertyChanged;
            if (m_elevatedSubObject != null)
            {
                m_elevatedSubObject.PropertyChanged += this.OnElevatedSubObjectPropertyChanged;
            }
        }

        private void OnElevatedSubObjectPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            if (m_elevatedChildTarget != null && m_elevatedChildTarget.ShouldEvaluateFor(e.PropertyName))
            {
                m_elevatedChildTarget.RecacheEditValue();
                this.UpdateIsAtDefaultValue();

                // Mirror the WireUpEditValueINPC handler: external writes to the
                // elevated sub-object must raise SourceCommitted so PropertyGrid
                // re-runs UpdateConditionalVisibility for PGShowIf/PGHideIf predicates
                // that depend on this value.
                this.RaisePropertyChanged(SourceCommittedPropertyName);
            }
        }

        /// <summary>
        /// When a [PGEditor] overrides a complex object, the editor template binds into
        /// sub-properties of EditValue directly. Subscribe to the object's INPC so that
        /// sub-property writes raise SourceCommitted and the PropertyGrid knows something changed.
        /// </summary>
        internal void WireUpEditValueINPC (object editValue)
        {
            if (m_editValueINPC != null)
            {
                m_editValueINPC.PropertyChanged -= this.OnEditValueSubPropertyChanged;
            }

            m_editValueINPC = editValue as INotifyPropertyChanged;
            if (m_editValueINPC != null)
            {
                m_editValueINPC.PropertyChanged += this.OnEditValueSubPropertyChanged;
            }
        }

        private void OnEditValueSubPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            this.RaisePropertyChanged(SourceCommittedPropertyName);
        }

        /// <summary>
        /// Cleans up event subscriptions when this target is being discarded (e.g. during
        /// PropertyGridManager.RebuildEditTargets). Call on every target before clearing the tree.
        /// </summary>
        public void Teardown ()
        {
            if (m_elevatedSubObject != null)
            {
                m_elevatedSubObject.PropertyChanged -= this.OnElevatedSubObjectPropertyChanged;
                m_elevatedSubObject = null;
            }

            if (m_editValueINPC != null)
            {
                m_editValueINPC.PropertyChanged -= this.OnEditValueSubPropertyChanged;
                m_editValueINPC = null;
            }

            if (m_listElementHeaderSource != null)
            {
                m_listElementHeaderSource.PropertyChanged -= this.OnListElementHeaderSourceChanged;
                m_listElementHeaderSource = null;
            }
        }


        // ======================[ SubClasses ]========================================================

        internal struct PropertyMatcher
        {
            private static Regex kIsRegex = new Regex(@"[^\p{L}]");
            private Regex? m_regexMatch;
            private string? m_basicStringSearch; 
            public PropertyMatcher(string propertySearch)
            {
                if (kIsRegex.IsMatch(propertySearch))
                {
                    m_regexMatch = new Regex(propertySearch);
                }
                else
                {
                    m_basicStringSearch = propertySearch;
                }
            }

            public bool IsMatch(PropertyInfo property)
            {
                if (m_regexMatch != null)
                {
                    return m_regexMatch.IsMatch(property.Name);
                }
                return property.Name.Equals(m_basicStringSearch!);
            }
        }

    }
}
