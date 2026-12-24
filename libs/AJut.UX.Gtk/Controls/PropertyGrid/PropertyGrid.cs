namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using AJut.Storage;
    using AJut.UX.CodeBinding;
    using AJut.UX.PropertyInteraction;

    // ===========[ PropertyGrid ]===============================================
    // Reflection-based property editor: give it an object (or several) and it shows a row per
    // public property, each with an editor picked by the property's editor key. Complex
    // sub-objects are expandable rows whose children are their properties.
    //
    // This is the GTK view only. Everything that never touches a widget (building the rows from
    // the source, following its edits, the PG* attributes, ShowIf/HideIf, list editing, teardown,
    // selection by source object, reordering list elements) is AJut.UX's PropertyGridController,
    // the same one every other stack's grid runs on. The rows are a FlatTreeListView, and what is
    // in one is a PropertyGridRow.
    //
    // Editors come from Editors (a PropertyGridEditorRegistry), the GTK counterpart of
    // PropertyGridTemplateSelector. Nullable, Button and List rows have built-in editors; call
    // Editors.RegisterStandardEditors() for strings, booleans, numbers and enums as well.
    //
    // The label splitter (PropertyGrid.LabelSplitter.cs) sizes the label column the way it does on
    // the other stacks: drag the line over the label and editor boundary, or double click it to fit.
    //
    // GTK holds the grid's tree for as long as it holds the grid, and with the tree everything its
    // C# half reaches. Nothing there may lead back to the grid while it is out of a window, or a
    // grid that is dropped is never collected:
    //  - each row holds the grid weakly;
    //  - the tree's row factory and drag check go through TreeHooks, which holds the grid weakly,
    //    and the grid listens to the tree's events only while it is in a window;
    //  - the tree is only given the rows while the grid is in a window, since every row's target
    //    reaches the grid through the controller following it. Back in a window the grid gives them
    //    back, as the controller has them after catching up, with the selection kept.
    //
    // The controller is reflection based, so the grid passes its RequiresUnreferencedCode and
    // RequiresDynamicCode on to the app: an app that trims is warned where it sets SingleItemSource
    // or ItemsSource, with what to keep, instead of the warning stopping inside AJut. That is the
    // one place an app hands the grid a type to reflect over; everything else the grid does with
    // the controller works on what that source built, and says so in a suppression. Those two take
    // an object, which no annotation can keep members through, so SetSingleItemSource<T> and
    // SetItemsSource<T> are the trim-safe way in: their T carries [DynamicallyAccessedMembers(All)],
    // and the trimmer keeps the shown type's members from the call.
    [GObject.Subclass<CustomWidget>]
    public partial class PropertyGrid : CustomWidget, IPropertyGridHost
    {
        private readonly FlatTreeListView m_tree = FlatTreeListView.New();
        private readonly HashSet<PropertyGridRow> m_liveRows = new HashSet<PropertyGridRow>();
        private PropertyGridController m_controller;
        private double m_labelColumnWidth = Double.NaN;
        private IEnumerable m_itemsSource;
        private object m_singleItemSource;
        private bool m_isAttached;

        // The row selected when the grid left its window, selected again when it comes back
        private PropertyEditTarget m_selectedWhenDetached;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes an empty grid, with no editors registered but the built-in ones</summary>
        public static PropertyGrid New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
        partial void Initialize ()
        {
            m_controller = new PropertyGridController(this);
            m_controller.PropertyTreeChanged += this.OnControllerPropertyTreeChanged;

            // 1. The tree. The WinUI3 grid's rows have no margin before them, its tree has no fill or outline of its own, and each row
            //  marks its selection on its label (see PropertyGridRow).
            var hooks = new TreeHooks(this);
            m_tree.SelectionMode = eFlatTreeSelectionMode.Single;
            m_tree.IsDragDropReorderEnabled = true;
            m_tree.CanDragItem = hooks.CanDragRow;
            m_tree.CanDropItem = PropertyGridController.CanDropItem;
            m_tree.RowContentFactory = hooks.CreateRowContent;
            m_tree.DragGhostTextFactory = ReadDragGhostText;
            m_tree.RowContentInset = 0.0;
            m_tree.ListBackgroundColorKey = null;
            m_tree.ListBorderColorKey = null;
            m_tree.DrawsRowSelection = false;
            m_tree.SetParent(this);

            // 2. The keys for a row's menu, once whatever has the keyboard has had no use for them: an entry has a menu of its own
            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.OnKeyPressed += WeakRelay.For<PropertyGrid, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnGridKeyPressed);
            this.AddController(keys);

            this.InitializeLabelSplitter();
            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised whenever any property in the tree is edited through the grid</summary>
        public event EventHandler<EventArgs> PropertyTreeChanged;

        /// <summary>Raised whenever the selected row changes</summary>
        public event EventHandler<EventArgs> SelectedTargetChanged;

        /// <summary>
        /// Raised when the source object behind the selected row changes. Moving between two rows inside the same
        /// list element's subtree resolves to the same element, so it does not fire then.
        /// </summary>
        public event EventHandler<EventArgs> SelectedSourceObjectChanged;

        // Into a window, ahead of the tree: catch up, give the tree the rows again with the selection as it was, then listen, so
        //  putting the rows back raises no selection events of its own
        private void OnOwnRealize (Gtk.Widget sender, EventArgs e)
        {
            m_isAttached = true;
            m_controller.OnAttached();
            this.ShowRootItemsInTree();
            if (m_selectedWhenDetached != null)
            {
                m_tree.TrySelectItemForSource(m_selectedWhenDetached, scrollIntoView: false);
                m_selectedWhenDetached = null;
            }

            this.ListenToTree(true);
        }

        // Out of its window, again ahead of the tree. The grid stops following the source, so that a long lived one does not keep it,
        //  and takes the rows out of the tree (see the class comment). The tree lets go of them first: taking them while it still
        //  shows them would change GTK's list as the window is being taken apart, which the tree says why not to do.
        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e)
        {
            m_isAttached = false;
            m_selectedWhenDetached = this.SelectedTarget;
            this.EndLabelSplitterDrag();
            this.HideLabelSplitter();
            this.ListenToTree(false);
            m_controller.OnDetached();
            m_tree.Detach();
            m_tree.RootItemsSource = null;
        }

        private void OnControllerPropertyTreeChanged (object sender, EventArgs e)
        {
            this.PropertyTreeChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnTreeSelectionChanged (object sender, SelectionChange<FlatTreeItem> e)
        {
            this.SelectedTargetChanged?.Invoke(this, EventArgs.Empty);
            if (m_controller.OnSelectedTargetChanged(this.SelectedTarget))
            {
                this.SelectedSourceObjectChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
        private void OnTreeDragDropReorderRequested (object sender, FlatTreeReorderEventArgs e)
        {
            PropertyGridController.TryHandleReorder(e);
        }

        // The menu key, or Shift+F10 on a keyboard without one, opens the selected row's menu
        private static bool OnGridKeyPressed (PropertyGrid self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            bool isMenuKey = (e.Keyval == Gdk.Constants.KEY_Menu)
                || ((e.Keyval == Gdk.Constants.KEY_F10) && ((e.State & Gdk.ModifierType.ShiftMask) != 0));

            return isMenuKey && (self.FindLiveRow(self.m_tree.SelectedItem)?.ShowMenu() == true);
        }

        // ===========[ Properties ]============================================
        /// <summary>One object to edit. Setting it clears <see cref="ItemsSource"/>.</summary>
        public object SingleItemSource
        {
            get => m_singleItemSource;

            [RequiresUnreferencedCode(PropertyGridTrimming.kMessage)]
            [RequiresDynamicCode(PropertyGridTrimming.kListMessage)]
            set
            {
                if (ReferenceEquals(m_singleItemSource, value))
                {
                    return;
                }

                if (value != null)
                {
                    this.ItemsSource = null;
                }

                m_singleItemSource = value;
                m_controller.OnSingleItemSourceChanged(value);
            }
        }

        /// <summary>Several objects to edit together. An observable collection is followed. Setting it clears <see cref="SingleItemSource"/>.</summary>
        public IEnumerable ItemsSource
        {
            get => m_itemsSource;

            [RequiresUnreferencedCode(PropertyGridTrimming.kMessage)]
            [RequiresDynamicCode(PropertyGridTrimming.kListMessage)]
            set
            {
                if (ReferenceEquals(m_itemsSource, value))
                {
                    return;
                }

                if (value != null)
                {
                    this.SingleItemSource = null;
                }

                m_itemsSource = value;
                m_controller.OnItemsSourceChanged(value);
            }
        }

        /// <summary>
        /// Makes the whole grid read-only: no editor takes edits, button rows and a list's add button are disabled, list
        /// elements show no remove button and can't be dragged to reorder, and nothing offers "Set to default". Rows
        /// still expand, collapse and select. Changing it builds the shown rows again.
        /// </summary>
        public bool IsReadOnly
        {
            get => m_controller.IsReadOnly;
            set
            {
                if (m_controller.IsReadOnly == value)
                {
                    return;
                }

                // Every row reads it as it is built, which is when its editors are made and its
                // commands bound, so the shown rows are built again rather than patched
                m_controller.IsReadOnly = value;
                m_tree.ReloadRowContent();
            }
        }

        /// <summary>The editor factories, by editor key</summary>
        public PropertyGridEditorRegistry Editors { get; } = new PropertyGridEditorRegistry();

        /// <summary>The manager that builds the rows from the source</summary>
        public PropertyGridManager Manager => m_controller.Manager;

        /// <summary>How deep sub-objects are expanded into rows</summary>
        public int MaxRecursionDepth
        {
            get => m_controller.Manager.MaxRecursionDepth;
            set => m_controller.Manager.MaxRecursionDepth = value;
        }

        /// <summary>Pixels of indent per depth</summary>
        public double TreeDepthIndentSize
        {
            get => m_tree.TreeDepthIndentSize;
            set => m_tree.TreeDepthIndentSize = value;
        }

        /// <summary>Space between rows, in pixels</summary>
        public double RowSpacing
        {
            get => m_tree.RowSpacing;
            set => m_tree.RowSpacing = value;
        }

        /// <summary>A fixed row height, or NaN (the default) for rows sized to their editors</summary>
        public double FixedRowHeight
        {
            get => m_tree.FixedRowHeight;
            set => m_tree.FixedRowHeight = value;
        }

        /// <summary>
        /// Width of the label column in pixels, so every row's editor starts at the same x whatever its depth; NaN
        /// (the default) sizes each label to its text. The label splitter sets it.
        /// </summary>
        public double LabelColumnWidth
        {
            get => m_labelColumnWidth;
            set
            {
                m_labelColumnWidth = value;
                foreach (PropertyGridRow row in m_liveRows)
                {
                    row.ApplyLabelColumnWidth(value);
                }
            }
        }

        /// <summary>Where each property's tooltip shows; on its name by default. Rows take it as they are built, so set it before the source.</summary>
        public ePropertyToolTipPlacement PropertyToolTipPlacement { get; set; } = ePropertyToolTipPlacement.PropertyNameOnly;

        /// <summary>The element count text on a list row; {0} is the count</summary>
        public string ListElementCountFormat { get; set; } = "Elements ({0})";

        /// <summary>Space around each row's label and editor</summary>
        public AJutButton.ButtonPadding ElementPadding { get; set; } = new AJutButton.ButtonPadding(3, 2, 3, 2);

        /// <summary>The row selected now, or null. Setting it selects that row, expanding its ancestors, and scrolls to it.</summary>
        public PropertyEditTarget SelectedTarget
        {
            get => m_tree.SelectedItem?.Source as PropertyEditTarget;
            set
            {
                if (value == null)
                {
                    m_tree.SetSelection(null);
                    return;
                }

                m_tree.TrySelectItemForSource(value, scrollIntoView: true);
            }
        }

        /// <summary>The source object (list element) behind the selected row, or null</summary>
        public object SelectedSourceObject
        {
            [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
            [UnconditionalSuppressMessage("AOT", "IL3050", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
            get => PropertyGridController.ResolveSourceObject(this.SelectedTarget);
        }

        /// <summary>The tree the rows are in, for tests to work</summary>
        internal FlatTreeListView Tree => m_tree;

        /// <summary>What is in every row there is a widget for right now</summary>
        internal IReadOnlyCollection<PropertyGridRow> LiveRows => m_liveRows;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Shows <paramref name="source"/>, the same as setting <see cref="SingleItemSource"/>, and keeps the members of
        /// <typeparamref name="T"/> the grid reads in an app that trims. SingleItemSource takes an object, so the trimmer
        /// can't tell which type the grid reads, and under full trimming it removes the properties nothing else uses:
        /// their rows never show, even with [DynamicallyAccessedMembers] on the type. A sub-object or list element type
        /// the grid expands isn't covered by T; keep its members with
        /// [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(...))] on the method that calls this.
        /// </summary>
        [RequiresDynamicCode(PropertyGridTrimming.kListMessage)]
        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kTypeParameterKeepsTheMembers)]
        public void SetSingleItemSource<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> (T source)
        {
            this.SingleItemSource = source;
        }

        /// <summary>
        /// Shows <paramref name="items"/>, the same as setting <see cref="ItemsSource"/>, and keeps the members of
        /// <typeparamref name="T"/> the grid reads in an app that trims, for the same reason as
        /// <see cref="SetSingleItemSource{T}"/>. An item of a type derived from T, and a sub-object or list element type
        /// the grid expands, aren't covered by T; keep their members with
        /// [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(...))] on the method that calls this.
        /// </summary>
        [RequiresDynamicCode(PropertyGridTrimming.kListMessage)]
        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kTypeParameterKeepsTheMembers)]
        public void SetItemsSource<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> (IEnumerable<T> items)
        {
            this.ItemsSource = items;
        }

        /// <summary>Selects the row for a list element instance, by reference. False when no row shows it.</summary>
        public bool TrySelectSourceObject (object sourceObject)
        {
            if (sourceObject == null)
            {
                return false;
            }

            PropertyEditTarget match = m_controller.FindTargetForSourceObject(sourceObject);
            return (match != null) && m_tree.TrySelectItemForSource(match, scrollIntoView: true);
        }

        /// <summary>
        /// Writes text still being typed in a row, the way it is written when the keyboard leaves the row's editor: read, coerced,
        /// and set on every item the grid shows. Text that can't be read stays as typed, and writes nothing. The keyboard, the
        /// cursor, and the selection stay where they are, and with nothing typed, nothing is written or raised.
        /// </summary>
        /// <remarks>
        /// Call it before saving wherever nothing moves the keyboard first: in a save shortcut's handler, before the grid's page is
        /// taken out, or before the app quits. The grid never calls it itself, so a dialog that is canceled writes nothing.
        /// </remarks>
        public void CommitPendingEdit ()
        {
            var window = this.GetRoot() as Gtk.Window;
            for (Gtk.Widget at = window?.GetFocus(); at != null; at = at.GetParent())
            {
                // An EditableTextBlock writes each key as it is typed, and closes its edit when the keyboard leaves
                if (at is EditableTextBlock)
                {
                    return;
                }

                if (at == this)
                {
                    PendingText.Write(window);
                    return;
                }
            }
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            m_tree.Measure(orientation, forSize, out minimum, out natural, out _, out _);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline) => m_tree.Allocate(width, height, baseline, null);

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            this.SnapshotChild(m_tree, snapshot);
            this.SnapshotLabelSplitter(snapshot);
        }

        // ===========[ IPropertyGridHost Implementations ]=====================
        // Out of a window the tree is given nothing (see the class comment); coming back gives it the controller's rows
        void IPropertyGridHost.ShowRootItems (IReadOnlyList<IObservableTreeNode> rootItems)
        {
            if (m_isAttached)
            {
                this.ShowRootItemsInTree();
            }
        }

        // ===========[ Helper Methods ]========================================
        // The tree is only rebuilt when it would show something new: a catch-up that rebuilt the rows has given them already
        private void ShowRootItemsInTree ()
        {
            if (!ReferenceEquals(m_tree.RootItemsSource, m_controller.RootItems))
            {
                m_tree.RootItemsSource = m_controller.RootItems;
            }
        }

        // The handlers come off first either way, so listening twice is the same as once
        private void ListenToTree (bool listen)
        {
            m_tree.DragDropReorderRequested -= this.OnTreeDragDropReorderRequested;
            m_tree.SelectionChanged -= this.OnTreeSelectionChanged;
            if (listen)
            {
                m_tree.DragDropReorderRequested += this.OnTreeDragDropReorderRequested;
                m_tree.SelectionChanged += this.OnTreeSelectionChanged;
            }
        }

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
        private bool CanDragRow (IObservableTreeNode node) => m_controller.CanDragRow(node);

        // A dragged list element is named by its row's name, rather than by the edit target's type. Static, so the tree holds nothing
        //  that leads back to the grid.
        private static string ReadDragGhostText (FlatTreeItem item) => (item.Source as PropertyEditTarget)?.DisplayName;

        private PropertyGridRow FindLiveRow (FlatTreeItem item)
        {
            foreach (PropertyGridRow row in m_liveRows)
            {
                if ((item != null) && (row.Item == item))
                {
                    return row;
                }
            }

            return null;
        }

        /// <summary>Counts a row in, so that a change of the label column's width reaches it, until <see cref="OnRowTornDown"/></summary>
        internal void OnRowBuilt (PropertyGridRow row) => m_liveRows.Add(row);

        internal void OnRowTornDown (PropertyGridRow row) => m_liveRows.Remove(row);

        /// <summary>
        /// The editor for a target: a registered one wins, then a built-in one, then Default. A button row or a list header has no
        /// setter of its own, so those follow the grid's read-only state alone, and value editors get CanEdit's answer.
        /// </summary>
        internal Gtk.Widget CreateEditor (PropertyEditTarget target, BindingSet bindings)
        {
            bool isReadOnly = !PropertyGridRowRules.CanEdit(target, this.IsReadOnly);
            string key = PropertyGridRowRules.GetEditorKey(target, this.Editors.IsRegistered);
            if (this.Editors.TryGet(key, out PropertyEditorFactory factory))
            {
                return factory(target, bindings, isReadOnly);
            }

            switch (PropertyGridRowRules.GetBuiltInEditor(target, this.Editors.IsRegistered))
            {
                case eBuiltInPropertyEditor.Nullable: return new NullableEditor(this, target, bindings, isReadOnly).View;
                case eBuiltInPropertyEditor.Button: return CreateButtonEditor(target, bindings, this.IsReadOnly);
                case eBuiltInPropertyEditor.List: return this.CreateListEditor(target, bindings);
            }

            return this.Editors.Default?.Invoke(target, bindings, isReadOnly);
        }

        private static Gtk.Widget CreateButtonEditor (PropertyEditTarget target, BindingSet bindings, bool isGridReadOnly)
        {
            AJutButton button = AJutButton.New();
            button.Title = target.EditValue?.ToString() ?? target.DisplayName ?? String.Empty;

            // A bound command enables its button whenever it can execute, so a read-only grid
            // leaves it unbound and the button disabled
            if (isGridReadOnly)
            {
                button.SetSensitive(false);
            }
            else if (target.EditContext is System.Windows.Input.ICommand command)
            {
                bindings.BindCommand(button, command);
            }

            return button;
        }

        private Gtk.Widget CreateListEditor (PropertyEditTarget target, BindingSet bindings)
        {
            // WinUI3's: the count in the row's text, faded, and an add button at least 24 square
            const double kCountOpacity = 0.7;
            const int kAddButtonMinSize = 24;
            const int kSpacing = 6;

            Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, kSpacing);
            Gtk.Label count = PropertyGridRow.CreateText();
            count.SetOpacity(kCountOpacity);
            row.Append(count);

            if (target.EditContext is PropertyGridListContext listContext)
            {
                string format = this.ListElementCountFormat;
                bindings.BindLabel(count, listContext, nameof(PropertyGridListContext.ElementCount), _ReadCount);
                if (listContext.CanAdd)
                {
                    AJutButton add = CreateGlyphButton("+", "Add element", kAddButtonMinSize);
                    if (this.IsReadOnly)
                    {
                        add.SetSensitive(false);
                    }
                    else
                    {
                        bindings.BindCommand(add, listContext.AddCommand);
                    }

                    row.Append(add);
                }

                string _ReadCount () => String.Format(format, listContext.ElementCount);
            }

            return row;
        }

        /// <summary>A glyph button in a row (add, remove): padded 2 by 4 and at least minSize square, as WinUI3's are</summary>
        internal static AJutButton CreateGlyphButton (string glyph, string toolTip, int minSize)
        {
            AJutButton button = AJutButton.New();
            button.Title = glyph;
            button.Padding = new AJutButton.ButtonPadding(4, 2, 4, 2);
            button.SetTooltipText(toolTip);
            button.SetAccessibleName(toolTip);
            button.SetSizeRequest(minSize, minSize);
            button.SetValign(Gtk.Align.Center);
            return button;
        }

        // ===========[ Subclasses/structs ]====================================
        // What the tree calls back into the grid for. GTK holds the tree and the tree holds these, so they hold the grid weakly.
        private sealed class TreeHooks
        {
            private readonly WeakReference<PropertyGrid> m_grid;

            public TreeHooks (PropertyGrid grid)
            {
                m_grid = new WeakReference<PropertyGrid>(grid);
            }

            public bool CanDragRow (IObservableTreeNode node) => m_grid.TryGetTarget(out PropertyGrid grid) && grid.CanDragRow(node);

            public Gtk.Widget CreateRowContent (FlatTreeItem item)
            {
                return m_grid.TryGetTarget(out PropertyGrid grid) ? PropertyGridRow.New(grid, item) : null;
            }
        }
    }
}
