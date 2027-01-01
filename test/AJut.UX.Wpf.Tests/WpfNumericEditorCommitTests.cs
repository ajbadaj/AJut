namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What ending an edit does on the WPF NumericEditor, by Return and by focus leaving the field: the value takes the
    /// number that was typed, cut to the allowed decimal places, and the text shows what the value holds. The editor is
    /// templated, and the text, key and focus changes go through its own text box. WPF objects need an STA thread, so each
    /// test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfNumericEditorCommitTests
    {
        [TestMethod]
        [DataRow(eEditEnd.Return)]
        [DataRow(eEditEnd.LostFocus)]
        public void WpfNumericEditor_Commit_AFloatsText_ShowsOnlyWhatTheFloatHolds (eEditEnd editEnd)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(21.5f);

                test.Type("21.556677889");
                test.EndEdit(editEnd);

                Assert.AreEqual(21.556677889f, test.Editor.Value);
                Assert.AreEqual(21.556677889f.ToString(), test.TextBox.Text);
            });
        }

        [TestMethod]
        [DataRow(eEditEnd.Return, "", 0.00001, DisplayName = "Return, a number that shows with an exponent")]
        [DataRow(eEditEnd.LostFocus, "", 0.00001, DisplayName = "Lost focus, a number that shows with an exponent")]
        [DataRow(eEditEnd.Return, "de-DE", 0.75, DisplayName = "Return, a comma for the decimal point")]
        [DataRow(eEditEnd.LostFocus, "de-DE", 0.75, DisplayName = "Lost focus, a comma for the decimal point")]
        public void WpfNumericEditor_Commit_WithNothingTyped_KeepsTheValue (eEditEnd editEnd, string cultureName, double value)
        {
            RunInCulture(cultureName, () =>
            {
                var test = new EditorUnderTest(value);

                test.EndEdit(editEnd);

                Assert.AreEqual(value, test.Editor.Value);
                Assert.AreEqual(value.ToString(), test.TextBox.Text);
                Assert.AreEqual(0, test.EditsReported.Count, "Nothing was edited");
            });
        }

        [TestMethod]
        [DataRow(eEditEnd.Return)]
        [DataRow(eEditEnd.LostFocus)]
        public void WpfNumericEditor_Commit_WithNothingTyped_KeepsMorePlacesThanAllowed (eEditEnd editEnd)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(0.123456, decimalPlacesAllowed: 2);

                test.EndEdit(editEnd);

                Assert.AreEqual(0.123456, test.Editor.Value, "Focus passing through is not an edit, so it cuts nothing");
                Assert.AreEqual(0, test.EditsReported.Count);
            });
        }

        [TestMethod]
        [DataRow(eEditEnd.Return, "", "0.8565", 0.85, DisplayName = "Return, plain digits")]
        [DataRow(eEditEnd.LostFocus, "", "0.8565", 0.85, DisplayName = "Lost focus, plain digits")]
        [DataRow(eEditEnd.Return, "", ".567", 0.56, DisplayName = "Return, no leading zero")]
        [DataRow(eEditEnd.LostFocus, "", ".567", 0.56, DisplayName = "Lost focus, no leading zero")]
        [DataRow(eEditEnd.Return, "de-DE", "0,8565", 0.85, DisplayName = "Return, a comma for the decimal point")]
        [DataRow(eEditEnd.LostFocus, "de-DE", "0,8565", 0.85, DisplayName = "Lost focus, a comma for the decimal point")]
        public void WpfNumericEditor_Commit_TypedText_IsCutToTheAllowedPlaces_AndReportedThatWay (eEditEnd editEnd, string cultureName, string typed, double expectedValue)
        {
            RunInCulture(cultureName, () =>
            {
                var test = new EditorUnderTest(5.0, decimalPlacesAllowed: 2);

                test.Type(typed);
                test.EndEdit(editEnd);

                Assert.AreEqual(expectedValue, test.Editor.Value);
                Assert.AreEqual(expectedValue.ToString(), test.TextBox.Text);
                Assert.AreEqual(1, test.EditsReported.Count);
                Assert.AreEqual(5.0, test.EditsReported[0].OldValue);
                Assert.AreEqual(expectedValue, test.EditsReported[0].NewValue, "The edit is reported with the value it ended on");
            });
        }

        [TestMethod]
        [DataRow(eEditEnd.Return)]
        [DataRow(eEditEnd.LostFocus)]
        public void WpfNumericEditor_Commit_ErrorAndToolTip_OutOfBoundsTextKeepsItsPlaces_StillFlagged (eEditEnd editEnd)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(0.5, decimalPlacesAllowed: 2);
                test.Editor.Maximum = 1.0;

                // Cut to 2 places first, this would be 1.00, which is in range
                test.Type("1.005");
                test.EndEdit(editEnd);

                Assert.AreEqual("1.005", test.TextBox.Text);
                Assert.AreEqual(1.0, test.Editor.Value);
                Assert.IsTrue(test.Editor.DisplayValue.ShouldShowError);
            });
        }

        [TestMethod]
        [DataRow(eEditEnd.Return)]
        [DataRow(eEditEnd.LostFocus)]
        public void WpfNumericEditor_Commit_TextWithNoNumberInIt_PutsBackTheValue_AndReportsNoEdit (eEditEnd editEnd)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(5.0);

                test.Type("abc");
                test.EndEdit(editEnd);

                Assert.AreEqual("5", test.TextBox.Text);
                Assert.AreEqual(5.0, test.Editor.Value);
                Assert.AreEqual(0, test.EditsReported.Count);
            });
        }

        [TestMethod]
        [DataRow(eEditEnd.Return)]
        [DataRow(eEditEnd.LostFocus)]
        public void WpfNumericEditor_Commit_TextClearedAfterTyping_ReportsTheValueItEndedOn (eEditEnd editEnd)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(5.0, decimalPlacesAllowed: 2);

                // The value follows each keystroke, so it is 7 by the time the text is cleared
                test.Type("7");
                test.Type(string.Empty);
                test.EndEdit(editEnd);

                Assert.AreEqual("7", test.TextBox.Text);
                Assert.AreEqual(7.0, test.Editor.Value);
                Assert.AreEqual(1, test.EditsReported.Count, "The value changed, so the edit is reported");
                Assert.AreEqual(7.0, test.EditsReported[0].NewValue);
            });
        }

        [TestMethod]
        [DataRow(25.57, 1, 25.5, DisplayName = "Fewer places cut the value")]
        [DataRow(0.00001, 6, 0.00001, DisplayName = "Enough places keep a number that shows with an exponent")]
        public void WpfNumericEditor_DecimalPlacesAllowedChanged_CutsTheValueToThem (double value, int decimalPlacesAllowed, double expectedValue)
        {
            StaTestThread.Run(() =>
            {
                var test = new EditorUnderTest(value);

                test.Editor.DecimalPlacesAllowed = decimalPlacesAllowed;

                Assert.AreEqual(expectedValue, test.Editor.Value);
                Assert.AreEqual(expectedValue.ToString(), test.TextBox.Text);
            });
        }

        // ===========[ Helper Methods ]===================================
        // The culture is the shared STA thread's, so it is set there, and put back for the tests after this one
        private static void RunInCulture (string cultureName, Action body)
        {
            StaTestThread.Run(() =>
            {
                CultureInfo previousCulture = CultureInfo.CurrentCulture;
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
                try
                {
                    body();
                }
                finally
                {
                    CultureInfo.CurrentCulture = previousCulture;
                }
            });
        }

        // ===========[ Subclasses/structs ]===================================
        public enum eEditEnd
        {
            /// <summary>Return is pressed in the text box</summary>
            Return,

            /// <summary>Focus leaves the text box</summary>
            LostFocus,
        }

        /// <summary>A NumericEditor with its template applied and its text box focused, recording the edits it reports</summary>
        private sealed class EditorUnderTest
        {
            private static readonly Size kMeasureSize = new Size(200, 100);
            private readonly StandInPresentationSource m_keySource = new StandInPresentationSource();

            public EditorUnderTest (object value, int decimalPlacesAllowed = -1)
            {
                // The places come before the value, so setting them cuts nothing off it
                this.Editor = new NumericEditor { DecimalPlacesAllowed = decimalPlacesAllowed, Value = value };
                this.Editor.UserEditComplete += this.OnUserEditComplete;

                var host = new StackPanel();
                host.Children.Add(this.Editor);
                host.Measure(kMeasureSize);
                host.Arrange(new Rect(kMeasureSize));
                host.UpdateLayout();

                this.TextBox = (TextBox)this.Editor.Template.FindName("PART_TextArea", this.Editor);
                this.TextBox.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));
            }

            public NumericEditor Editor { get; }
            public TextBox TextBox { get; }
            public List<UserEditAppliedEventArgs> EditsReported { get; } = new List<UserEditAppliedEventArgs>();

            public void Type (string text)
            {
                this.TextBox.Text = text;
            }

            public void EndEdit (eEditEnd editEnd)
            {
                if (editEnd == eEditEnd.Return)
                {
                    this.TextBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, m_keySource, 0, Key.Return) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                }
                else
                {
                    this.TextBox.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
                }
            }

            private void OnUserEditComplete (object sender, UserEditAppliedEventArgs e)
            {
                this.EditsReported.Add(e);
            }
        }
    }
}
