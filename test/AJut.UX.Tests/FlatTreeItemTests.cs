namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.Storage;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Which source nodes a <see cref="FlatTreeItem"/> tree listens to. A row whose node has left its parent must let go of
    /// that node and everything under it, or each move of a node leaves one more dead row building rows for later inserts, and
    /// a source must not keep a dropped tree alive.
    /// </summary>
    [TestClass]
    public class FlatTreeItemTests
    {
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void FlatTreeItem_NodeRemoved_ItsRowAndTheRowsUnderItLetGo (bool isExpanded)
        {
            var root = new CountingNode("Root");
            CountingNode branch = root.AddNew("Branch");
            CountingNode leaf = branch.AddNew("Leaf");
            FlatTreeItem rootItem = FlatTreeItem.CreateRoot(root, startExpanded: isExpanded);
            Assert.AreEqual(1, branch.ListenerCount, "One row listens to start with");
            Assert.AreEqual(1, leaf.ListenerCount, "One row listens to start with");

            root.RemoveChild(branch);

            Assert.AreEqual(0, branch.ListenerCount, "The removed row let go of its node");
            Assert.AreEqual(0, leaf.ListenerCount, "So did the row under it");
            Assert.AreEqual(1, root.ListenerCount, "The row it was under still listens");
            GC.KeepAlive(rootItem);
        }

        [TestMethod]
        public void FlatTreeItem_NodeMovedFiveTimes_OnlyOneRowListensToIt ()
        {
            const int kMoves = 5;
            var root = new CountingNode("Root");
            CountingNode moved = root.AddNew("Moved");
            CountingNode under = moved.AddNew("Under");
            root.AddNew("Other");
            FlatTreeItem rootItem = FlatTreeItem.CreateRoot(root, startExpanded: true);

            for (int move = 0; move < kMoves; ++move)
            {
                root.RemoveChild(moved);
                root.InsertChild(root.Children.Count, moved);
            }

            Assert.AreEqual(1, moved.ListenerCount, "Only the row it has now");
            Assert.AreEqual(1, under.ListenerCount, "Only the row it has now");

            root.RemoveChild(moved);
            Assert.AreEqual(0, moved.ListenerCount, "No row from an earlier move is left listening");
            Assert.AreEqual(0, under.ListenerCount, "No row from an earlier move is left listening");
            GC.KeepAlive(rootItem);
        }

        [TestMethod]
        public void FlatTreeItem_NodeMoved_ItsNewRowTakesExpansionFromTheNodeAndStartsUnselected ()
        {
            var root = new CountingNode("Root");
            var tracked = new ExpandableNode("Tracked");
            root.InsertChild(0, tracked);
            CountingNode plain = root.AddNew("Plain");
            FlatTreeItem rootItem = FlatTreeItem.CreateRoot(root, startExpanded: true);
            foreach (FlatTreeItem row in rootItem.AllChildren)
            {
                row.IsExpanded = true;
                row.IsSelected = true;
            }

            root.RemoveChild(tracked);
            root.InsertChild(1, tracked);
            root.RemoveChild(plain);
            root.InsertChild(1, plain);

            FlatTreeItem trackedRow = rootItem.AllChildren.Single(row => row.Source == tracked);
            FlatTreeItem plainRow = rootItem.AllChildren.Single(row => row.Source == plain);
            Assert.IsTrue(trackedRow.IsExpanded, "A node that keeps its own expansion state stays expanded");
            Assert.IsFalse(plainRow.IsExpanded, "Any other node comes back collapsed");
            Assert.IsFalse(trackedRow.IsSelected || plainRow.IsSelected);
        }

        [TestMethod]
        public void FlatTreeItem_TreeDropped_ItsSourceDoesNotKeepItAlive ()
        {
            // An app's model outlives each view that shows it, and a row kept alive keeps the view's list and the view too
            var root = new CountingNode("Root");
            root.AddNew("Branch").AddNew("Leaf");
            WeakReference rootItem = MakeAbandonedTree(root);
            CollectAll();

            Assert.IsFalse(rootItem.IsAlive);
            GC.KeepAlive(root);
        }

        [TestMethod]
        public void FlatTreeItem_OnlyItsStoreIsHeld_ItsRowsOutliveACollectionAndGoOnFollowing ()
        {
            var root = new CountingNode("Root");
            CountingNode branch = root.AddNew("Branch");
            ObservableFlatTreeStore<FlatTreeItem> store = MakeStore(root);

            // What a control on another tab goes through: out of view, but still holding its store
            CollectAll();
            branch.AddNew("Leaf");

            CollectionAssert.AreEqual(new[] { "Branch", "Leaf" }, store.Select(row => row.Source.ToString()).ToArray());
        }

        [TestMethod]
        public void FlatTreeItem_ShownAgainAfterItsTreeWasDropped_TheDroppedRowsAreClearedOut ()
        {
            var root = new CountingNode("Root");
            MakeAbandonedTree(root);
            CollectAll();

            // Nothing changed the node, so nothing has told its listener that the first tree is gone
            FlatTreeItem shownAgain = FlatTreeItem.CreateRoot(root);
            Assert.AreEqual(1, root.ListenerCount);
            shownAgain.DisposeTree();
            Assert.AreEqual(0, root.ListenerCount, "Once the second tree lets go, nothing is left listening");
        }

        // ===========[ Helper Methods ]===================================
        // Kept out of line so no local in the caller holds the tree
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeAbandonedTree (IObservableTreeNode source) => new WeakReference(FlatTreeItem.CreateRoot(source, startExpanded: true));

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ObservableFlatTreeStore<FlatTreeItem> MakeStore (IObservableTreeNode source)
        {
            return new ObservableFlatTreeStore<FlatTreeItem>(FlatTreeItem.CreateRoot(source, startExpanded: true), includeRoot: false);
        }

        private static void CollectAll ()
        {
            const int kCollectionPasses = 4;
            for (int pass = 0; pass < kCollectionPasses; ++pass)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>A node that can say how many rows are listening for its children</summary>
        private class CountingNode : ObservableTreeNode<CountingNode>, IObservableTreeNode
        {
            private readonly string m_name;
            private EventHandler<TreeNodeInsertedEventArgs> m_listeners;

            public CountingNode (string name)
            {
                m_name = name;
                this.CanHaveChildren = true;
            }

            event EventHandler<TreeNodeInsertedEventArgs> IObservableTreeNode.ChildInserted
            {
                add
                {
                    m_listeners += value;
                    this.ChildInserted += value;
                }
                remove
                {
                    m_listeners -= value;
                    this.ChildInserted -= value;
                }
            }

            public int ListenerCount => m_listeners?.GetInvocationList().Length ?? 0;

            public CountingNode AddNew (string name)
            {
                var child = new CountingNode(name);
                this.InsertChild(this.Children.Count, child);
                return child;
            }

            public override string ToString () => m_name;
        }

        private sealed class ExpandableNode : CountingNode, IExpandableNode
        {
            public ExpandableNode (string name) : base(name) { }

            public bool IsExpanded { get; set; }
        }
    }
}
