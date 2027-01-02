namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using AJut.DateAndTime;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// DateTimeEditIngressControl typed in, left, and picked from. What text comes to and when an edit is complete are AJut.UX's, and
    /// tested there. These are about the input getting to it, and what the control does with the answer.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class DateTimeEditIngressControlTests
    {
        private static readonly DateTime kStart = new DateTime(2026, 3, 14, 15, 9, 0);

        private readonly List<UserEditAppliedEventArgs> m_edits = new List<UserEditAppliedEventArgs>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private TestWindow m_secondWindow;
        private DateTimeEditIngressControl m_control;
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

        // ===========[ Typing ]===================================
        [TestMethod]
        [DataRow(false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, DisplayName = "Themed, light")]
        [DataRow(true, true, DisplayName = "Themed, dark")]
        public void TypedInEveryLook_IsJudgedAtEachKey_AndTakenOnReturn (bool isThemed, bool isDark)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                ThemedColors.ChosenIsDark = isDark;
            });
            this.Show();
            int widthBefore = GtkTestThread.Run(m_control.GetWidth);

            this.TypeOver("2026-05-0");
            GtkTestThread.WaitUntil(() => !m_control.IsTextValid && (m_control.GetTooltipText() == m_control.InvalidTextReason), "half a date is no date");
            Assert.IsTrue(GtkTestThread.Run(() => Gtk.Functions.TestAccessibleHasProperty(m_control.TextField, Gtk.AccessibleProperty.Description)), "A screen reader hears why");
            HiddenKeyboard.Tap("Return");
            HiddenKeyboard.Tap("6");
            GtkTestThread.WaitUntil(() => m_control.IsTextValid, "the date is whole");
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_control.EditDateTime), "Typing takes nothing yet, and neither did Return on half a date");

            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 5, 6), "Return took it");
            Assert.AreEqual(widthBefore, GtkTestThread.Run(m_control.GetWidth), "The warning sign fits in the control");
            Assert.AreEqual(1, m_edits.Count);
            Assert.AreEqual(kStart, m_edits[0].OldValue);
        }

        [TestMethod]
        public void LeavingTheField_TakesWhatIsTyped_AndEscapePutsTheValueBack ()
        {
            this.Show();
            string before = this.ReadText();
            this.TypeOver("2026-05-06");
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => m_control.TextField.GetText() == before, "Escape put the value back");

            this.TypeOver("2026-07-08");
            HiddenKeyboard.Focus(m_other);
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 7, 8), "leaving the field took it");
            Assert.AreEqual(1, m_edits.Count, "Escape was no edit");
        }

        // 2026-1-25 is a date already, on the way to 2026-12-25
        [TestMethod]
        public void WindowSwitchedAwayFromAndBack_KeepsTheHalfTypedDate_AndTheCursor ()
        {
            this.Show();
            this.TypeOver("2026-1-25");
            HiddenKeyboard.Tap("Left");
            HiddenKeyboard.Tap("Left");
            HiddenKeyboard.Tap("Left");
            GtkTestThread.WaitUntil(() => m_control.TextField.GetPosition() == "2026-1".Length, "the cursor is after the month");

            this.SwitchToSecondWindow();
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_control.EditDateTime), "Going to another window took the half-typed date");
            Assert.AreEqual("2026-1-25", this.ReadText());

            HiddenKeyboard.SwitchTo(m_window.Window);
            HiddenKeyboard.Tap("2");
            GtkTestThread.WaitUntil(() => m_control.TextField.GetText() == "2026-12-25", "the rest of the month went in where the cursor was");
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_control.EditDateTime));
            Assert.AreEqual(0, m_edits.Count);

            HiddenPointer.Click(m_other);
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 12, 25), "leaving the field took it");
            Assert.AreEqual(1, m_edits.Count);
            Assert.AreEqual(kStart, m_edits[0].OldValue);
        }

        // GTK says nothing of the field losing the focus then, since it had none to lose
        [TestMethod]
        [DataRow("focus moved")]
        [DataRow("hidden")]
        [DataRow("removed")]
        [DataRow("window hidden")]
        [DataRow("window closed")]
        public void FieldLeftWhileItsWindowIsNotActive_TakesWhatIsTyped (string how)
        {
            this.Show();
            this.TypeOver("2026-07-08");
            this.SwitchToSecondWindow();
            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(kStart, m_control.EditDateTime, "Nothing is taken by going to another window");
                switch (how)
                {
                    case "focus moved": m_other.GrabFocus(); break;
                    case "hidden": m_control.SetVisible(false); break;
                    case "removed": m_window.Remove(m_control); break;
                    case "window hidden": m_window.Window.SetVisible(false); break;
                    default: m_window.Window.Close(); break;
                }

                Assert.AreEqual(new DateTime(2026, 7, 8), m_control.EditDateTime);
                Assert.AreEqual(1, m_edits.Count);
            });
        }

        [TestMethod]
        public void WindowClosedWhileTyping_TakesWhatIsTyped ()
        {
            this.Show();
            this.TypeOver("2026-07-08");
            GtkTestThread.WaitUntil(() => m_control.TextField.GetText() == "2026-07-08", "the date was typed");
            GtkTestThread.Run(m_window.Window.Close);
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 7, 8), "closing the window took it");
            Assert.AreEqual(1, m_edits.Count);
        }

        [TestMethod]
        public void ReadOnly_TakesNoTypingAndNoPicks_AndStillOpens ()
        {
            this.Show(control => control.IsReadOnly = true);
            this.TypeOver("2");
            this.OpenPickers();
            Gtk.Widget day = this.FindDay(20);
            HiddenPointer.Click(day);
            GtkTestThread.WaitUntil(() => m_control.Calendar.GetDate().GetDayOfMonth() == kStart.Day, "the day picked was put back");
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_control.EditDateTime));
            Assert.IsTrue(GtkTestThread.Run(() => m_control.ShowEditDisplay));
        }

        // ===========[ Picking ]===================================
        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void DayPicked_WithOnlyADateToPick_IsTakenAndClosesThePickers (bool isThemed)
        {
            if (isThemed)
            {
                GtkTestThread.Run(() => ThemedColors.LoadTheme());
            }

            this.Show();
            this.OpenPickers();
            HiddenPointer.Click(this.FindDay(20));
            GtkTestThread.WaitUntil(() => !m_control.ShowEditDisplay, "the pick closed the pickers");
            Assert.AreEqual(new DateTime(2026, 3, 20), GtkTestThread.Run(() => m_control.EditDateTime.Value.Date));
            Assert.AreEqual(1, m_edits.Count);

            // They open again, on the day picked. GTK keeps every click for them until they have faded out.
            GtkTestThread.WaitUntil(() => !m_control.Calendar.GetMapped(), "the pickers are gone");
            this.OpenPickers();
            Assert.AreEqual(20, GtkTestThread.Run(() => m_control.Calendar.GetDate().GetDayOfMonth()));
        }

        [TestMethod]
        public void Pickers_Closed_LetGoOfTheirWindowAndOpenAgain ()
        {
            this.Show();
            for (int opening = 0; opening < 2; ++opening)
            {
                this.OpenPickers();
                HiddenKeyboard.Tap("Escape");
                GtkTestThread.WaitUntil(() => !m_control.ShowEditDisplay, "Escape closed them");
                PopoverCheck.WaitUntilClosedOnesAreLetGo(m_control);
            }
        }

        [TestMethod]
        public void MonthPaged_PicksNothing_AndTheSameDayThereCanBePicked ()
        {
            this.Show();
            this.OpenPickers();
            HiddenPointer.Click(this.FindNextMonthButton());
            GtkTestThread.WaitUntil(() => m_control.Calendar.GetDate().GetMonth() == 4, "it shows the next month");
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_control.EditDateTime));
            Assert.IsTrue(GtkTestThread.Run(() => m_control.ShowEditDisplay));

            HiddenPointer.Click(this.FindDay(kStart.Day));
            GtkTestThread.WaitUntil(() => !m_control.ShowEditDisplay, "the pick closed the pickers");
            Assert.AreEqual(new DateTime(2026, 4, 14), GtkTestThread.Run(() => m_control.EditDateTime.Value.Date));
        }

        [TestMethod]
        public void TimeStepped_ChangesTheValueAtOnce_AndTheEditIsCompleteOnClosing ()
        {
            this.Show(control =>
            {
                control.IncludeTime = true;
                control.TimeFormat = eTimeFormat.TwentyFourHour;
            });
            this.OpenPickers();
            HiddenPointer.Click(m_control.TimeEditor.Minute.IncreaseButton);
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 3, 14, 15, 10, 0), "a minute more");
            HiddenPointer.Click(this.FindDay(20));
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 3, 20, 15, 10, 0), "the day, at the time it held");
            Assert.AreEqual(0, m_edits.Count);

            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => m_edits.Count == 1, "closing completed the edit");
            Assert.AreEqual(kStart, m_edits[0].OldValue);
        }

        [TestMethod]
        [DataRow(11, 1, 12, DisplayName = "11 AM on to noon")]
        [DataRow(12, -1, 11, DisplayName = "Noon back to 11 AM")]
        [DataRow(12, 1, 13, DisplayName = "Noon on to 1 PM")]
        [DataRow(23, 1, 0, DisplayName = "11 PM on to midnight")]
        public void TwelveHourClock_HourStepped_GoesOnAsAClockDoes (int hour, int step, int expected) => GtkTestThread.Run(() =>
        {
            TimeOfDayEditor editor = TimeOfDayEditor.New();
            int picks = 0;
            editor.TimePicked += (sender, e) => ++picks;
            editor.Show(new TimeSpan(hour, 30, 0), usesTwelveHourClock: true);
            Assert.AreEqual(0, picks);

            PressStep(editor.Hour, isUp: step > 0);
            Assert.AreEqual(new TimeSpan(expected, 30, 0), editor.Time);
            Assert.AreEqual(1, picks);
        });

        [TestMethod]
        public void TwelveHourClock_HourTyped_StaysInItsHalfOfTheDay_AndTheButtonChangesTheHalf () => GtkTestThread.Run(() =>
        {
            TimeOfDayEditor editor = TimeOfDayEditor.New();
            editor.Show(new TimeSpan(11, 5, 0), usesTwelveHourClock: true);
            Assert.AreEqual("05", editor.Minute.Text);

            // Typed, 12 beside AM is midnight, where a step to it is noon
            editor.Hour.TextField.SetText("12");
            editor.TakeWhatIsTyped();
            Assert.AreEqual(new TimeSpan(0, 5, 0), editor.Time);
            editor.HalfOfDay.PerformClick();
            Assert.AreEqual(new TimeSpan(12, 5, 0), editor.Time);
        });

        // What each comes to is TimeOfDayRules', as on WPF. A box with no hour or minute in it goes back to the one it had.
        [TestMethod]
        [DataRow(8, "15", true, 15, "3", DisplayName = "15 at 8 AM")]
        [DataRow(12, "15", true, 15, "3", DisplayName = "15 at noon")]
        [DataRow(20, "0", true, 0, "12", DisplayName = "0 at 8 PM")]
        [DataRow(15, "9", true, 21, "9", DisplayName = "9 at 3 PM")]
        [DataRow(8, "", true, 8, "8", DisplayName = "Cleared, on a twelve hour clock")]
        [DataRow(8, "", false, 8, "8", DisplayName = "Cleared, on a twenty four hour clock")]
        [DataRow(8, "99", true, 8, "8", DisplayName = "No hour, on a twelve hour clock")]
        [DataRow(8, "99", false, 8, "8", DisplayName = "No hour, on a twenty four hour clock")]
        [DataRow(8, "15", false, 15, "15", DisplayName = "15 on a twenty four hour clock")]
        public void HourTyped_IsReadAsAnHour_OrPutBack (int hour, string typed, bool usesTwelveHourClock, int expected, string shown) => GtkTestThread.Run(() =>
        {
            TimeOfDayEditor editor = TimeOfDayEditor.New();
            int picks = 0;
            editor.TimePicked += (sender, e) => ++picks;
            editor.Show(new TimeSpan(hour, 5, 0), usesTwelveHourClock);
            editor.Hour.TextField.SetText(typed);
            editor.TakeWhatIsTyped();
            Assert.AreEqual(new TimeSpan(expected, 5, 0), editor.Time);
            Assert.AreEqual(shown, editor.Hour.Text);
            Assert.AreEqual(expected == hour ? 0 : 1, picks);
        });

        [TestMethod]
        [DataRow("", 45, DisplayName = "Cleared")]
        [DataRow("75", 45, DisplayName = "No minute")]
        [DataRow("7", 7)]
        public void MinuteTyped_IsReadAsAMinute_OrPutBack (string typed, int expected) => GtkTestThread.Run(() =>
        {
            TimeOfDayEditor editor = TimeOfDayEditor.New();
            int picks = 0;
            editor.TimePicked += (sender, e) => ++picks;
            editor.Show(new TimeSpan(8, 45, 0), usesTwelveHourClock: true);
            editor.Minute.TextField.SetText(typed);
            editor.TakeWhatIsTyped();
            Assert.AreEqual(new TimeSpan(8, expected, 0), editor.Time);
            Assert.AreEqual(expected.ToString("00"), editor.Minute.Text);
            Assert.AreEqual(expected == 45 ? 0 : 1, picks);
        });

        // Each keystroke on the way to an hour is an hour too, and counts for nothing until the whole of it is entered
        [TestMethod]
        public void HourTyped_IsTakenOnceItIsEntered ()
        {
            this.ShowWithTime();
            this.TypeOverHour("15");
            Assert.AreEqual(kStart.AddHours(-7), GtkTestThread.Run(() => m_control.EditDateTime));
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == kStart, "Return entered it, as 3 PM");
            Assert.AreEqual("3", GtkTestThread.Run(() => m_control.TimeEditor.Hour.Text));
        }

        [TestMethod]
        public void HourTyped_IsTakenAsThePickersClose ()
        {
            this.ShowWithTime();
            this.TypeOverHour("15");
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => m_edits.Count == 1, "closing completed the edit");
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_control.EditDateTime));
        }

        // A big step of the minute goes to the next quarter of the hour
        [TestMethod]
        [DataRow(true, "Up", 9, 9)]
        [DataRow(true, "ctrl+Up", 11, 9)]
        [DataRow(true, "shift+Down", 7, 9)]
        [DataRow(false, "Up", 8, 10)]
        [DataRow(false, "ctrl+Up", 8, 15)]
        [DataRow(false, "ctrl+Down", 8, 0)]
        public void ArrowKey_StepsByWhatItsModifierSays (bool isHour, string key, int expectedHour, int expectedMinute)
        {
            this.ShowWithTime();
            GtkTestThread.Run(() => (isHour ? m_control.TimeEditor.Hour : m_control.TimeEditor.Minute).TextField.GrabFocus());
            HiddenKeyboard.Tap(key);
            GtkTestThread.WaitUntil(() => m_control.EditDateTime == new DateTime(2026, 3, 14, expectedHour, expectedMinute, 0), $"{key} made it {expectedHour}:{expectedMinute}");
        }

        [TestMethod]
        [DataRow(59, true, 0)]
        [DataRow(0, false, 59)]
        public void MinuteStepped_GoesAroundInsideItsHour_AndKeepsTheSeconds (int minute, bool isUp, int expected) => GtkTestThread.Run(() =>
        {
            TimeOfDayEditor editor = TimeOfDayEditor.New();
            editor.Show(new TimeSpan(8, minute, 42), usesTwelveHourClock: true);
            PressStep(editor.Minute, isUp);
            Assert.AreEqual(new TimeSpan(8, expected, 42), editor.Time);
        });

        [TestMethod]
        public void SteppedOrMovedToTheOtherHalf_GoesOnFromWhatIsTyped () => GtkTestThread.Run(() =>
        {
            TimeOfDayEditor editor = TimeOfDayEditor.New();
            editor.Show(new TimeSpan(8, 5, 0), usesTwelveHourClock: true);
            editor.Hour.TextField.SetText("10");
            PressStep(editor.Hour, isUp: true);
            Assert.AreEqual(new TimeSpan(11, 5, 0), editor.Time);

            editor.Minute.TextField.SetText("30");
            editor.HalfOfDay.PerformClick();
            Assert.AreEqual(new TimeSpan(23, 30, 0), editor.Time);
        });

        // Holding a button goes on from what the last step came to
        [TestMethod]
        public void TwelveHourClock_SteppedAllTheWayAround_ShowsEachHourOnce () => GtkTestThread.Run(() =>
        {
            const int kHoursPerDay = 24;

            TimeOfDayEditor editor = TimeOfDayEditor.New();
            editor.Show(new TimeSpan(0, 30, 0), usesTwelveHourClock: true);
            for (int hour = 1; hour <= kHoursPerDay; ++hour)
            {
                PressStep(editor.Hour, isUp: true);
                Assert.AreEqual(new TimeSpan(hour % kHoursPerDay, 30, 0), editor.Time);
                Assert.AreEqual(((hour + 11) % 12 + 1).ToString(), editor.Hour.Text);
            }

            for (int hour = kHoursPerDay - 1; hour >= 0; --hour)
            {
                PressStep(editor.Hour, isUp: false);
                Assert.AreEqual(new TimeSpan(hour, 30, 0), editor.Time);
            }
        });

        // ===========[ Binding, and letting go ]===================================
        [TestMethod]
        public void BindEditDateTime_GoesBothWays_AndLetsGoOnDispose ()
        {
            var model = new DateSampleModel { Due = kStart };
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(control => bindings.BindEditDateTime(control, model, nameof(DateSampleModel.Due), () => model.Due, value => model.Due = value));
            this.TypeOver("2026-05-06");
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => model.Due == new DateTime(2026, 5, 6), "the typing reached the source");
            GtkTestThread.Run(() =>
            {
                model.Due = null;
                Assert.AreEqual(String.Empty, m_control.TextField.GetText());
                bindings.Dispose();
                m_control.EditDateTime = kStart;
                Assert.IsNull(model.Due, "Let go of");
            });
        }

        // The keyboard stays in the field as its window goes inactive, and the typed date waits there
        [TestMethod]
        [DataRow(false, DisplayName = "Bound to it")]
        [DataRow(true, DisplayName = "The source the items show through says so")]
        public void NextItemShownWithTheSameValue_IsNotGivenTheDateTypedForTheLast (bool isSourceShared)
        {
            var first = new DateSampleModel();
            var next = new DateSampleModel();
            DateSampleModel shown = first;
            var shared = new DateSampleModel();
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(control =>
            {
                control.EditDateTime = null;
                _Bind(control, isSourceShared ? shared : first);
            });
            this.TypeOver("2026-07-08");
            this.SwitchToSecondWindow();
            Assert.AreEqual("2026-07-08", this.ReadText());

            GtkTestThread.Run(() =>
            {
                shown = next;
                if (isSourceShared)
                {
                    shared.Due = kStart;
                }
                else
                {
                    bindings.Dispose();
                    bindings = new BindingSet();
                    _Bind(m_control, next);
                }

                Assert.AreEqual(String.Empty, m_control.TextField.GetText());
                m_other.GrabFocus();
                Assert.IsNull(next.Due);
                Assert.IsNull(first.Due);
                bindings.Dispose();
            });
            Assert.AreEqual(0, m_edits.Count);

            void _Bind (DateTimeEditIngressControl control, DateSampleModel source)
            {
                bindings.BindEditDateTime(control, source, nameof(DateSampleModel.Due), () => shown.Due, value => shown.Due = value);
            }
        }

        [TestMethod]
        [DataRow(false, DisplayName = "After a pick")]
        [DataRow(true, DisplayName = "With its pickers open")]
        public void Control_OutOfItsWindow_IsLetGo (bool isLeftOpen)
        {
            CollectionCheck.IsLetGo(
                () =>
                {
                    DateTimeEditIngressControl control = DateTimeEditIngressControl.New();
                    control.IncludeTime = true;
                    control.EditDateTime = kStart;
                    return control;
                },
                control =>
                {
                    HiddenPointer.Click(control.PickerButton);
                    GtkTestThread.WaitUntil(() => control.TimeEditor?.GetMapped() == true, "the pickers opened");
                    HiddenPointer.Click(control.TimeEditor.Minute.IncreaseButton);
                    GtkTestThread.WaitUntil(() => control.EditDateTime != kStart, "a minute was stepped");
                    if (!isLeftOpen)
                    {
                        HiddenKeyboard.Tap("Escape");
                        GtkTestThread.WaitUntil(() => !control.ShowEditDisplay, "the pickers closed");
                    }
                }
            );
        }

        // ===========[ Helper Methods ]===================================
        private void Show (Action<DateTimeEditIngressControl> style = null)
        {
            GtkTestThread.Run(() =>
            {
                m_control = DateTimeEditIngressControl.New();
                m_control.EditDateTime = kStart;
                m_control.UserEditComplete += (sender, e) => m_edits.Add(e);
                style?.Invoke(m_control);
                m_other = Gtk.Entry.New();
                m_window = new TestWindow(m_control, m_other);
            });
            GtkTestThread.WaitUntil(m_control.GetMapped, "the control is showing");
        }

        private void SwitchToSecondWindow ()
        {
            m_secondWindow = GtkTestThread.Run(() => new TestWindow(Gtk.Entry.New()));
            HiddenKeyboard.SwitchTo(m_secondWindow.Window);
            GtkTestThread.WaitUntil(() => !m_window.Window.GetIsActive(), "the control's window is no longer the active one");
        }

        private string ReadText () => GtkTestThread.Run(m_control.TextField.GetText);

        // Selects what is there and types a key at a time, as a person does
        private void TypeOver (string text)
        {
            HiddenKeyboard.Focus(m_control.TextField);
            HiddenKeyboard.Tap("ctrl+a");
            foreach (char character in text)
            {
                HiddenKeyboard.Tap(character == '-' ? "minus" : character.ToString());
            }
        }

        private void OpenPickers ()
        {
            HiddenPointer.Click(m_control.PickerButton);
            GtkTestThread.WaitUntil(() => m_control.ShowEditDisplay && (m_control.Calendar?.GetMapped() == true), "the pickers opened");
        }

        private static void PressStep (NumericEditor box, bool isUp) => (isUp ? box.IncreaseButton : box.DecreaseButton).PerformClick();

        // On a twelve hour clock, at 8:09 in the morning, with the pickers open
        private void ShowWithTime ()
        {
            this.Show(control =>
            {
                control.IncludeTime = true;
                control.TimeFormat = eTimeFormat.TwelveHour;
                control.EditDateTime = kStart.AddHours(-7);
            });
            this.OpenPickers();
            GtkTestThread.WaitUntil(() => m_control.TimeEditor.GetMapped(), "the time shows");
        }

        private void TypeOverHour (string hour)
        {
            GtkTestThread.Run(() => m_control.TimeEditor.Hour.TextField.GrabFocus());
            HiddenKeyboard.Tap("ctrl+a");
            foreach (char digit in hour)
            {
                HiddenKeyboard.Tap(digit.ToString());
            }

            GtkTestThread.WaitUntil(() => m_control.TimeEditor.Hour.Text == hour, "the hour was typed");
        }

        private Gtk.Widget FindDay (int day) => this.FindInCalendar(widget => (widget is Gtk.Label label) && label.HasCssClass("day-number") && !label.HasCssClass("other-month") && (label.GetText() == day.ToString()));

        // The calendar's buttons go back and on a month, then back and on a year
        private Gtk.Widget FindNextMonthButton () => this.FindInCalendar(widget => widget is Gtk.Button, 1);

        private Gtk.Widget FindInCalendar (Predicate<Gtk.Widget> isMatch, int index = 0)
        {
            return GtkTestThread.Run(() =>
            {
                var found = new List<Gtk.Widget>();
                _Search(m_control.Calendar);
                return found[index];

                void _Search (Gtk.Widget widget)
                {
                    if (isMatch(widget))
                    {
                        found.Add(widget);
                    }

                    for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
                    {
                        _Search(child);
                    }
                }
            });
        }
    }
}
