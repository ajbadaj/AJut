namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// NumericEditor typed in, nudged and left for real. What a number becomes is AJut.UX's, and tested there. These are about the
    /// input getting to it, and what the editor shows for the answer.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class NumericEditorTests
    {
        private readonly List<object> m_values = new List<object>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private TestWindow m_secondWindow;
        private NumericEditor m_editor;
        private Gtk.Entry m_other;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                m_secondWindow?.Dispose();
                ThemedColors.UnloadTheme();
                ThemedColors.ChosenIsDark = null;
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, DisplayName = "Themed, light")]
        [DataRow(true, true, DisplayName = "Themed, dark")]
        public void TypedAndNudgedInEveryLook_KeepsItsTypeAndSaysEachChangeOnce (bool isThemed, bool isDark)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                ThemedColors.ChosenIsDark = isDark;
            });
            this.Show(editor => editor.Value = 5);

            this.TypeOver("12");
            GtkTestThread.WaitUntil(() => Equals(m_editor.Value, 12), "the typing reached the value, as an int");
            HiddenPointer.MoveTo(m_editor.IncreaseButton);
            GtkTestThread.WaitUntil(() => m_editor.IncreaseButton.CurrentState == eManagedButtonState.PointerOver, "the button noticed the pointer");
            HiddenPointer.Click(m_editor.IncreaseButton);
            GtkTestThread.WaitUntil(() => Equals(m_editor.Value, 13), "the button nudged it up");
            HiddenPointer.Click(m_editor.DecreaseButton);
            GtkTestThread.WaitUntil(() => Equals(m_editor.Value, 12), "the other nudged it down");

            Assert.AreEqual("12", this.ReadText());
            CollectionAssert.AreEqual(new object[] { 1, 12, 13, 12 }, m_values);
            Assert.IsTrue(GtkTestThread.Run(() => m_editor.TextField.HasFocus), "The buttons left the keyboard with the number");
        }

        [TestMethod]
        [DataRow("Up", 6.0)]
        [DataRow("Down", 4.0)]
        [DataRow("ctrl+Up", 10.0)]
        [DataRow("shift+Down", 4.5)]
        public void ArrowKey_NudgesByWhatItsModifierSays (string key, double expected)
        {
            this.Show(editor => editor.Value = 5.0);

            HiddenKeyboard.Focus(m_editor.TextField);
            HiddenKeyboard.Tap(key);

            GtkTestThread.WaitUntil(() => Equals(m_editor.Value, expected), $"{key} made it {expected}");
        }

        [TestMethod]
        public void IncreaseButton_HeldWithControl_RepeatsTheBigNudge ()
        {
            this.Show(editor => editor.Value = 0);
            HiddenKeyboard.Focus(m_editor.TextField);

            HiddenKeyboard.Press("Control_L");
            HiddenPointer.MoveTo(m_editor.IncreaseButton);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => m_values.Count > 2, "the held button repeated");
            HiddenPointer.Release();
            HiddenKeyboard.Release("Control_L");

            CollectionAssert.AreEqual(new object[] { 5, 10, 15 }, m_values.GetRange(0, 3));
        }

        [TestMethod]
        public void Nudged_WithTheCaretInsideTheNumber_LeavesItThere ()
        {
            this.Show(editor => editor.Value = 1234);
            HiddenKeyboard.Focus(m_editor.TextField);
            GtkTestThread.Run(() => m_editor.TextField.SetPosition(2));

            HiddenKeyboard.Tap("Up");
            GtkTestThread.WaitUntil(() => Equals(m_editor.Value, 1235), "the nudge");
            Assert.AreEqual(2, GtkTestThread.Run(m_editor.TextField.GetPosition));

            // And at the end of a text that has become shorter
            GtkTestThread.Run(() =>
            {
                m_editor.TextField.SetPosition(4);
                m_editor.Value = 7;
            });
            Assert.AreEqual(1, GtkTestThread.Run(m_editor.TextField.GetPosition));
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Return")]
        [DataRow(false, DisplayName = "Leaving the field")]
        public void OutOfRangeText_UnderFixOnCommit_SnapsWhenTheEditEnds (bool isReturn)
        {
            this.Show(editor =>
            {
                editor.Maximum = 10;
                editor.OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit;
                editor.Value = 5;
            });

            this.TypeOver("42");
            GtkTestThread.WaitUntil(() => Equals(m_editor.Value, 10), "the value stopped at the bound");
            Assert.AreEqual("42", this.ReadText(), "The text is left alone while it is typed");

            this.EndEdit(isReturn);
            GtkTestThread.WaitUntil(() => m_editor.TextField.GetText() == "10", "the text snapped to the bound");
        }

        // 5 is under the minimum, on the way to 25
        [TestMethod]
        public void WindowSwitchedAwayFromAndBack_KeepsTheHalfTypedNumber_AndTheCursor ()
        {
            this.ShowAtLeastTen();
            this.TypeOver("5");
            HiddenKeyboard.Tap("Left");
            GtkTestThread.WaitUntil(() => (m_editor.TextField.GetText() == "5") && (m_editor.TextField.GetPosition() == 0), "the cursor is before the 5");
            int changesBefore = GtkTestThread.Run(() => m_values.Count);

            this.SwitchToSecondWindow();
            Assert.AreEqual("5", this.ReadText(), "Going to another window ended the edit");

            HiddenKeyboard.SwitchTo(m_window.Window);
            Assert.AreEqual(changesBefore, GtkTestThread.Run(() => m_values.Count));
            HiddenKeyboard.Tap("2");
            GtkTestThread.WaitUntil(() => m_editor.TextField.GetText() == "25", "the rest of the number went in where the cursor was");
            Assert.AreEqual(25, GtkTestThread.Run(() => m_editor.Value));
        }

        // GTK says nothing of the field losing the focus then, since it had none to lose
        [TestMethod]
        public void FieldLeftWhileItsWindowIsNotActive_EndsTheEdit ()
        {
            this.ShowAtLeastTen();
            this.TypeOver("5");
            GtkTestThread.WaitUntil(() => m_editor.TextField.GetText() == "5", "the key was typed");
            this.SwitchToSecondWindow();
            Assert.AreEqual("5", this.ReadText(), "Going to another window ends nothing");
            GtkTestThread.Run(() => m_other.GrabFocus());
            Assert.AreEqual("10", this.ReadText());
        }

        [TestMethod]
        public void OutOfRangeText_UnderErrorAndToolTip_SaysSoUntilItIsPutRight ()
        {
            this.Show(editor =>
            {
                editor.Maximum = 10;
                editor.Value = 5;
            });
            int widthBefore = GtkTestThread.Run(m_editor.GetWidth);

            this.TypeOver("42");
            this.EndEdit(isReturn: true);
            GtkTestThread.WaitUntil(() => m_editor.ErrorMessage != null, "the error");
            Assert.AreEqual("42", this.ReadText());
            Assert.AreEqual(m_editor.ErrorMessage, GtkTestThread.Run(m_editor.GetTooltipText));
            Assert.IsTrue(GtkTestThread.Run(() => Gtk.Functions.TestAccessibleHasProperty(m_editor.TextField, Gtk.AccessibleProperty.Description)), "A screen reader hears it too");
            Assert.AreEqual(widthBefore, GtkTestThread.Run(m_editor.GetWidth), "The warning sign fits in the editor");

            this.TypeOver("7");
            GtkTestThread.WaitUntil(() => m_editor.ErrorMessage == null, "the error went");
            Assert.IsNull(GtkTestThread.Run(m_editor.GetTooltipText));
        }

        [TestMethod]
        public void MoreDecimalsThanAllowed_AreGoneFromTheTextOnceCommitted ()
        {
            this.Show(editor =>
            {
                editor.DecimalPlacesAllowed = 2;
                editor.Value = 0.5;
            });

            this.TypeOver("0.8565");
            this.EndEdit(isReturn: false);

            GtkTestThread.WaitUntil(() => m_editor.TextField.GetText() == "0.85", "the text says what the value holds");
            Assert.AreEqual(0.85, GtkTestThread.Run(() => m_editor.Value));
        }

        [TestMethod]
        public void ReadOnly_TypedInAndNudged_StaysAsItIs ()
        {
            this.Show(editor =>
            {
                editor.Value = 5;
                editor.IsReadOnly = true;
            });

            this.TypeOver("9");
            HiddenKeyboard.Tap("Return");
            HiddenKeyboard.Tap("Up");
            HiddenPointer.Click(m_editor.IncreaseButton);

            // Once this lands in the other field, everything before it has been dealt with
            HiddenKeyboard.Focus(m_other);
            HiddenKeyboard.Tap("x");
            GtkTestThread.WaitUntil(() => m_other.GetText() == "x", "the key after");
            Assert.AreEqual(0, m_values.Count);
            Assert.AreEqual("5", this.ReadText());
        }

        [TestMethod]
        public void BindValue_GoesBothWays ()
        {
            var model = new NumericSampleModel();
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(editor => bindings.BindValue(editor, model, nameof(model.Temperature), () => model.Temperature, value => model.Temperature = (float)value));
            Assert.AreEqual("21.5", this.ReadText());

            this.TypeOver("8.25");
            GtkTestThread.WaitUntil(() => model.Temperature == 8.25f, "the typing reached the source");
            GtkTestThread.Run(() => model.Temperature = 3f);
            GtkTestThread.WaitUntil(() => m_editor.TextField.GetText() == "3", "the source reached the editor");
            GtkTestThread.Run(bindings.Dispose);
        }

        [TestMethod]
        public void NumericEditor_UsedThenTakenOutOfTheWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(_Make, editor =>
            {
                HiddenPointer.Click(editor.IncreaseButton);
                GtkTestThread.WaitUntil(() => Equals(editor.Value, 6), "the click nudged");
                HiddenKeyboard.Focus(editor.TextField);
                HiddenKeyboard.Tap("9");
                GtkTestThread.WaitUntil(() => editor.ErrorMessage != null, "the typing went out of range");
            });

            NumericEditor _Make ()
            {
                NumericEditor editor = NumericEditor.New();
                editor.Value = 5;
                editor.Maximum = 8;
                editor.Label = "Size";
                return editor;
            }
        }

        // ===========[ Helper Methods ]===================================
        private void Show (Action<NumericEditor> style)
        {
            GtkTestThread.Run(() =>
            {
                m_editor = NumericEditor.New();
                style(m_editor);
                m_editor.ValueChanged += this.Editor_ValueChanged;
                m_other = Gtk.Entry.New();
                m_window = new TestWindow(m_editor, m_other);
            });
            GtkTestThread.WaitUntil(() => m_editor.GetMapped() && (m_editor.GetWidth() > 0), "the editor is showing");
        }

        private void ShowAtLeastTen ()
        {
            this.Show(editor =>
            {
                editor.Minimum = 10;
                editor.OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit;
                editor.Value = 40;
            });
        }

        private void SwitchToSecondWindow ()
        {
            m_secondWindow = GtkTestThread.Run(() => new TestWindow(Gtk.Entry.New()));
            HiddenKeyboard.SwitchTo(m_secondWindow.Window);
            GtkTestThread.WaitUntil(() => !m_window.Window.GetIsActive(), "the editor's window is no longer the active one");
        }

        private void Editor_ValueChanged (object sender, EventArgs e) => m_values.Add(m_editor.Value);
        private string ReadText () => GtkTestThread.Run(m_editor.TextField.GetText);

        // Selects what is there and types a key at a time, as a person does
        private void TypeOver (string text)
        {
            HiddenKeyboard.Focus(m_editor.TextField);
            HiddenKeyboard.Tap("ctrl+a");
            foreach (char character in text)
            {
                HiddenKeyboard.Tap(character == '.' ? "period" : character.ToString());
            }
        }

        private void EndEdit (bool isReturn)
        {
            if (isReturn)
            {
                HiddenKeyboard.Tap("Return");
            }
            else
            {
                HiddenKeyboard.Focus(m_other);
            }
        }
    }
}
