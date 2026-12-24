namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    /// <summary>How many rows a <see cref="FlatTreeListView"/> lets the user select</summary>
    public enum eFlatTreeSelectionMode
    {
        /// <summary>Rows cannot be selected</summary>
        None,

        /// <summary>One row at a time</summary>
        Single,

        /// <summary>Any number of rows, each click toggling one</summary>
        Multi,

        /// <summary>Any number of rows the desktop way: a click selects one, Ctrl+click toggles, Shift+click selects a range</summary>
        Extended,
    }

    // ===========[ FlatTreeListView ]===========================================
    // A tree shown as a flat list of rows: the GTK view over AJut.UX's FlatTreeItem (expand and
    // collapse, indent, visible versus hidden children) and AJut.Core's ObservableFlatTreeStore
    // (the visible rows in order). The rows are a Gtk.ListView's, which only makes the ones
    // around what shows, about 200 of them.
    //
    // Gtk.TreeListModel and Gtk.TreeExpander are the obvious GTK choice and are not used: they keep
    // an expansion state of their own, which would fight FlatTreeItem's (and through it
    // IExpandableNode's). The flat store already is the tree's flattened form, so a plain list over
    // it does exactly what the other stacks' trees do, with the same models.
    //
    // The store reports an expand or collapse one row at a time, synchronously, each event's index
    // correct against the rows right after the previous event (a collapse removes at the same index
    // over and over). So each event is applied to GTK's list model the moment it arrives. Collecting
    // them and applying the set afterward would be wrong.
    //
    // GTK keeps its list model, and through it every row's item. A shown item reaches the store, and
    // the store reaches the tree through its event, so a tree that followed its store for good could
    // never be let go. Out of a window its rows are therefore empty, with their content torn down,
    // and it doesn't follow the store or the root items. Back in one it catches up and builds its rows
    // again, with the selection and the scroll position as they were. A page of a Gtk.Stack that
    // isn't showing is still in its window, and keeps its rows.
    //
    // The items follow their nodes for as long as Root or RootItemsSource is set, so set it to null
    // when the nodes outlive the tree.
    [GObject.Subclass<CustomWidget>]
    public partial class FlatTreeListView : CustomWidget
    {
        // The inset of the WinUI3 tree's rows inside its list (AJut_FlatTree_ListViewItemStyle's content margin). The shared drop
        //  math is made for it.
        private const double kDefaultRowContentInset = 6.0;
        private const int kListBorderThickness = 1;
        private const string kListClass = "ajut-flat-tree";

        private readonly ObservableFlatTreeStore<FlatTreeItem> m_store = new ObservableFlatTreeStore<FlatTreeItem>();
        private readonly Gio.ListStore m_rowItems = Gio.ListStore.New(FlatTreeRowItem.GetGType());
        private readonly Gtk.SignalListItemFactory m_rowFactory = Gtk.SignalListItemFactory.New();
        private readonly Gtk.ScrolledWindow m_scroll = Gtk.ScrolledWindow.New();
        private readonly List<FlatTreeRow> m_shownRows = new List<FlatTreeRow>();
        private readonly List<FlatTreeItem> m_selectedItems = new List<FlatTreeItem>();
        private Gtk.ListView m_list;
        private Gtk.SelectionModel m_selectionModel;
        private IObservableTreeNode m_root;
        private IEnumerable<IObservableTreeNode> m_rootItemsSource;
        private IObservableTreeNode[] m_builtFromRootItems;
        private INotifyCollectionChanged m_listenedRootItems;
        private bool m_isAttached;
        private double? m_scrollOffsetToRestore;
        private FlatTreeItem m_itemToScrollTo;
        private eFlatTreeSelectionMode m_selectionMode = eFlatTreeSelectionMode.Single;
        private eSiblingOrder m_siblingDisplayOrder = eSiblingOrder.Forward;
        private double m_treeDepthIndentSize = 16.0;
        private double m_rowSpacing = 2.0;
        private double m_fixedRowHeight = Double.NaN;
        private double m_rowContentInset = kDefaultRowContentInset;
        private string m_listBackgroundColorKey = ThemedColorKeys.kListBackground;
        private string m_listBorderColorKey = ThemedColorKeys.kListBorder;
        private bool m_isSyncingSelection;
        private bool m_isActivationKeyHeld;
        private bool m_drawsRowSelection = true;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static FlatTreeListView New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            FlatTreeStyle.Ensure();

            // 1. The rows
            m_rowFactory.OnSetup += WeakRelay.For<FlatTreeListView, Gtk.SignalListItemFactory, Gtk.SignalListItemFactory.SetupSignalArgs>(this, OnRowSetup);
            m_rowFactory.OnBind += WeakRelay.For<FlatTreeListView, Gtk.SignalListItemFactory, Gtk.SignalListItemFactory.BindSignalArgs>(this, OnRowBind);
            m_rowFactory.OnUnbind += WeakRelay.For<FlatTreeListView, Gtk.SignalListItemFactory, Gtk.SignalListItemFactory.UnbindSignalArgs>(this, OnRowUnbind);
            m_list = Gtk.ListView.New(null, m_rowFactory);
            m_list.AddCssClass(kListClass);
            this.ApplySelectionMode();

            m_scroll.SetPolicy(Gtk.PolicyType.Automatic, Gtk.PolicyType.Automatic);
            m_scroll.SetChild(m_list);
            m_scroll.SetParent(this);

            // 2. The keys the tree adds to the list's own, ahead of them
            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            keys.OnKeyPressed += WeakRelay.For<FlatTreeListView, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnListKeyPressed);
            keys.OnKeyReleased += WeakRelay.For<FlatTreeListView, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyReleasedSignalArgs>(this, OnListKeyReleased);
            m_list.AddController(keys);

            this.InitializeDragDrop();
            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when the selected rows change, by the user or from code</summary>
        public event EventHandler<SelectionChange<FlatTreeItem>> SelectionChanged;

        /// <summary>Raised when a row is double clicked, after any expand or collapse it caused</summary>
        public event EventHandler<FlatTreeItem> ItemDoubleClicked;

        /// <summary>
        /// Raised when the user opens a row: Return or keypad Enter on the selected row (the first, when several are
        /// selected), or a double click on a row, after <see cref="ItemDoubleClicked"/>. One place to listen for a row
        /// being opened by mouse or keyboard. Enter does not expand or collapse; the arrow keys do that.
        /// </summary>
        public event EventHandler<FlatTreeItem> ItemActivated;

        /// <summary>
        /// Raised when the user drops dragged rows somewhere valid. Set Cancel to do the move yourself (a
        /// PropertyGrid moves list elements in their list instead); otherwise the nodes are moved in their tree.
        /// </summary>
        public event EventHandler<FlatTreeReorderEventArgs> DragDropReorderRequested;

        private static void OnRowSetup (FlatTreeListView self, Gtk.SignalListItemFactory factory, Gtk.SignalListItemFactory.SetupSignalArgs e)
        {
            ((Gtk.ListItem)e.Object).SetChild(FlatTreeRow.New(self));
        }

        private static void OnRowBind (FlatTreeListView self, Gtk.SignalListItemFactory factory, Gtk.SignalListItemFactory.BindSignalArgs e)
        {
            // GTK can ask for rows again out of a window, for a new SelectionMode say. They are filled in when the tree is back.
            if (!self.m_isAttached)
            {
                return;
            }

            var listItem = (Gtk.ListItem)e.Object;
            var row = (FlatTreeRow)listItem.GetChild();
            FlatTreeItem item = ((FlatTreeRowItem)listItem.GetItem()).Item;
            if (item == null)
            {
                return;
            }

            row.Bind(item);
            self.m_shownRows.Add(row);
        }

        private static void OnRowUnbind (FlatTreeListView self, Gtk.SignalListItemFactory factory, Gtk.SignalListItemFactory.UnbindSignalArgs e)
        {
            var row = (FlatTreeRow)((Gtk.ListItem)e.Object).GetChild();
            self.m_shownRows.Remove(row);
            row.Unbind();
        }

        private void OnStoreCollectionChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            // One row per event, applied right away; see the class comment for why
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add when e.NewItems?.Count == 1 && e.NewStartingIndex >= 0:
                    m_rowItems.Insert((uint)e.NewStartingIndex, FlatTreeRowItem.New((FlatTreeItem)e.NewItems[0]));
                    break;

                case NotifyCollectionChangedAction.Remove when e.OldItems?.Count == 1 && e.OldStartingIndex >= 0:
                    this.ForgetSelected((FlatTreeItem)e.OldItems[0]);
                    this.ChangeRowsQuietly(() => m_rowItems.Remove((uint)e.OldStartingIndex));
                    break;

                default:
                    this.RefillRows();
                    break;
            }
        }

        private void OnRootItemsCollectionChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            // The store does not watch a root it is not showing, so a change to the top-level items rebuilds the tree, as the WinUI3
            //  control does
            this.RebuildFromRootItems();
        }

        // A widget is realized as its window first shows it, and unrealized when it leaves the window or the window closes. Its root would
        //  not do: a closed window stays the root of what is in it until it is collected, which a handler the window put on the tree
        //  would then prevent.
        private void OnOwnRealize (Gtk.Widget sender, EventArgs e) => this.OnAttached();
        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => this.Detach();

        // A selected row is drawn by whether the list has the keyboard, which GTK keeps as flags on everything the keyboard is in
        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            const Gtk.StateFlags kKeyboardFlags = Gtk.StateFlags.FocusWithin | Gtk.StateFlags.Backdrop;
            if (((e.Flags ^ this.GetStateFlags()) & kKeyboardFlags) != 0)
            {
                m_isActivationKeyHeld &= this.HasKeyboard;
                this.RedrawRows();
            }
        }

        private static void OnListSelectionChanged (FlatTreeListView self, Gtk.SelectionModel model, Gtk.SelectionModel.SelectionChangedSignalArgs e)
        {
            // A model from before the last change of SelectionMode can still have something to say
            if (self.m_isSyncingSelection || (model != self.m_selectionModel))
            {
                return;
            }

            var wanted = new List<FlatTreeItem>();
            bool hasOneThatCantBe = false;
            using (Gtk.Bitset selected = model.GetSelection())
            {
                ulong count = selected.GetSize();
                for (ulong nth = 0; nth < count; ++nth)
                {
                    int index = (int)selected.GetNth((uint)nth);
                    if (index < self.m_store.Count)
                    {
                        FlatTreeItem item = self.m_store[index];
                        if (item.IsSelectable)
                        {
                            wanted.Add(item);
                        }
                        else
                        {
                            hasOneThatCantBe = true;
                        }
                    }
                }
            }

            self.ApplySelection(wanted);
            if (hasOneThatCantBe)
            {
                self.RestoreListSelection();
            }
        }

        // Answers whether the key was the tree's, which stops it going any further
        private static bool OnListKeyPressed (FlatTreeListView self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            const Gdk.ModifierType kAnyModifier = Gdk.ModifierType.ShiftMask | Gdk.ModifierType.ControlMask | Gdk.ModifierType.AltMask | Gdk.ModifierType.SuperMask;

            if ((e.Keyval == Gdk.Constants.KEY_Escape) && self.CancelDrag())
            {
                return true;
            }

            // Only a key for a row itself. One for something in a row, the text of an entry say, is that thing's own.
            bool isForRow = _IsRow(self.GetRoot()?.GetFocus());
            if (!isForRow || ((e.State & kAnyModifier) != 0))
            {
                return false;
            }

            switch (e.Keyval)
            {
                case Gdk.Constants.KEY_Left:
                case Gdk.Constants.KEY_KP_Left:
                    return self.HandleArrowKey(isLeft: true);

                case Gdk.Constants.KEY_Right:
                case Gdk.Constants.KEY_KP_Right:
                    return self.HandleArrowKey(isLeft: false);

                case Gdk.Constants.KEY_Return:
                case Gdk.Constants.KEY_KP_Enter:
                case Gdk.Constants.KEY_ISO_Enter:
                    return self.HandleActivationKey();

                default:
                    return false;
            }

            bool _IsRow (Gtk.Widget focused) => (focused != null) && (focused.GetParent() == self.m_list);
        }

        private static void OnListKeyReleased (FlatTreeListView self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyReleasedSignalArgs e)
        {
            self.m_isActivationKeyHeld = false;
        }

        // ===========[ Properties ]============================================
        /// <summary>One root node; its descendants are the rows (and the root itself, with <see cref="IncludeRoot"/>)</summary>
        /// <remarks>GTK has a Root of its own on every widget, the window it is in. <see cref="Gtk.Widget.GetRoot"/> still answers that.</remarks>
        public new IObservableTreeNode Root
        {
            get => m_root;
            set
            {
                m_root = value;
                m_rootItemsSource = null;
                m_builtFromRootItems = null;
                this.ListenToRootItems(null);
                this.ReplaceStoreRoot(value != null ? FlatTreeItem.CreateRoot(value, m_treeDepthIndentSize, this.StartItemsExpanded, m_siblingDisplayOrder) : null);
            }
        }

        /// <summary>
        /// Several top-level nodes, each a row at depth 0 under a hidden, always-expanded root. An observable
        /// collection is followed while the tree is in a window: any change rebuilds the rows.
        /// </summary>
        public IEnumerable<IObservableTreeNode> RootItemsSource
        {
            get => m_rootItemsSource;
            set
            {
                m_root = null;
                m_rootItemsSource = value;
                this.ListenToRootItems(m_isAttached ? value as INotifyCollectionChanged : null);
                this.RebuildFromRootItems();
            }
        }

        /// <summary>Whether the <see cref="Root"/> node itself is a row</summary>
        public bool IncludeRoot
        {
            get => m_store.IncludeRoot;
            set => m_store.IncludeRoot = value;
        }

        /// <summary>The rows, in order</summary>
        public ObservableFlatTreeStore<FlatTreeItem> Items => m_store;

        /// <summary>Pixels of indent per tree depth</summary>
        public double TreeDepthIndentSize
        {
            get => m_treeDepthIndentSize;
            set
            {
                m_treeDepthIndentSize = value;
                if (m_store.RootNode != null)
                {
                    foreach (FlatTreeItem item in EnumerateAll(m_store.RootNode))
                    {
                        item.TreeDepthIndentSize = value;
                    }
                }
            }
        }

        /// <summary>Space between rows, in pixels</summary>
        public double RowSpacing
        {
            get => m_rowSpacing;
            set
            {
                m_rowSpacing = value;
                this.ResizeRows();
            }
        }

        /// <summary>A fixed height for every row, or NaN (the default) to size each row to its content</summary>
        public double FixedRowHeight
        {
            get => m_fixedRowHeight;
            set
            {
                m_fixedRowHeight = value;
                this.ResizeRows();
            }
        }

        /// <summary>Whether a <see cref="Root"/> starts with its rows expanded</summary>
        public bool StartItemsExpanded { get; set; }

        /// <summary>The order siblings are shown in; changing it rebuilds the rows</summary>
        public eSiblingOrder SiblingDisplayOrder
        {
            get => m_siblingDisplayOrder;
            set
            {
                if (m_siblingDisplayOrder != value)
                {
                    m_siblingDisplayOrder = value;
                    this.RebuildFromCurrentRoot();
                }
            }
        }

        public eFlatTreeSelectionMode SelectionMode
        {
            get => m_selectionMode;
            set
            {
                if (m_selectionMode != value)
                {
                    m_selectionMode = value;
                    this.ApplySelectionMode();
                    this.SetSelection(m_selectedItems.ToArray());
                }
            }
        }

        /// <summary>The selected row (the first, when several are selected), or null</summary>
        public FlatTreeItem SelectedItem
        {
            get => m_selectedItems.Count > 0 ? m_selectedItems[0] : null;
            set => this.SetSelection(value != null ? new[] { value } : Array.Empty<FlatTreeItem>());
        }

        /// <summary>Every selected row</summary>
        public IReadOnlyList<FlatTreeItem> SelectedItems => m_selectedItems;

        /// <summary>Whether a double click on an expandable row expands or collapses it; on by default</summary>
        public bool ShouldToggleExpansionOnDoubleClick { get; set; } = true;

        /// <summary>
        /// The <see cref="ThemedColors"/> key the list is filled with, or null for no fill. By default the AJut list
        /// background with the theme loaded, and GTK's own without one.
        /// </summary>
        public string ListBackgroundColorKey
        {
            get => m_listBackgroundColorKey;
            set
            {
                m_listBackgroundColorKey = value;
                this.QueueDraw();
            }
        }

        /// <summary>
        /// The <see cref="ThemedColors"/> key of the list's 1 pixel outline, or null for none, which also lets the rows reach
        /// the list's edges. By default the AJut list border with the theme loaded, and GTK's own without one.
        /// </summary>
        public string ListBorderColorKey
        {
            get => m_listBorderColorKey;
            set
            {
                m_listBorderColorKey = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// Whether a selected row draws the tree's selection (a fill, a leading strip and an outline); on by default. A
        /// control that marks selection its own way turns it off, the way the PropertyGrid marks only a row's label, and
        /// the pointer-over look then draws on a selected row the same as on any other.
        /// </summary>
        public bool DrawsRowSelection
        {
            get => m_drawsRowSelection;
            set
            {
                m_drawsRowSelection = value;
                this.RedrawRows();
            }
        }

        /// <summary>The text the drag ghost shows for one dragged row; its source's ToString when not set. Several rows show "{n} items".</summary>
        public Func<FlatTreeItem, string> DragGhostTextFactory { get; set; }

        /// <summary>
        /// Builds the content of a row, right of its indent and expander. It is called each time a row comes into view, so
        /// more than once for an item that scrolls away and back; content implementing <see cref="IFlatTreeRowContent"/> is
        /// torn down each time its row leaves. By default a row shows its source's ToString. The content gets the rest of the
        /// row, and its Halign and Valign place it there.
        /// </summary>
        public Func<FlatTreeItem, Gtk.Widget> RowContentFactory { get; set; }

        /// <summary>Lets the user drag rows to reorder or reparent them</summary>
        public bool IsDragDropReorderEnabled { get; set; }

        /// <summary>Whether a node may be dragged; all may when not set</summary>
        public Func<IObservableTreeNode, bool> CanDragItem { get; set; }

        /// <summary>Whether a dragged node may land under a parent; any may when not set</summary>
        public Func<IObservableTreeNode, IObservableTreeNode, bool> CanDropItem { get; set; }

        /// <summary>
        /// The space left of a row's indent. The shared drop math turns the pointer's x into a depth by it, as WinUI3 does: 6 in
        /// a tree, and 0 in the PropertyGrid, whose rows have no such margin there.
        /// </summary>
        internal double RowContentInset
        {
            get => m_rowContentInset;
            set
            {
                m_rowContentInset = value;
                this.ResizeRows();
            }
        }

        /// <summary>Whether the keyboard is in the list, in the window that has it</summary>
        internal bool HasKeyboard => (this.GetStateFlags() & (Gtk.StateFlags.FocusWithin | Gtk.StateFlags.Backdrop)) == Gtk.StateFlags.FocusWithin;

        /// <summary>The rows there are widgets for right now, in no order: the ones showing and those GTK keeps ready around them, about 200 in a long list</summary>
        internal IReadOnlyList<FlatTreeRow> ShownRows => m_shownRows;

        /// <summary>The item of the row last pressed, which tells a double click from quick clicks on two rows</summary>
        internal FlatTreeItem LastPressedItem { get; set; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Replaces the selection. Single mode keeps only the first item, None selects nothing.</summary>
        public void SetSelection (IEnumerable<FlatTreeItem> items)
        {
            var wanted = new List<FlatTreeItem>();
            if (items != null && m_selectionMode != eFlatTreeSelectionMode.None)
            {
                foreach (FlatTreeItem item in items)
                {
                    if (item != null && item.IsSelectable && !wanted.Contains(item))
                    {
                        wanted.Add(item);
                        if (m_selectionMode == eFlatTreeSelectionMode.Single)
                        {
                            break;
                        }
                    }
                }
            }

            this.ApplySelection(wanted);
            this.RestoreListSelection();
        }

        /// <summary>Finds the row for a source node, collapsed or not, or null</summary>
        public FlatTreeItem FindItemForSource (object source)
        {
            if (m_store.RootNode == null || source == null)
            {
                return null;
            }

            foreach (FlatTreeItem item in EnumerateAll(m_store.RootNode))
            {
                if (ReferenceEquals(item.Source, source))
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>Selects the row for a source node, expanding its collapsed ancestors first. False if there is no such row.</summary>
        public bool TrySelectItemForSource (object source, bool scrollIntoView = true)
        {
            FlatTreeItem item = this.FindItemForSource(source);
            if (item == null)
            {
                return false;
            }

            // Expand top down, so each expansion inserts its rows under an already visible parent
            var ancestors = new Stack<FlatTreeItem>();
            for (FlatTreeItem parent = item.Parent; parent != null; parent = parent.Parent)
            {
                ancestors.Push(parent);
            }

            while (ancestors.Count > 0)
            {
                FlatTreeItem ancestor = ancestors.Pop();
                if (!ancestor.IsExpanded && !ancestor.IsFalseRoot)
                {
                    ancestor.IsExpanded = true;
                }
            }

            this.SetSelection(new[] { item });
            if (scrollIntoView)
            {
                this.ScrollIntoView(item);
            }

            return true;
        }

        /// <summary>
        /// Builds every shown row's content again through <see cref="RowContentFactory"/>, keeping expansion and
        /// selection; for when something the content is built from has changed. The old content is torn down.
        /// </summary>
        public void ReloadRowContent ()
        {
            foreach (FlatTreeRow row in m_shownRows.ToArray())
            {
                if (row.Item != null)
                {
                    row.Bind(row.Item);
                }
            }

            this.AimPointerAgain();
        }

        /// <summary>Scrolls just far enough to show a row. Before the tree has shown, it opens scrolled to there.</summary>
        public void ScrollIntoView (FlatTreeItem item) => this.ScrollIntoView(item, takesFocus: false);

        /// <summary>Expands every row, top down</summary>
        public void ExpandAll ()
        {
            if (m_store.RootNode == null)
            {
                return;
            }

            foreach (FlatTreeItem item in new List<FlatTreeItem>(EnumerateAll(m_store.RootNode)))
            {
                if (item.IsExpandable)
                {
                    item.IsExpanded = true;
                }
            }
        }

        /// <summary>Collapses every row, bottom up</summary>
        public void CollapseAll ()
        {
            if (m_store.RootNode == null)
            {
                return;
            }

            var all = new List<FlatTreeItem>(EnumerateAll(m_store.RootNode));
            for (int index = all.Count - 1; index >= 0; --index)
            {
                if (all[index].IsExpandable && !all[index].IsFalseRoot)
                {
                    all[index].IsExpanded = false;
                }
            }
        }

        /// <summary>One row's content, for a <see cref="FlatTreeRow"/> that has taken an item on</summary>
        internal Gtk.Widget MakeRowContent (FlatTreeItem item)
        {
            if (this.RowContentFactory != null)
            {
                return this.RowContentFactory(item);
            }

            Gtk.Label label = Gtk.Label.New(item.Source?.ToString() ?? String.Empty);
            label.SetXalign(0.0f);
            label.SetEllipsize(Pango.EllipsizeMode.End);
            return label;
        }

        internal void OnRowDoubleClicked (FlatTreeItem item)
        {
            if (this.ShouldToggleExpansionOnDoubleClick && item.IsExpandable)
            {
                item.IsExpanded = !item.IsExpanded;
            }

            this.ItemDoubleClicked?.Invoke(this, item);
            this.ItemActivated?.Invoke(this, item);
        }

        /// <summary>Selects a row on top of what is selected, or takes it out of it</summary>
        internal void ToggleSelected (FlatTreeItem item)
        {
            var wanted = new List<FlatTreeItem>(m_selectedItems);
            if (!wanted.Remove(item))
            {
                wanted.Add(item);
            }

            this.SetSelection(wanted);
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            m_scroll.Measure(orientation, -1, out minimum, out natural, out _, out _);
            minimum += 2 * this.ListInset;
            natural += 2 * this.ListInset;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            int inset = this.ListInset;
            using (Graphene.Point corner = SnapshotXT.MakePoint(inset, inset))
            {
                m_scroll.Allocate(width - (2 * inset), height - (2 * inset), -1, Gsk.Transform.New().Translate(corner));
            }

            // The rows have a height as of now, and so somewhere to scroll to. Scrolling lays the list out again, which can't start
            //  while it is still being laid out.
            if ((m_scrollOffsetToRestore != null) || (m_itemToScrollTo != null))
            {
                GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, this.CatchUpOnScrolling);
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            double width = this.GetWidth();
            double height = this.GetHeight();
            ColorArgb background = (m_listBackgroundColorKey != null) ? ThemedColors.Get(m_listBackgroundColorKey) : default;
            ColorArgb border = (m_listBorderColorKey != null) ? ThemedColors.Get(m_listBorderColorKey) : default;
            snapshot.AppendRoundedSurface(width, height, 0.0, background, border, kListBorderThickness);
            this.SnapshotChild(m_scroll, snapshot);
            this.SnapshotDrag(snapshot);
        }

        // ===========[ Helper Methods ]========================================
        // The rows sit inside the list's outline when it has one, and reach its edges when it has none
        private int ListInset => (m_listBorderColorKey != null) ? kListBorderThickness : 0;

        // Every item under root, root first, collapsed ones included: Children is only the visible children, AllChildren is all of
        //  them
        private static IEnumerable<FlatTreeItem> EnumerateAll (FlatTreeItem root)
        {
            yield return root;
            foreach (FlatTreeItem child in root.AllChildren)
            {
                foreach (FlatTreeItem descendant in EnumerateAll(child))
                {
                    yield return descendant;
                }
            }
        }

        private void ReplaceStoreRoot (FlatTreeItem newRoot)
        {
            // The old tree has to let go of its source subscriptions, or they duplicate children later. The store adds a new root's
            //  rows one event at a time, so it isn't followed meanwhile and the list takes them all at once.
            this.CancelDrag();
            this.ApplySelection(new List<FlatTreeItem>());
            this.FollowStore(false);
            m_store.RootNode?.DisposeTree();
            m_store.RootNode = newRoot;
            if (m_isAttached)
            {
                this.FollowStore(true);
                this.RefillRows();
            }
        }

        // A setting the items are built with changed, so they are built again from whichever source is set
        private void RebuildFromCurrentRoot ()
        {
            if (m_root != null)
            {
                this.ReplaceStoreRoot(FlatTreeItem.CreateRoot(m_root, m_treeDepthIndentSize, this.StartItemsExpanded, m_siblingDisplayOrder));
            }
            else
            {
                this.RebuildFromRootItems();
            }
        }

        private void RebuildFromRootItems ()
        {
            if (m_rootItemsSource == null)
            {
                m_builtFromRootItems = null;
                this.ReplaceStoreRoot(null);
                return;
            }

            m_builtFromRootItems = new List<IObservableTreeNode>(m_rootItemsSource).ToArray();
            m_store.IncludeRoot = false;
            this.ReplaceStoreRoot(FlatTreeItem.CreateUberRoot(m_builtFromRootItems, m_treeDepthIndentSize, false, m_siblingDisplayOrder));
        }

        // Whether the top-level items, by reference and in order, are no longer what the tree was built from
        private static bool RootItemsDiffer (IEnumerable<IObservableTreeNode> current, IObservableTreeNode[] builtFrom)
        {
            if (builtFrom == null)
            {
                return true;
            }

            int index = 0;
            foreach (IObservableTreeNode node in current)
            {
                if ((index >= builtFrom.Length) || !ReferenceEquals(node, builtFrom[index]))
                {
                    return true;
                }

                ++index;
            }

            return index != builtFrom.Length;
        }

        private void OnAttached ()
        {
            m_isAttached = true;
            this.FollowStore(true);
            this.ListenToRootItems(m_rootItemsSource as INotifyCollectionChanged);

            // While out of a window nothing followed the top-level items, so the tree is rebuilt if they changed then; otherwise the
            //  list catches up on any row changes it missed
            if ((m_rootItemsSource != null) && RootItemsDiffer(m_rootItemsSource, m_builtFromRootItems))
            {
                this.RebuildFromRootItems();
                return;
            }

            this.PruneSelection();
            this.RefillRows();
        }

        /// <summary>
        /// Empties the rows and stops following the nodes, as leaving the window does (see the class comment). A control the tree is
        /// part of hears that it is leaving before the tree does, so it calls this first and then takes the tree's nodes away.
        /// </summary>
        internal void Detach ()
        {
            if (!m_isAttached)
            {
                return;
            }

            m_isAttached = false;
            this.CancelDrag();
            m_isActivationKeyHeld = false;
            m_scrollOffsetToRestore = m_scroll.GetVadjustment().GetValue();
            this.FollowStore(false);
            this.ListenToRootItems(null);
            this.LetKeyboardGo();

            // GTK's list keeps its rows, empty, until the tree is back and fills it again. Taking them out here, in the middle of GTK
            //  taking the window's contents apart, has the window hold on to what was last clicked, and so to the tree.
            foreach (FlatTreeRow row in m_shownRows)
            {
                row.Unbind();
            }

            m_shownRows.Clear();

            // GTK holds the rows for as long as the tree lasts, so none of them may still lead to a node. Filling them again makes new ones.
            uint rowCount = m_rowItems.GetNItems();
            for (uint index = 0; index < rowCount; ++index)
            {
                ((FlatTreeRowItem)m_rowItems.GetObject(index)).Item = null;
            }

            this.LastPressedItem = null;
            m_itemToScrollTo = null;
        }

        // Takes the keyboard out of the rows before they are emptied. When a widget with the keyboard in it is taken out of a window, GTK
        //  holds on to that widget until the next frame, to move the keyboard on from there (_gtk_window_unset_focus_and_default). The row
        //  content that comes out next has the keyboard in it too, and GTK 4.22 writes that over the first without letting the first go,
        //  which is then never freed: the tree, or whatever the tree is part of.
        //  https://gitlab.gnome.org/GNOME/gtk/-/blob/4.22.4/gtk/gtkwindow.c#L5382
        // An editor in a row hears that it has lost the keyboard, as when it is clicked away from, so text not yet written is written.
        private void LetKeyboardGo ()
        {
            Gtk.Root root = this.GetRoot();
            Gtk.Widget focused = root?.GetFocus();
            if ((focused != null) && focused.IsAncestor(this))
            {
                root.SetFocus(null);
            }
        }

        private bool CatchUpOnScrolling ()
        {
            if (!m_isAttached)
            {
                return GLib.Constants.SOURCE_REMOVE;
            }

            if (m_scrollOffsetToRestore is double offset)
            {
                m_scrollOffsetToRestore = null;
                m_scroll.GetVadjustment().SetValue(offset);
            }

            if (m_itemToScrollTo != null)
            {
                FlatTreeItem item = m_itemToScrollTo;
                m_itemToScrollTo = null;
                this.ScrollIntoView(item);
            }

            return GLib.Constants.SOURCE_REMOVE;
        }

        // The handler comes off first either way, so following twice is the same as once
        private void FollowStore (bool follow)
        {
            var store = (INotifyCollectionChanged)m_store;
            store.CollectionChanged -= this.OnStoreCollectionChanged;
            if (follow)
            {
                store.CollectionChanged += this.OnStoreCollectionChanged;
            }
        }

        private void ListenToRootItems (INotifyCollectionChanged rootItems)
        {
            if (m_listenedRootItems != null)
            {
                m_listenedRootItems.CollectionChanged -= this.OnRootItemsCollectionChanged;
            }

            m_listenedRootItems = rootItems;
            if (m_listenedRootItems != null)
            {
                m_listenedRootItems.CollectionChanged += this.OnRootItemsCollectionChanged;
            }
        }

        // The list's rows, all of them, as the store has them now
        private void RefillRows ()
        {
            var rows = new GObject.Object[m_store.Count];
            for (int index = 0; index < rows.Length; ++index)
            {
                rows[index] = FlatTreeRowItem.New(m_store[index]);
            }

            this.ChangeRowsQuietly(() => m_rowItems.Splice(0, m_rowItems.GetNItems(), rows, (uint)rows.Length));
            this.RestoreListSelection();

            // Without this the first click on a rebuilt row goes nowhere if the pointer hasn't moved since: a check box that brings other
            //  rows in, say, clicked again to take them away
            this.AimPointerAgain();
        }

        // GTK drops a removed row from its selection and says so. The tree has already dealt with that row's selection by then.
        private void ChangeRowsQuietly (Action change)
        {
            bool wasSyncing = m_isSyncingSelection;
            m_isSyncingSelection = true;
            try
            {
                change();
            }
            finally
            {
                m_isSyncingSelection = wasSyncing;
            }
        }

        // Rows that left the store while it was not followed stop being selected, as a collapse does
        private void PruneSelection ()
        {
            var wanted = new List<FlatTreeItem>();
            foreach (FlatTreeItem item in m_selectedItems)
            {
                if (m_store.Contains(item))
                {
                    wanted.Add(item);
                }
            }

            this.ApplySelection(wanted);
        }

        // GTK has a selection model for each way of selecting, and the list takes whichever is set. A single one starts out with a
        //  row selected unless it is told not to.
        private void ApplySelectionMode ()
        {
            Gtk.SelectionModel model;
            switch (m_selectionMode)
            {
                case eFlatTreeSelectionMode.None:
                    model = Gtk.NoSelection.New(m_rowItems);
                    break;

                case eFlatTreeSelectionMode.Single:
                    Gtk.SingleSelection single = Gtk.SingleSelection.New(m_rowItems);
                    single.SetAutoselect(false);
                    single.SetCanUnselect(true);
                    single.SetSelected(Gtk.Constants.INVALID_LIST_POSITION);
                    model = single;
                    break;

                default:
                    model = Gtk.MultiSelection.New(m_rowItems);
                    break;
            }

            m_selectionModel = model;
            m_selectionModel.OnSelectionChanged += WeakRelay.For<FlatTreeListView, Gtk.SelectionModel, Gtk.SelectionModel.SelectionChangedSignalArgs>(this, OnListSelectionChanged);
            m_list.SetModel(m_selectionModel);
        }

        // Moves the selection to exactly wanted: IsSelected on each item, the list, and one event
        private void ApplySelection (List<FlatTreeItem> wanted)
        {
            var removed = new List<FlatTreeItem>();
            foreach (FlatTreeItem item in m_selectedItems)
            {
                if (!wanted.Contains(item))
                {
                    removed.Add(item);
                }
            }

            var added = new List<FlatTreeItem>();
            foreach (FlatTreeItem item in wanted)
            {
                if (!m_selectedItems.Contains(item))
                {
                    added.Add(item);
                }
            }

            if (added.Count == 0 && removed.Count == 0)
            {
                return;
            }

            foreach (FlatTreeItem item in removed)
            {
                item.IsSelected = false;
            }

            foreach (FlatTreeItem item in added)
            {
                item.IsSelected = true;
            }

            m_selectedItems.Clear();
            m_selectedItems.AddRange(wanted);
            this.SelectionChanged?.Invoke(this, new SelectionChange<FlatTreeItem>(added.ToArray(), removed.ToArray(), m_selectedItems.Count == 0));
        }

        // A selected row that collapses out of view stops being selected, as on the other stacks
        private void ForgetSelected (FlatTreeItem item)
        {
            if (m_selectedItems.Contains(item))
            {
                var wanted = new List<FlatTreeItem>(m_selectedItems);
                wanted.Remove(item);
                this.ApplySelection(wanted);
            }
        }

        // Pushes the selection into the list's own, without it echoing back. A single selection takes the one call and ignores the
        //  other. The two have to agree: Up and Down on a focused row GTK has as unselected select that row and go nowhere.
        private void RestoreListSelection ()
        {
            // Out of a window the list's rows are out of date, and get their selection when they are filled in again
            if (!m_isAttached)
            {
                return;
            }

            if (m_selectionModel is Gtk.SingleSelection single)
            {
                int selectedIndex = (m_selectedItems.Count > 0) ? m_store.IndexOf(m_selectedItems[0]) : -1;
                bool hasRow = selectedIndex >= 0;
                this.ChangeRowsQuietly(() => single.SetSelected(hasRow ? (uint)selectedIndex : Gtk.Constants.INVALID_LIST_POSITION));
                return;
            }

            uint rowCount = m_rowItems.GetNItems();
            if (rowCount == 0)
            {
                return;
            }

            using (Gtk.Bitset selected = Gtk.Bitset.NewEmpty())
            using (Gtk.Bitset everyRow = Gtk.Bitset.NewRange(0, rowCount))
            {
                foreach (FlatTreeItem item in m_selectedItems)
                {
                    int index = m_store.IndexOf(item);
                    if (index >= 0)
                    {
                        selected.Add((uint)index);
                    }
                }

                this.ChangeRowsQuietly(() => m_selectionModel.SetSelection(selected, everyRow));
            }
        }

        // GTK moves the keyboard's row and the selection apart when only one of them is set, and Up and Down go on from the
        //  keyboard's
        private void ScrollIntoView (FlatTreeItem item, bool takesFocus)
        {
            // With nothing laid out yet there is nowhere to scroll, so it waits until there is
            if (!m_isAttached || (m_list.GetHeight() == 0))
            {
                m_itemToScrollTo = item;
                return;
            }

            int index = m_store.IndexOf(item);
            if ((index >= 0) && (index < m_rowItems.GetNItems()))
            {
                m_list.ScrollTo((uint)index, takesFocus ? Gtk.ListScrollFlags.Focus : Gtk.ListScrollFlags.None, null);
            }
        }

        // Return or keypad Enter opens the selected row. A key held down opens it once, not on every repeat, though the repeats are
        //  still taken so they go nowhere else.
        private bool HandleActivationKey ()
        {
            if (m_selectedItems.Count == 0)
            {
                return false;
            }

            if (!m_isActivationKeyHeld)
            {
                m_isActivationKeyHeld = true;
                this.ItemActivated?.Invoke(this, m_selectedItems[0]);
            }

            return true;
        }

        // Left collapses an expanded row or moves to its parent; Right expands a collapsed row or moves to its first child. Same
        //  rules as the WinUI3 control.
        private bool HandleArrowKey (bool isLeft)
        {
            if (m_selectedItems.Count == 0)
            {
                return false;
            }

            FlatTreeItem item = m_selectedItems[0];
            if (isLeft)
            {
                // A row with no children can still say it is expanded (a tree built expanded starts every row expanded), so only a
                //  row with children showing collapses; a collapsed or childless row moves to its parent
                if (item.IsExpanded && item.Children.Count > 0)
                {
                    item.IsExpanded = false;
                }
                else if (item.Parent != null && m_store.Contains(item.Parent))
                {
                    this.MoveTo(item.Parent);
                }

                return true;
            }

            if (item.IsExpandable && !item.IsExpanded)
            {
                item.IsExpanded = true;
            }
            else if (item.IsExpanded && item.Children.Count > 0)
            {
                this.MoveTo(item.Children[0]);
            }

            return true;
        }

        private void MoveTo (FlatTreeItem item)
        {
            this.SetSelection(new[] { item });
            this.ScrollIntoView(item, takesFocus: true);
        }

        private void ResizeRows ()
        {
            foreach (FlatTreeRow row in m_shownRows)
            {
                row.QueueResize();
            }
        }

        private void RedrawRows ()
        {
            foreach (FlatTreeRow row in m_shownRows)
            {
                row.QueueDraw();
            }
        }
    }

    /// <summary>A row content widget that has something to let go of when its row leaves the list (bindings, subscriptions)</summary>
    public interface IFlatTreeRowContent
    {
        void Teardown ();
    }
}
