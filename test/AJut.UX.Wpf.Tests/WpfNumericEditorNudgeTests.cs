namespace AJut.UX.Tests
{
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Where a nudge steps from on the WPF NumericEditor: the value the editor really holds, whatever the text says. The
    /// arrow keys go through the editor's own text box. WPF objects need an STA thread, so each test runs on one, and
    /// nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfNumericEditorNudgeTests
    {
        [TestMethod]
        [DataRow(Key.Up, 44)]
        [DataRow(Key.Down, 42)]
        public void WpfNumericEditor_Nudge_OnRefusedText_StepsFromTheValue_WithNoMinimum (Key arrow, int expectedValue)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(new NumericEditor { Value = 43 });
                test.TextBox.Text = "43.5";

                test.Press(arrow);

                Assert.AreEqual(expectedValue, test.Editor.Value);
                Assert.AreEqual(expectedValue.ToString(), test.TextBox.Text);
                Assert.IsFalse(test.Editor.DisplayValue.IsTextInErrorState);
            });
        }

        [TestMethod]
        [DataRow("43.5", 42, DisplayName = "Refused text steps from the value before it")]
        [DataRow("5500", 99, DisplayName = "Text past the maximum steps from the maximum")]
        public void WpfNumericEditor_NudgeDown_OnTextInError_DoesNotJumpToABound (string typed, int expectedValue)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(new NumericEditor { Value = 43, Minimum = 0, Maximum = 100 });
                test.TextBox.Text = typed;

                test.Press(Key.Down);

                Assert.AreEqual(expectedValue, test.Editor.Value);
                Assert.AreEqual(expectedValue.ToString(), test.TextBox.Text);
            });
        }

        // An inspector moves from one object to the next, and the new object's Value arrives before its Maximum
        [TestMethod]
        public void WpfNumericEditor_MaximumRaisedAfterTheValue_StepsFromTheValue ()
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(new NumericEditor { Value = 43, Maximum = 100 });

                test.Editor.Value = 500;
                test.Editor.Maximum = 1000;
                Assert.AreEqual("500", test.TextBox.Text);

                test.Press(Key.Up);
                Assert.AreEqual(501, test.Editor.Value);
            });
        }

        [TestMethod]
        [DataRow(0.5, Key.Up, 6, DisplayName = "Half a step up")]
        [DataRow(0.5, Key.Down, 4, DisplayName = "Half a step down")]
        [DataRow(2.5, Key.Up, 8, DisplayName = "Two and a half up")]
        [DataRow(1E+10, Key.Up, int.MaxValue, DisplayName = "A step an int can't hold")]
        public void WpfNumericEditor_Nudge_OnAnInteger_TakesAWholeStep (double nudge, Key arrow, int expectedValue)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(new NumericEditor { Value = 5, Nudge = nudge });

                test.Press(arrow);

                Assert.AreEqual(expectedValue, test.Editor.Value);
                Assert.AreEqual(expectedValue.ToString(), test.TextBox.Text);
            });
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>A NumericEditor with its template applied and its text box focused</summary>
        private sealed class EditorUnderTest
        {
            private static readonly Size kMeasureSize = new Size(200, 100);
            private readonly StandInPresentationSource m_keySource = new StandInPresentationSource();

            public EditorUnderTest (NumericEditor editor)
            {
                this.Editor = editor;
                var host = new StackPanel();
                host.Children.Add(editor);
                host.Measure(kMeasureSize);
                host.Arrange(new Rect(kMeasureSize));
                host.UpdateLayout();

                this.TextBox = (TextBox)editor.Template.FindName("PART_TextArea", editor);
                this.TextBox.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));
            }

            public NumericEditor Editor { get; }
            public TextBox TextBox { get; }

            public void Press (Key key)
            {
                this.TextBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, m_keySource, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            }
        }
    }
}
