namespace AJut.UX.Tests
{
    using System;
    using System.Collections.ObjectModel;
    using System.Runtime.CompilerServices;
    using AJut.Storage;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How the WPF FlatTreeListControl follows and lets go of its source: the rows it replaces stop listening, and a tree the
    /// app has dropped is not kept alive by a source that outlives it. Nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfFlatTreeLifetimeTests
    {
        // ===========[ Replacing the rows ]===================================
        [TestMethod]
        public void WpfFlatTree_RootItemsAdded_OneRowListensToEachRoot ()
        {
            const int kRootsAdded = 10;
            StaTestThread.Run(() =>
            {
                var first = new CountingNode();
                var roots = new ObservableCollection<IObservableTreeNode> { first };
                var tree = new FlatTreeListControl { RootItemsSource = roots };
                for (int index = 0; index < kRootsAdded; ++index)
                {
                    roots.Add(new CountingNode());
                }

                Assert.AreEqual(1, first.ListenerCount, "The rows each change replaced let go of the first root");

                roots.Clear();
                Assert.AreEqual(0, first.ListenerCount, "None is left once the root is gone");
                GC.KeepAlive(tree);
            });
        }

        [TestMethod]
        public void WpfFlatTree_RootReplaced_TheOldRootIsLetGo ()
        {
            StaTestThread.Run(() =>
            {
                var oldRoot = new CountingNode();
                var tree = new FlatTreeListControl { Root = oldRoot };
                tree.Root = new CountingNode();
                Assert.AreEqual(0, oldRoot.ListenerCount);
            });
        }

        [TestMethod]
        public void WpfFlatTree_RootItemsSourceReplaced_TheOldRootsAreLetGo ()
        {
            StaTestThread.Run(() =>
            {
                var oldRoot = new CountingNode();
                var tree = new FlatTreeListControl { RootItemsSource = new[] { oldRoot } };
                tree.RootItemsSource = new[] { new CountingNode() };
                Assert.AreEqual(0, oldRoot.ListenerCount);
            });
        }

        // ===========[ Dropping the tree ]===================================
        [TestMethod]
        public void WpfFlatTree_Dropped_ItsRootDoesNotKeepItAlive ()
        {
            StaTestThread.Run(() =>
            {
                var root = new CountingNode();
                WeakReference tree = MakeAbandonedTree(made => made.Root = root);
                CollectAll();
                Assert.IsFalse(tree.IsAlive);
                GC.KeepAlive(root);
            });
        }

        [TestMethod]
        public void WpfFlatTree_Dropped_ItsRootItemsDoNotKeepItAlive ()
        {
            StaTestThread.Run(() =>
            {
                var roots = new ObservableCollection<IObservableTreeNode> { new CountingNode() };
                WeakReference tree = MakeAbandonedTree(made => made.RootItemsSource = roots);
                CollectAll();
                Assert.IsFalse(tree.IsAlive);
                GC.KeepAlive(roots);
            });
        }

        // ===========[ Helper Methods ]===================================
        // Kept out of line so no local in the caller holds the tree
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeAbandonedTree (Action<FlatTreeListControl> setSource)
        {
            var tree = new FlatTreeListControl();
            setSource(tree);
            return new WeakReference(tree);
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
        private sealed class CountingNode : ObservableTreeNode<CountingNode>, IObservableTreeNode
        {
            private EventHandler<TreeNodeInsertedEventArgs> m_listeners;

            public CountingNode ()
            {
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
        }
    }
}
