namespace AJut.UX.Tests
{
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Media;
    using System.Windows.Threading;
    using AJut.Storage;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What Left does on the WPF FlatTreeListControl: on a collapsed row, or a row with no children, it selects the row's
    /// parent, and Left or Right typed in an editor inside a row is left to the editor. The tree is templated and laid out
    /// so selection runs through its list as it does on screen, and the keys come in as real KeyUps raised on the control.
    /// WPF objects need an STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfFlatTreeArrowKeyTests
    {
        private static readonly Size kMeasureSize = new Size(400, 400);

        [TestMethod]
        public void WpfFlatTreeLeft_OnACollapsedRow_SelectsItsParent ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Branch.IsExpanded = false;
                tree.Select(tree.Branch);

                tree.ReleaseKey(Key.Left, tree.Control);

                Assert.AreSame(tree.Root.Source, tree.Control.SelectedItem, "Left on a collapsed row moves the selection to its parent");
                Assert.IsFalse(tree.Branch.IsExpanded);
            });
        }

        [TestMethod]
        public void WpfFlatTreeLeft_OnARowWithNoChildren_SelectsItsParent ()
        {
            StaTestThread.Run(() =>
            {
                // Built with StartItemsExpanded, so the row with no children says it is expanded too
                var tree = new TreeUnderTest();
                tree.Select(tree.Leaf);

                tree.ReleaseKey(Key.Left, tree.Control);

                Assert.AreSame(tree.Branch.Source, tree.Control.SelectedItem, "Left on a row with no children moves the selection to its parent");
            });
        }

        [TestMethod]
        public void WpfFlatTreeLeftAndRight_TypedInAnEditorInARow_LeaveTheTreeAlone ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Select(tree.Branch);

                // Left or Right moving the caret in a row's TextBox still bubbles its KeyUp up through the tree
                var editor = new TextBox();
                tree.ReleaseKey(Key.Left, editor);
                Assert.IsTrue(tree.Branch.IsExpanded, "Left in an editor does not collapse the selected row");
                Assert.AreSame(tree.Branch.Source, tree.Control.SelectedItem, "Left in an editor does not move the selection");

                tree.Branch.IsExpanded = false;
                tree.ReleaseKey(Key.Right, editor);
                Assert.IsFalse(tree.Branch.IsExpanded, "Right in an editor does not expand the selected row");
            });
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Root, Branch and Leaf in a line, built expanded, templated and laid out the way a shown tree is</summary>
        private sealed class TreeUnderTest
        {
            private readonly StandInPresentationSource m_keySource = new StandInPresentationSource();

            public TreeUnderTest ()
            {
                var root = new NamedNode("Root");
                var branch = new NamedNode("Branch");
                root.AddChild(branch);
                branch.AddChild(new NamedNode("Leaf"));

                this.Control = new FlatTreeListControl { StartItemsExpanded = true, Root = root };
                this.Root = this.Control.Items.RootNode;
                this.Branch = this.Root.AllChildren.Single();
                this.Leaf = this.Branch.AllChildren.Single();

                var host = new Grid();
                host.Children.Add(this.Control);
                host.Measure(kMeasureSize);
                host.Arrange(new Rect(kMeasureSize));
                host.UpdateLayout();
                PumpDispatcher();
            }

            public FlatTreeListControl Control { get; }
            public FlatTreeItem Root { get; }
            public FlatTreeItem Branch { get; }
            public FlatTreeItem Leaf { get; }

            public void Select (FlatTreeItem item)
            {
                this.Control.SelectedItem = item.Source;
                Assert.AreEqual(1, this.Control.SelectedItems.Count, "The selection reached the list");
            }

            /// <summary>
            /// Raises a key's release on the tree as it arrives there from <paramref name="focused"/>, the element with focus:
            /// the args' original source is the focused element, as it is for a KeyUp bubbling up from inside a row
            /// </summary>
            public void ReleaseKey (Key key, UIElement focused)
            {
                // The first Source an args is given becomes its OriginalSource, and raising it only moves Source on
                var args = new KeyEventArgs(Keyboard.PrimaryDevice, m_keySource, 0, key) { RoutedEvent = Keyboard.KeyUpEvent };
                args.Source = focused;
                this.Control.RaiseEvent(args);
            }

            // Runs what the dispatcher has queued, so the list builds its rows the way a shown one would
            private static void PumpDispatcher ()
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new DispatcherOperationCallback(EndFrame), frame);
                Dispatcher.PushFrame(frame);
            }

            private static object EndFrame (object frame)
            {
                ((DispatcherFrame)frame).Continue = false;
                return null;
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

        /// <summary>A KeyEventArgs needs a presentation source to say where the key came from, though nothing here reads it</summary>
        private sealed class StandInPresentationSource : PresentationSource
        {
            public override Visual RootVisual { get; set; }

            public override bool IsDisposed => false;

            protected override CompositionTarget GetCompositionTargetCore () => null;
        }
    }
}
