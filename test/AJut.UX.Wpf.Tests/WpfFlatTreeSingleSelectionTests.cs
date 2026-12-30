namespace AJut.UX.Tests
{
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using AJut.Storage;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WPF FlatTreeListControl with SelectionMode Single, whose ListBox throws for any change to its SelectedItems: the
    /// selected row can be removed, collapsed away or replaced, and the tree's own SelectedItems never holds more than one
    /// node. The tree is templated and laid out so selection runs through its list as it does on screen. WPF objects need an
    /// STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfFlatTreeSingleSelectionTests
    {
        [TestMethod]
        public void WpfFlatTreeSingleSelection_SelectedNodeRemoved_ClearsTheSelection ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.LeafA;

                tree.Branch.RemoveChild(tree.LeafA);

                tree.AssertSelectedIs(null);
                CollectionAssert.AreEqual(new[] { "Root", "Branch", "LeafB" }, tree.ShownRows());
            });
        }

        [TestMethod]
        public void WpfFlatTreeSingleSelection_ParentOfTheSelectedNodeCollapsed_HidesEveryChildRow ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.LeafA;

                tree.Control.StorageItemForNode(tree.Branch).IsExpanded = false;

                CollectionAssert.AreEqual(new[] { "Root", "Branch" }, tree.ShownRows());
                tree.AssertSelectedIs(null);
            });
        }

        [TestMethod]
        public void WpfFlatTreeSingleSelection_RootReplaced_ShowsTheNewRootWithNothingSelected ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.LeafA;

                tree.Control.Root = new NamedNode("Other");

                CollectionAssert.AreEqual(new[] { "Other" }, tree.ShownRows());
                tree.AssertSelectedIs(null);
            });
        }

        [TestMethod]
        public void WpfFlatTreeSingleSelection_RootItemAddedWithARowSelected_ShowsTheNewRow ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                var roots = new ObservableCollection<NamedNode> { new NamedNode("First") };
                tree.Control.RootItemsSource = roots;
                tree.Control.SelectedItem = roots[0];

                roots.Add(new NamedNode("Second"));

                CollectionAssert.AreEqual(new[] { "First", "Second" }, tree.ShownRows());
            });
        }

        [TestMethod]
        public void WpfFlatTreeSingleSelection_NodeAddedToSelectedItems_TakesTheSelection ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.LeafA;

                // An app may follow the collection itself, and a collection with a second follower can't be changed from inside one
                int changeCount = 0;
                NotifyCollectionChangedEventHandler countChange = (s, e) => ++changeCount;
                tree.Control.SelectedItems.CollectionChanged += countChange;

                tree.Control.SelectedItems.Add(tree.LeafB);

                tree.AssertSelectedIs(tree.LeafB);
                Assert.AreEqual(1, changeCount, "One node taking the other's place is one change");
            });
        }

        [TestMethod]
        public void WpfFlatTreeSingleSelection_NodeRemovedFromSelectedItems_IsDeselected ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.LeafA;

                tree.Control.SelectedItems.Remove(tree.LeafA);

                tree.AssertSelectedIs(null);
            });
        }

        [TestMethod]
        public void WpfFlatTreeSingleSelection_RowSelectedWhileCollapsedAway_IsSelectedOnceShown ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                FlatTreeItem branch = tree.Control.StorageItemForNode(tree.Branch);
                FlatTreeItem leaf = tree.Control.StorageItemForNode(tree.LeafB);
                branch.IsExpanded = false;
                leaf.IsSelected = true;

                branch.IsExpanded = true;

                CollectionAssert.AreEqual(new[] { "Root", "Branch", "LeafA", "LeafB" }, tree.ShownRows());
                tree.AssertSelectedIs(tree.LeafB);
            });
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Root over Branch over LeafA and LeafB, in Single mode, built expanded, templated and laid out the way a shown tree is</summary>
        private sealed class TreeUnderTest
        {
            private static readonly Size kMeasureSize = new Size(400, 400);

            public TreeUnderTest ()
            {
                var root = new NamedNode("Root");
                root.AddChild(this.Branch);
                this.Branch.AddChild(this.LeafA);
                this.Branch.AddChild(this.LeafB);

                this.Control = new FlatTreeListControl { SelectionMode = SelectionMode.Single, StartItemsExpanded = true, Root = root };
                var host = new Grid();
                host.Children.Add(this.Control);
                host.Measure(kMeasureSize);
                host.Arrange(new Rect(kMeasureSize));
                host.UpdateLayout();
                StaTestThread.PumpDispatcher();
                this.ListBox = this.Control.GetFirstChildOf<ListBox>();
            }

            public FlatTreeListControl Control { get; }
            public NamedNode Branch { get; } = new NamedNode("Branch");
            public NamedNode LeafA { get; } = new NamedNode("LeafA");
            public NamedNode LeafB { get; } = new NamedNode("LeafB");
            private ListBox ListBox { get; }

            public string[] ShownRows () => this.ListBox.Items.OfType<FlatTreeItem>().Select(i => i.Source.ToString()).ToArray();

            /// <summary>Asserts that everything saying what is selected names <paramref name="node"/> alone, or nothing for null</summary>
            public void AssertSelectedIs (NamedNode node)
            {
                NamedNode[] expected = node == null ? new NamedNode[0] : new[] { node };
                Assert.AreSame(node, this.Control.SelectedItem, "SelectedItem");
                CollectionAssert.AreEqual(expected, this.Control.SelectedItems, "SelectedItems");
                Assert.AreSame(node, (this.ListBox.SelectedItem as FlatTreeItem)?.Source, "The list's selected row");
                CollectionAssert.AreEqual(expected, this.Control.AllItems().Where(i => i.IsSelected).Select(i => i.Source).ToArray(), "The rows that say they are selected");
            }

        }

        private sealed class NamedNode : ObservableTreeNode<NamedNode>
        {
            private readonly string m_name;

            public NamedNode (string name)
            {
                m_name = name;
            }

            public void AddChild (NamedNode child)
            {
                this.CanHaveChildren = true;
                this.InsertChild(this.Children.Count, child);
            }

            public override string ToString () => m_name;
        }
    }
}
