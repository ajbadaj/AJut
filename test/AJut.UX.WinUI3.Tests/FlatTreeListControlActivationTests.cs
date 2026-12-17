namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using AJut.Storage;
    using AJut.UX.Controls;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using VirtualKey = Windows.System.VirtualKey;

    /// <summary>
    /// When a <see cref="FlatTreeListControl"/> raises ItemActivated: Enter on the selected row opens it once, held or not,
    /// without expanding or collapsing it, and a double click on a row opens it after its expansion toggle and
    /// ItemDoubleClicked. Which element had focus when Enter came in is the platform's, so the showroom carries that. Left
    /// on a row with no children selects its parent; it shares this class's XAML thread, for the reason below.
    /// </summary>
    /// <remarks>
    /// A WinUI3 control can only be made on a thread with XAML started, so the class runs its tests on one dispatcher queue
    /// thread with XAML started there, and each test hands its results back and asserts here, since an assert thrown on
    /// that thread never reaches MSTest (debug fact winui3-tests-can-make-dependency). One thread for the class, not one
    /// per test: a control's property change callbacks run only on the first XAML thread that used it, so on a second
    /// thread setting Root built no rows (debug fact net-enum-dependency-property). The control is never templated or
    /// shown.
    /// </remarks>
    [TestClass]
    public class FlatTreeListControlActivationTests
    {
        private static readonly TimeSpan kGenerousWait = TimeSpan.FromSeconds(60);

        private static DispatcherQueueController g_xamlThread;
        private static WindowsXamlManager g_xaml;

        // ===========[ Setup/Construction/Teardown ]===================================
        [ClassInitialize]
        public static void StartXamlThread (TestContext context)
        {
            g_xamlThread = DispatcherQueueController.CreateOnDedicatedThread();
            RunOnXamlThread(() => g_xaml = WindowsXamlManager.InitializeForCurrentThread());
        }

        [ClassCleanup]
        public static void StopXamlThread ()
        {
            RunOnXamlThread(() =>
            {
                g_xaml.Dispose();
                return true;
            });

            g_xamlThread.ShutdownQueueAsync().AsTask().Wait(kGenerousWait);
        }

        [TestMethod]
        public void FlatTreeEnter_OnTheSelectedRow_ActivatesItAndLeavesItsExpansion ()
        {
            KeyOutcome outcome = RunOnXamlThread(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem;
                bool taken = tree.Control.HandleActivationKey(VirtualKey.Enter, isRepeat: false);
                return new KeyOutcome(taken, tree.Activated.Count, tree.ActivatedOnly(tree.RootItem), tree.RootItem.IsExpanded);
            });

            Assert.IsTrue(outcome.Taken, "Enter on a selected row is taken");
            Assert.AreEqual(1, outcome.Activations);
            Assert.IsTrue(outcome.ActivatedTheSelectedRow);
            Assert.IsFalse(outcome.IsExpandedAfter, "Enter opens the row; it does not expand it");
        }

        [TestMethod]
        public void FlatTreeEnter_HeldDown_ActivatesOnceAndTakesTheRepeats ()
        {
            KeyOutcome outcome = RunOnXamlThread(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem;
                bool taken = tree.Control.HandleActivationKey(VirtualKey.Enter, isRepeat: false);
                taken &= tree.Control.HandleActivationKey(VirtualKey.Enter, isRepeat: true);
                taken &= tree.Control.HandleActivationKey(VirtualKey.Enter, isRepeat: true);
                return new KeyOutcome(taken, tree.Activated.Count, tree.ActivatedOnly(tree.RootItem), tree.RootItem.IsExpanded);
            });

            Assert.IsTrue(outcome.Taken, "The repeats are taken too, so they reach nothing else");
            Assert.AreEqual(1, outcome.Activations, "A held Enter opens the row once");
        }

        [TestMethod]
        public void FlatTreeEnter_NothingSelected_IsLeftForOthers ()
        {
            KeyOutcome outcome = RunOnXamlThread(() =>
            {
                var tree = new TreeUnderTest();
                bool taken = tree.Control.HandleActivationKey(VirtualKey.Enter, isRepeat: false);
                return new KeyOutcome(taken, tree.Activated.Count, false, tree.RootItem.IsExpanded);
            });

            Assert.IsFalse(outcome.Taken, "With nothing selected Enter goes on, to a default button say");
            Assert.AreEqual(0, outcome.Activations);
        }

        [TestMethod]
        public void FlatTreeOtherKey_OnTheSelectedRow_ActivatesNothing ()
        {
            KeyOutcome outcome = RunOnXamlThread(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem;
                bool taken = tree.Control.HandleActivationKey(VirtualKey.Space, isRepeat: false);
                return new KeyOutcome(taken, tree.Activated.Count, false, tree.RootItem.IsExpanded);
            });

            Assert.IsFalse(outcome.Taken);
            Assert.AreEqual(0, outcome.Activations);
        }

        [TestMethod]
        public void FlatTreeDoubleClick_OnARow_TogglesItThenRaisesDoubleClickedAndActivatedForIt ()
        {
            List<string> raised = RunOnXamlThread(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.OnRowDoubleClicked(tree.RootItem);
                return tree.Raised;
            });

            CollectionAssert.AreEqual(
                new[] { "ItemDoubleClicked Root expanded", "ItemActivated Root expanded" },
                raised,
                "Expanded once before either event, then ItemDoubleClicked, then ItemActivated, both for the clicked row"
            );
        }

        [TestMethod]
        public void FlatTreeDoubleClick_ToggleOff_ActivatesWithoutExpanding ()
        {
            List<string> raised = RunOnXamlThread(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.ShouldToggleExpansionOnDoubleClick = false;
                tree.Control.OnRowDoubleClicked(tree.RootItem);
                return tree.Raised;
            });

            CollectionAssert.AreEqual(new[] { "ItemDoubleClicked Root collapsed", "ItemActivated Root collapsed" }, raised);
        }

        [TestMethod]
        public void FlatTreeLeft_OnARowWithNoChildren_SelectsItsParent ()
        {
            string selectedAfter = RunOnXamlThread(() =>
            {
                // Built with StartItemsExpanded, so the row with no children says it is expanded too
                var root = new NamedNode("Root") { CanHaveChildren = true };
                var branch = new NamedNode("Branch") { CanHaveChildren = true };
                root.InsertChild(0, branch);
                branch.InsertChild(0, new NamedNode("Leaf"));
                var control = new FlatTreeListControl { StartItemsExpanded = true, Root = root };
                FlatTreeItem leaf = control.Items.RootNode.AllChildren.Single().AllChildren.Single();
                control.SelectedItems.Add(leaf);
                control.SelectedItem = leaf;

                // The selection itself moves through the templated ListView, so read where Left sends it
                List<FlatTreeItem> selectionAfter = control.HandleExpansionKey(isLeft: true);
                return string.Join(",", selectionAfter.Select(item => item.Source.ToString()));
            });

            Assert.AreEqual("Branch", selectedAfter, "Left on a row with no children moves the selection to its parent");
        }

        // ===========[ Hosting ]===================================
        /// <summary>Runs work on the class's XAML thread, and hands back what it returns</summary>
        private static T RunOnXamlThread<T> (Func<T> work)
        {
            var finished = new ManualResetEventSlim(false);
            T result = default;
            Exception failure = null;

            bool queued = g_xamlThread.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    result = work();
                }
                catch (Exception e)
                {
                    failure = e;
                }

                finished.Set();
            });

            Assert.IsTrue(queued, "The work was queued");
            bool didFinish = finished.Wait(kGenerousWait);

            if (failure != null)
            {
                throw new AssertFailedException("The work on the XAML thread threw: " + failure);
            }

            Assert.IsTrue(didFinish, "The work on the XAML thread finished");
            return result;
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record KeyOutcome (bool Taken, int Activations, bool ActivatedTheSelectedRow, bool IsExpandedAfter);

        /// <summary>A collapsed root with one child, shown as a tree, recording what the tree raises</summary>
        private sealed class TreeUnderTest
        {
            public TreeUnderTest ()
            {
                var root = new NamedNode("Root") { CanHaveChildren = true };
                root.InsertChild(0, new NamedNode("Child"));

                this.Control = new FlatTreeListControl { Root = root };
                this.RootItem = this.Control.Items.RootNode;
                this.Control.ItemDoubleClicked += this.OnItemDoubleClicked;
                this.Control.ItemActivated += this.OnItemActivated;
            }

            public FlatTreeListControl Control { get; }
            public FlatTreeItem RootItem { get; }
            public List<FlatTreeItem> Activated { get; } = new List<FlatTreeItem>();

            /// <summary>Each event raised, in order, with the row it carried and whether that row was expanded then</summary>
            public List<string> Raised { get; } = new List<string>();

            public bool ActivatedOnly (FlatTreeItem item) => this.Activated.Count > 0 && this.Activated.TrueForAll(activated => activated == item);

            private void OnItemDoubleClicked (object sender, FlatTreeItem item) => this.Record("ItemDoubleClicked", item);

            private void OnItemActivated (object sender, FlatTreeItem item)
            {
                this.Activated.Add(item);
                this.Record("ItemActivated", item);
            }

            private void Record (string eventName, FlatTreeItem item)
            {
                this.Raised.Add($"{eventName} {item.Source} {(item.IsExpanded ? "expanded" : "collapsed")}");
            }
        }

        private sealed class NamedNode : ObservableTreeNode<NamedNode>
        {
            private readonly string m_name;

            public NamedNode (string name)
            {
                m_name = name;
            }

            public override string ToString () => m_name;
        }
    }
}
