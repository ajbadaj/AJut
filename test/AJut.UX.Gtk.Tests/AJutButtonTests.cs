namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The AJut button family under a real mouse and keyboard: what each one does when it is pressed, in every look</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AJutButtonTests
    {
        private const string kTriangle = "M 0,0 L 100,0 L 0,100 Z";

        private readonly List<string> m_clicks = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private AJutButton m_after;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ApplyLook(isThemed: false, isDark: false, isTouch: false);
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, false, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, false, DisplayName = "Themed, light")]
        [DataRow(true, true, false, DisplayName = "Themed, dark")]
        [DataRow(true, true, true, DisplayName = "Themed, dark touch")]
        public void AJutButtonFamily_EachPressedInEveryLook_GoesThroughItsStatesAndClicks (bool isThemed, bool isDark, bool isTouch)
        {
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark, isTouch));
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            AJutToggleButton toggle = GtkTestThread.Run(AJutToggleButton.New);
            AJutRepeatButton repeat = GtkTestThread.Run(AJutRepeatButton.New);
            this.Show(button, toggle, repeat);

            foreach (AJutButton each in new[] { button, toggle, repeat })
            {
                HiddenPointer.MoveTo(each);
                WaitForState(each, eManagedButtonState.PointerOver);
                HiddenPointer.Press();
                WaitForState(each, eManagedButtonState.Pressed);
                HiddenPointer.Release();
                WaitForState(each, eManagedButtonState.PointerOver);
                GtkTestThread.WaitUntil(() => m_clicks.Contains(each.Title), $"{each.Title} clicked");
            }

            Assert.IsTrue(GtkTestThread.Run(() => toggle.IsChecked), "The press checked the toggle");
            HiddenPointer.MoveTo(m_after);
            WaitForState(repeat, eManagedButtonState.Normal);
        }

        [TestMethod]
        public void AJutButton_PressedThenSlidOffAndLetGo_DoesNotClick ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            this.Show(button);

            HiddenPointer.MoveTo(button);
            HiddenPointer.Press();
            WaitForState(button, eManagedButtonState.Pressed);
            HiddenPointer.MoveTo(button, 0.5, -0.5);
            WaitForState(button, eManagedButtonState.Normal);
            HiddenPointer.Release();

            this.ClickAfter();
            CollectionAssert.AreEqual(new[] { m_after.Title }, m_clicks);
        }

        [TestMethod]
        public void AJutButton_PressedSlidOffAndBack_Clicks ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            this.Show(button);

            HiddenPointer.MoveTo(button);
            HiddenPointer.Press();
            HiddenPointer.MoveTo(button, 0.5, -0.5);
            WaitForState(button, eManagedButtonState.Normal);
            HiddenPointer.MoveTo(button);
            WaitForState(button, eManagedButtonState.Pressed);
            HiddenPointer.Release();

            GtkTestThread.WaitUntil(() => m_clicks.Count == 1, "the button clicked once");
        }

        [TestMethod]
        public void AJutButton_Disabled_TakesNoClicksUntilEnabled ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            this.Show(button);
            GtkTestThread.Run(() => button.Sensitive = false);
            WaitForState(button, eManagedButtonState.Disabled);

            HiddenPointer.Click(button);
            GtkTestThread.Run(button.PerformClick);
            this.ClickAfter();
            CollectionAssert.AreEqual(new[] { m_after.Title }, m_clicks, "Clicks while disabled");

            GtkTestThread.Run(() => button.Sensitive = true);
            HiddenPointer.Click(button);
            GtkTestThread.WaitUntil(() => m_clicks.Contains(button.Title), "the click after enabling");
        }

        [TestMethod]
        public void AJutButton_WhoseParentIsDisabled_IsDisabledToo ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            this.Show(button);

            GtkTestThread.Run(() => button.GetParent().SetSensitive(false));

            WaitForState(button, eManagedButtonState.Disabled);
        }

        [TestMethod]
        [DataRow("space")]
        [DataRow("Return")]
        [DataRow("KP_Enter")]
        public void AJutToggleButton_KeyHeldDown_ClicksOnceHoweverLongItIsHeld (string key)
        {
            AJutToggleButton toggle = GtkTestThread.Run(AJutToggleButton.New);
            this.Show(toggle);
            int repeatsSeen = 0;
            GtkTestThread.Run(() => WatchKeyRepeats(toggle, () => ++repeatsSeen));

            HiddenKeyboard.Focus(toggle);
            HiddenKeyboard.Press(key);
            GtkTestThread.WaitUntil(() => repeatsSeen > 2, "the display repeated the held key");
            HiddenKeyboard.Release(key);
            HiddenKeyboard.Tap(key);

            GtkTestThread.WaitUntil(() => m_clicks.Count == 2, "one click for the hold and one for the tap");
            Assert.IsFalse(GtkTestThread.Run(() => toggle.IsChecked), "Checked by the first and unchecked by the second");
        }

        [TestMethod]
        public void AJutToggleButton_Clicked_IsCheckedBeforeItsHandlersRun ()
        {
            AJutToggleButton toggle = GtkTestThread.Run(AJutToggleButton.New);
            this.Show(toggle);
            var heard = new List<string>();
            GtkTestThread.Run(() =>
            {
                toggle.IsCheckedChanged += _OnChanged;
                toggle.Clicked += _OnClicked;
            });

            HiddenPointer.Click(toggle);

            GtkTestThread.WaitUntil(() => heard.Count == 2, "the toggle raised both events");
            CollectionAssert.AreEqual(new[] { "changed True", "clicked True" }, heard);

            void _OnChanged (object sender, EventArgs e) => heard.Add($"changed {toggle.IsChecked}");
            void _OnClicked (object sender, EventArgs e) => heard.Add($"clicked {toggle.IsChecked}");
        }

        [TestMethod]
        public void AJutRepeatButton_Held_ClicksOnUntilThePointerSlidesOffAndAgainWhenItIsBack ()
        {
            AJutRepeatButton repeat = this.ShowFastRepeatButton();

            HiddenPointer.MoveTo(repeat);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => m_clicks.Count > 3, "the held button kept clicking");

            // Off it: whatever it had when it stopped showing as pressed is all it gets, though its interval is a millisecond
            HiddenPointer.MoveTo(repeat, 0.5, -0.5);
            int whenOff = 0;
            GtkTestThread.WaitUntil(() => { whenOff = m_clicks.Count; return repeat.CurrentState != eManagedButtonState.Pressed; }, "the button noticed the pointer leave");
            HiddenPointer.MoveTo(repeat, 0.5, -0.6);
            Assert.AreEqual(whenOff, GtkTestThread.Run(() => m_clicks.Count), "It clicked with the pointer off it");

            HiddenPointer.MoveTo(repeat);
            GtkTestThread.WaitUntil(() => m_clicks.Count > whenOff + 3, "it went on clicking once the pointer was back");
            HiddenPointer.Release();
            int whenReleased = 0;
            GtkTestThread.WaitUntil(() => { whenReleased = m_clicks.Count; return repeat.CurrentState != eManagedButtonState.Pressed; }, "the button noticed the release");
            this.ClickAfter();
            Assert.AreEqual(whenReleased + 1, m_clicks.Count, "It clicked after it was let go");
        }

        [TestMethod]
        public void AJutRepeatButton_SpaceHeld_ClicksOnUntilTheKeyIsLetGo ()
        {
            AJutRepeatButton repeat = this.ShowFastRepeatButton();

            HiddenKeyboard.Focus(repeat);
            HiddenKeyboard.Press("space");
            GtkTestThread.WaitUntil(() => m_clicks.Count > 3, "the held key kept clicking");
            Assert.AreEqual(eManagedButtonState.Pressed, GtkTestThread.Run(() => repeat.CurrentState));
            HiddenKeyboard.Release("space");

            int whenReleased = 0;
            GtkTestThread.WaitUntil(() => { whenReleased = m_clicks.Count; return repeat.CurrentState != eManagedButtonState.Pressed; }, "the button noticed the key let go");
            this.ClickAfter();
            Assert.AreEqual(whenReleased + 1, m_clicks.Count, "It clicked after the key was let go");
        }

        [TestMethod]
        public void AJutRepeatButton_WhoseRepeatThrows_IsLogged_AndStopsRepeating ()
        {
            const string kFailure = "The app could not take the repeat";
            int clicks = 0;
            AJutRepeatButton repeat = this.ShowFastRepeatButton();
            GtkTestThread.Run(() => repeat.Clicked += (sender, e) =>
            {
                if (++clicks == 3)
                {
                    throw new InvalidOperationException(kFailure);
                }
            });
            HiddenPointer.MoveTo(repeat);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => m_errors.Read().Contains(kFailure), "it is in the log");
            HiddenPointer.Release();
            HiddenPointer.Click(repeat);
            GtkTestThread.WaitUntil(() => clicks == 4, "the button still works, and it had stopped");
        }

        [TestMethod]
        public void AJutRepeatButton_DisabledWhileHeld_Stops ()
        {
            AJutRepeatButton repeat = this.ShowFastRepeatButton();

            HiddenPointer.MoveTo(repeat);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => m_clicks.Count > 3, "the held button kept clicking");
            int whenDisabled = GtkTestThread.Run(() =>
            {
                repeat.Sensitive = false;
                return m_clicks.Count;
            });
            HiddenPointer.Release();

            this.ClickAfter();
            Assert.AreEqual(whenDisabled + 1, m_clicks.Count, "It clicked while disabled");
        }

        [TestMethod]
        public void AJutButton_WithACustomShape_TakesClicksInsideTheShapeOnly ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            GtkTestThread.Run(() => button.CustomShape = PathMarkup.Parse(kTriangle));
            this.Show(button);

            // The triangle is the top left half of the button
            HiddenPointer.MoveTo(button, 0.9, 0.9);
            HiddenPointer.Press();
            HiddenPointer.Release();
            this.ClickAfter();
            CollectionAssert.AreEqual(new[] { m_after.Title }, m_clicks, "A click in the empty corner");

            HiddenPointer.MoveTo(button, 0.2, 0.2);
            WaitForState(button, eManagedButtonState.PointerOver);
            HiddenPointer.Press();
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => m_clicks.Contains(button.Title), "the click inside the shape");
        }

        [TestMethod]
        public void AJutButton_WithACustomShapeAndNothingSizingIt_IsTheShapesOwnSize ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            GtkTestThread.Run(() => button.CustomShape = PathMarkup.Parse(kTriangle));
            this.Show(button);

            GtkTestThread.WaitUntil(() => button.GetWidth() > 0, "the button is laid out");
            Assert.AreEqual(101, GtkTestThread.Run(button.GetWidth), "The shape and its outline");
            Assert.AreEqual(101, GtkTestThread.Run(button.GetHeight), "The shape and its outline");
        }

        [TestMethod]
        public void AJutButtonFamily_UsedThenTakenOutOfTheWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(() => _Styled(AJutButton.New()), HiddenPointer.Click);
            CollectionCheck.IsLetGo(() => _Styled(AJutToggleButton.New()), HiddenPointer.Click);
            CollectionCheck.IsLetGo(() => _Styled(AJutRepeatButton.New()), HiddenPointer.Click);

            T _Styled<T> (T button) where T : AJutButton
            {
                button.Title = "Styled";
                button.CustomShape = PathMarkup.Parse(kTriangle);
                button.PropagatedAccentColor = new ColorArgb(0xFF, 0x18, 0x6E, 0x11);
                return button;
            }
        }

        // ===========[ Events ]===================================
        private void OnClicked (object sender, EventArgs e) => m_clicks.Add(((AJutButton)sender).Title);

        // ===========[ Helper Methods ]===================================
        private static void ApplyLook (bool isThemed, bool isDark, bool isTouch)
        {
            if (isThemed)
            {
                ThemedColors.LoadTheme();
            }
            else
            {
                ThemedColors.UnloadTheme();
            }

            ThemedColors.ChosenIsDark = isDark;
            ThemedColors.UsesTouchVariant = isTouch;
        }

        private static void WaitForState (AJutButton button, eManagedButtonState state)
        {
            GtkTestThread.WaitUntil(() => button.CurrentState == state, $"{button.Title} is {state}");
        }

        // Hears every key press on its way to the button, repeats included, and leaves them all alone
        private static void WatchKeyRepeats (Gtk.Widget widget, Action onPress)
        {
            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            keys.OnKeyPressed += _OnKeyPressed;
            widget.AddController(keys);

            bool _OnKeyPressed (Gtk.EventControllerKey sender, Gtk.EventControllerKey.KeyPressedSignalArgs e)
            {
                onPress();
                return false;
            }
        }

        // Every test gets one more button under its own: a click on it lands after all the input before it has been dealt with
        private void Show (params AJutButton[] buttons)
        {
            GtkTestThread.Run(() =>
            {
                m_after = AJutButton.New();
                var all = new List<AJutButton>(buttons) { m_after };
                foreach (AJutButton button in all)
                {
                    button.Title = $"{button.GetType().Name} {all.IndexOf(button)}";
                    button.Clicked += this.OnClicked;
                }

                m_window = new TestWindow(all.ToArray());
            });
        }

        private AJutRepeatButton ShowFastRepeatButton ()
        {
            AJutRepeatButton repeat = GtkTestThread.Run(AJutRepeatButton.New);
            GtkTestThread.Run(() =>
            {
                repeat.Delay = TimeSpan.FromMilliseconds(1);
                repeat.Interval = TimeSpan.FromMilliseconds(1);
            });
            this.Show(repeat);
            return repeat;
        }

        private void ClickAfter ()
        {
            HiddenPointer.Click(m_after);
            GtkTestThread.WaitUntil(() => m_clicks.Contains(m_after.Title), "the click after the others landed");
        }
    }
}
