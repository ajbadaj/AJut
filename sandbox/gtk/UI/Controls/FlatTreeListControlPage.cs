namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using System.Linq;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX;
    using AJut.UX.Controls;

    /// <summary>A named node for the pages that show a tree</summary>
    public sealed class SampleTreeNode : ObservableTreeNode<SampleTreeNode>
    {
        public SampleTreeNode (string name, params SampleTreeNode[] children)
        {
            this.Name = name;

            // CanHaveChildren defaults to false, and the tree only shows a chevron or expands a node that says it can
            this.CanHaveChildren = children.Length > 0;
            foreach (SampleTreeNode child in children)
            {
                this.InsertChild(this.Children.Count, child);
            }
        }

        public string Name { get; }

        public override string ToString () => this.Name;
    }

    public sealed class FlatTreeListControlPage : ShowroomPage
    {
        private readonly FlatTreeListView m_tree;
        private readonly FlatTreeListView m_multi;
        private readonly FlatTreeListView m_reversed;
        private readonly Gtk.Label m_selection = ShowroomStyle.Understated("Nothing selected");
        private readonly Gtk.Label m_activated = ShowroomStyle.Understated("Nothing opened yet");
        private readonly Gtk.Label m_multiSelection = ShowroomStyle.Understated("Nothing selected");
        private int m_activationCount;

        // ===========[ Setup/Construction/Teardown ]===========================
        public FlatTreeListControlPage ()
            : base("FlatTreeListControl", "A tree shown as a flat list: expand with the chevrons, a double click, or the Left and Right arrow keys. Return or keypad Enter on the selected row, or a double click, opens it (ItemActivated). Drag rows to reorder or reparent them: how far left or right the pointer is picks the depth, and Escape cancels. On GTK the control is FlatTreeListView.")
        {
            const int kTreeHeight = 340;
            const int kSmallTreeHeight = 180;

            // 1. Selection, activation and dragging. The last row is a child of an expanded parent (API, in Docs), and the tree is
            //  tall enough to leave room under it, so a drag past the last row can be tried at each depth: in Docs after API, or
            //  after Docs in Project.
            m_tree = MakeTree(eFlatTreeSelectionMode.Extended, kTreeHeight);
            m_tree.IsDragDropReorderEnabled = true;
            m_tree.SelectionChanged += this.Tree_SelectionChanged;
            m_tree.ItemActivated += this.Tree_ItemActivated;
            this.AddDemo(m_tree, Gtk.Align.Fill);
            this.AddLabeledDemo("Selected", m_selection);
            this.AddLabeledDemo("Last opened", m_activated);
            this.AddCode(
@"FlatTreeListView tree = FlatTreeListView.New();
tree.SelectionMode = eFlatTreeSelectionMode.Extended;
tree.IsDragDropReorderEnabled = true;
tree.StartItemsExpanded = true;
tree.Root = projectRoot;
tree.SelectionChanged += this.Tree_SelectionChanged;
tree.ItemActivated += this.Tree_ItemActivated;"
            );

            // 2. Selection modes
            this.AddHeading("SelectionMode");
            this.AddText("The tree above is Extended: a click selects one row, Ctrl+click toggles, and Shift+click selects a range. This one is Multi, where each click toggles a row. Single and None are the other two.");
            m_multi = MakeTree(eFlatTreeSelectionMode.Multi, kSmallTreeHeight);
            m_multi.SelectionChanged += this.MultiTree_SelectionChanged;
            this.AddDemo(m_multi, Gtk.Align.Fill);
            this.AddLabeledDemo("Selected", m_multiSelection);

            // 3. Rows of any widget, last child first
            this.AddHeading("RowContentFactory and SiblingDisplayOrder");
            this.AddText("A row holds any widget. RowContentFactory makes it, and content that implements IFlatTreeRowContent is told when its row goes. SiblingDisplayOrder.Reversed shows the last child first, the way a layers panel does.");
            m_reversed = MakeTree(eFlatTreeSelectionMode.Single, kSmallTreeHeight);
            m_reversed.SiblingDisplayOrder = eSiblingOrder.Reversed;
            m_reversed.RowContentFactory = MakeCheckedRow;
            this.AddDemo(m_reversed, Gtk.Align.Fill);
            this.AddCode(
@"tree.SiblingDisplayOrder = eSiblingOrder.Reversed;
tree.RowContentFactory = item => Gtk.CheckButton.NewWithLabel(item.Source.ToString());"
            );
        }

        protected override void OnTeardown ()
        {
            m_tree.SelectionChanged -= this.Tree_SelectionChanged;
            m_tree.ItemActivated -= this.Tree_ItemActivated;
            m_multi.SelectionChanged -= this.MultiTree_SelectionChanged;
            m_tree.Root = null;
            m_multi.Root = null;
            m_reversed.Root = null;
        }

        // ===========[ Events ]================================================
        private void Tree_SelectionChanged (object sender, SelectionChange<FlatTreeItem> e) => m_selection.SetText(DescribeSelection(m_tree));
        private void MultiTree_SelectionChanged (object sender, SelectionChange<FlatTreeItem> e) => m_multiSelection.SetText(DescribeSelection(m_multi));

        // A running count, so a held Return shows it opened the row once
        private void Tree_ItemActivated (object sender, FlatTreeItem item)
        {
            ++m_activationCount;
            m_activated.SetText($"{item.Source} (activation #{m_activationCount})");
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>A sample project tree with every row open</summary>
        internal static FlatTreeListView MakeTree (eFlatTreeSelectionMode selectionMode, int height)
        {
            FlatTreeListView tree = FlatTreeListView.New();
            tree.SetSizeRequest(-1, height);
            tree.SelectionMode = selectionMode;
            tree.StartItemsExpanded = true;
            tree.Root = new SampleTreeNode(
                "Project",
                new SampleTreeNode("Assets", new SampleTreeNode("Icons"), new SampleTreeNode("Sounds")),
                new SampleTreeNode("Code", new SampleTreeNode("UI", new SampleTreeNode("Pages")), new SampleTreeNode("Models")),
                new SampleTreeNode("Docs", new SampleTreeNode("Guide"), new SampleTreeNode("API"))
            );
            return tree;
        }

        private static Gtk.Widget MakeCheckedRow (FlatTreeItem item) => Gtk.CheckButton.NewWithLabel(item.Source.ToString());

        private static string DescribeSelection (FlatTreeListView tree)
        {
            return (tree.SelectedItems.Count == 0) ? "Nothing selected" : String.Join(", ", tree.SelectedItems.Select(item => item.Source));
        }
    }
}
