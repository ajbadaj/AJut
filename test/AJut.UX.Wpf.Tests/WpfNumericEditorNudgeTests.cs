namespace AJut.UX.Tests
{
    using System;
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

        // Bindings are handed the next object one after another, so a limit can arrive while Value still holds, and is
        //  still bound to, the last object's number
        [TestMethod]
        [DataRow(true, 10, false, DisplayName = "Maximum before Value")]
        [DataRow(false, 10, false, DisplayName = "Value before Maximum")]
        [DataRow(true, 50, false, DisplayName = "Maximum before Value, the same number in both")]
        [DataRow(true, 10, true, DisplayName = "Maximum before Value, the object one step down the path")]
        public void WpfNumericEditor_NextObjectShown_ItsLimitIsNotWrittenIntoTheLastOne (bool isLimitBoundFirst, int nextValue, bool isNested)
        {
            StaTestThread.Run(() =>
            {
                var last = new LimitedNumber { Value = 50, Maximum = 100 };
                var next = new LimitedNumber { Value = nextValue, Maximum = 20 };
                var holder = new LimitedNumberHolder { Shown = last };
                string prefix = isNested ? "Shown." : String.Empty;
                var editor = new NumericEditor { DataContext = isNested ? holder : last };
                if (isLimitBoundFirst)
                {
                    editor.SetBinding(NumericEditor.MaximumProperty, prefix + nameof(LimitedNumber.Maximum));
                    editor.SetBinding(NumericEditor.ValueProperty, prefix + nameof(LimitedNumber.Value));
                }
                else
                {
                    editor.SetBinding(NumericEditor.ValueProperty, prefix + nameof(LimitedNumber.Value));
                    editor.SetBinding(NumericEditor.MaximumProperty, prefix + nameof(LimitedNumber.Maximum));
                }

                var test = new EditorUnderTest(editor);
                StaTestThread.PumpDispatcher();
                Assert.AreEqual("50", test.TextBox.Text);

                holder.Shown = next;
                editor.DataContext = isNested ? holder : next;
                StaTestThread.PumpDispatcher();

                // A number that arrives when its limit is there already only shows capped
                Assert.AreEqual(50, last.Value);
                Assert.AreEqual(nextValue, next.Value);
                Assert.AreEqual(nextValue, editor.Value);
                Assert.AreEqual(Math.Min(nextValue, 20).ToString(), test.TextBox.Text);
            });
        }

        // The same, with the limits and the number handed on by one object that stays, and says one after another that they changed. The number
        //  is the next object's from the first of them on, so writing a capped one before all have arrived would put a wrong one into it.
        [TestMethod]
        [DataRow(10, 0, 20, DisplayName = "The next range is below the last number")]
        [DataRow(250, 200, 300, DisplayName = "The next range is above the last number")]
        public void WpfNumericEditor_NextObjectShownThroughOneThatStays_NeitherNumberChanges (int nextValue, int nextMinimum, int nextMaximum)
        {
            StaTestThread.Run(() =>
            {
                var last = new LimitedNumber { Value = 50, Minimum = 0, Maximum = 100 };
                var next = new LimitedNumber { Value = nextValue, Minimum = nextMinimum, Maximum = nextMaximum };
                var view = new CurrentNumber(last);
                var editor = new NumericEditor { DataContext = view };
                editor.SetBinding(NumericEditor.MinimumProperty, nameof(CurrentNumber.Minimum));
                editor.SetBinding(NumericEditor.MaximumProperty, nameof(CurrentNumber.Maximum));
                editor.SetBinding(NumericEditor.ValueProperty, nameof(CurrentNumber.Value));
                var test = new EditorUnderTest(editor);
                StaTestThread.PumpDispatcher();

                view.Show(next);
                StaTestThread.PumpDispatcher();

                Assert.AreEqual(50, last.Value);
                Assert.AreEqual(nextValue, next.Value);
                Assert.AreEqual(nextValue.ToString(), test.TextBox.Text);
            });
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Set")]
        [DataRow(true, DisplayName = "Bound")]
        public void WpfNumericEditor_MaximumLoweredOnTheObjectShown_ValueIsTheCappedNumber (bool isBound)
        {
            StaTestThread.Run(() =>
            {
                var shown = new LimitedNumber { Value = 50, Maximum = 100 };
                var editor = new NumericEditor { DataContext = shown, Value = 50, Maximum = 100 };
                if (isBound)
                {
                    editor.SetBinding(NumericEditor.MaximumProperty, nameof(LimitedNumber.Maximum));
                    editor.SetBinding(NumericEditor.ValueProperty, nameof(LimitedNumber.Value));
                }

                var test = new EditorUnderTest(editor);
                StaTestThread.PumpDispatcher();
                if (isBound)
                {
                    shown.Maximum = 20;
                }
                else
                {
                    editor.Maximum = 20;
                }

                Assert.AreEqual("20", test.TextBox.Text, "It shows at once");
                StaTestThread.PumpDispatcher();
                Assert.AreEqual(20, editor.Value);
                Assert.AreEqual(isBound ? 20 : 50, shown.Value);

                test.Press(Key.Down);
                Assert.AreEqual(19, editor.Value);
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
        private sealed class LimitedNumber : NotifyPropertyChanged
        {
            private int m_value;
            private object m_minimum;
            private object m_maximum;

            public int Value
            {
                get => m_value;
                set => this.SetAndRaiseIfChanged(ref m_value, value);
            }

            public object Minimum
            {
                get => m_minimum;
                set => this.SetAndRaiseIfChanged(ref m_minimum, value);
            }

            public object Maximum
            {
                get => m_maximum;
                set => this.SetAndRaiseIfChanged(ref m_maximum, value);
            }
        }

        private sealed class CurrentNumber (LimitedNumber current) : NotifyPropertyChanged
        {
            public object Minimum => current.Minimum;
            public object Maximum => current.Maximum;

            public int Value
            {
                get => current.Value;
                set => current.Value = value;
            }

            public void Show (LimitedNumber next)
            {
                current = next;
                this.RaisePropertiesChanged(nameof(this.Minimum), nameof(this.Maximum), nameof(this.Value));
            }
        }

        private sealed class LimitedNumberHolder : NotifyPropertyChanged
        {
            private LimitedNumber m_shown;

            public LimitedNumber Shown
            {
                get => m_shown;
                set => this.SetAndRaiseIfChanged(ref m_shown, value);
            }
        }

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
