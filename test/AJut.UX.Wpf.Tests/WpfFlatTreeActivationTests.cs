namespace AJut.UX.Tests
{
    using System.Collections.Generic;
    using System.Windows;
    using System.Windows.Input;
    using System.Windows.Media;
    using AJut.Storage;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// When the WPF FlatTreeListControl raises ItemActivated: Enter on the selected row opens it without expanding or
    /// collapsing it, Enter from inside a row's own editor is left to that editor, and a double click on a row opens it
    /// after its expansion toggle. Enter comes in as a real KeyDown raised on the control; the double click comes in
    /// past the hit test, which is the platform's. WPF objects need an STA thread, so each test runs on one, and nothing
    /// is ever shown.
    /// </summary>
    [TestClass]
    public class WpfFlatTreeActivationTests
    {
        [TestMethod]
        public void WpfFlatTreeEnter_OnTheSelectedRow_ActivatesItAndLeavesItsExpansion ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem.Source;

                KeyEventArgs enter = tree.PressKey(Key.Enter, tree.Control);

                Assert.IsTrue(enter.Handled, "Enter on a selected row is taken");
                CollectionAssert.AreEqual(new[] { "Root collapsed" }, tree.Activated, "Enter opens the row; it does not expand it");
            });
        }

        [TestMethod]
        public void WpfFlatTreeEnter_NothingSelected_IsLeftForOthers ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();

                KeyEventArgs enter = tree.PressKey(Key.Enter, tree.Control);

                Assert.IsFalse(enter.Handled, "With nothing selected Enter goes on, to a default button say");
                Assert.AreEqual(0, tree.Activated.Count);
            });
        }

        [TestMethod]
        public void WpfFlatTreeEnter_FromAnEditorInARow_IsLeftToTheEditor ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem.Source;

                // Enter typed in a row's TextBox that the TextBox did not take bubbles up through the tree
                var editor = new System.Windows.Controls.TextBox();
                KeyEventArgs enter = tree.PressKey(Key.Enter, editor);

                Assert.IsFalse(enter.Handled);
                Assert.AreEqual(0, tree.Activated.Count);
            });
        }

        [TestMethod]
        public void WpfFlatTreeOtherKey_OnTheSelectedRow_ActivatesNothing ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem.Source;

                tree.PressKey(Key.Space, tree.Control);

                Assert.AreEqual(0, tree.Activated.Count);
            });
        }

        [TestMethod]
        public void WpfFlatTreeEnter_HeldDown_ActivatesOnce ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.SelectedItem = tree.RootItem.Source;

                // A synthesized KeyDown cannot say it is a repeat, so the repeats go through the key handling directly
                bool taken = tree.Control.HandleActivationKey(Key.Enter, isRepeat: false);
                taken &= tree.Control.HandleActivationKey(Key.Enter, isRepeat: true);
                taken &= tree.Control.HandleActivationKey(Key.Enter, isRepeat: true);

                Assert.IsTrue(taken, "The repeats are taken too, so they reach nothing else");
                Assert.AreEqual(1, tree.Activated.Count, "A held Enter opens the row once");
            });
        }

        [TestMethod]
        public void WpfFlatTreeDoubleClick_OnARow_TogglesItThenActivatesIt ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();

                tree.Control.OnRowDoubleClicked(tree.RootItem);

                CollectionAssert.AreEqual(new[] { "Root expanded" }, tree.Activated, "Expanded once, then opened");
            });
        }

        [TestMethod]
        public void WpfFlatTreeDoubleClick_ToggleOff_ActivatesWithoutExpanding ()
        {
            StaTestThread.Run(() =>
            {
                var tree = new TreeUnderTest();
                tree.Control.ShouldToggleExpandableItemExpansionOnDoubleClick = false;

                tree.Control.OnRowDoubleClicked(tree.RootItem);

                CollectionAssert.AreEqual(new[] { "Root collapsed" }, tree.Activated);
            });
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// A collapsed root with one child, shown as a tree, recording each row it activates and whether that row was
        /// expanded then
        /// </summary>
        private sealed class TreeUnderTest
        {
            private readonly StandInPresentationSource m_keySource = new StandInPresentationSource();

            public TreeUnderTest ()
            {
                var root = new NamedNode("Root") { CanHaveChildren = true };
                root.InsertChild(0, new NamedNode("Child"));

                this.Control = new FlatTreeListControl { Root = root };
                this.RootItem = this.Control.Items.RootNode;
                this.Control.ItemActivated += this.OnItemActivated;
            }

            public FlatTreeListControl Control { get; }
            public FlatTreeItem RootItem { get; }
            public List<string> Activated { get; } = new List<string>();

            /// <summary>
            /// Raises a key press on the tree as it arrives there from <paramref name="focused"/>, the element with focus:
            /// the args' original source is the focused element, as it is for a KeyDown bubbling up from inside a row
            /// </summary>
            public KeyEventArgs PressKey (Key key, UIElement focused)
            {
                // The first Source an args is given becomes its OriginalSource, and raising it only moves Source on
                var args = new KeyEventArgs(Keyboard.PrimaryDevice, m_keySource, 0, key) { RoutedEvent = Keyboard.KeyDownEvent };
                args.Source = focused;
                this.Control.RaiseEvent(args);
                return args;
            }

            private void OnItemActivated (object sender, FlatTreeItem item)
            {
                this.Activated.Add($"{item.Source} {(item.IsExpanded ? "expanded" : "collapsed")}");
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

        /// <summary>A KeyEventArgs needs a presentation source to say where the key came from, though nothing here reads it</summary>
        private sealed class StandInPresentationSource : PresentationSource
        {
            public override Visual RootVisual { get; set; }

            public override bool IsDisposed => false;

            protected override CompositionTarget GetCompositionTargetCore () => null;
        }
    }
}
