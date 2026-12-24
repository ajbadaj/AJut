namespace AJut.UX.Tests
{
    using System;
    using System.Threading.Tasks;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Android.OS;
    using Android.Views;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What the AJut buttons do on Android: the toggle's text, the repeat button's keys, and where a custom shape takes touches</summary>
    [TestClass]
    public class AJutButtonTests
    {
        // A side long enough that a 48 x 48 dp square fits well inside a diamond filling it, at any density a test device has
        private const int kTouchSide = 600;

        private const int kButtonHeightDp = 48;

        // A diamond touching the middle of each side: its corners of the box are outside it, its middle is deep inside
        private const string kDiamond = "M 50,0 L 100,50 50,100 0,50 Z";

        // A thin band from the top left corner to the bottom right one, far narrower than a finger
        private const string kThinDiagonal = "M 0,0 L 4,0 100,96 100,100 96,100 0,4 Z";

        [TestMethod]
        public void ToggleButton_Checked_KeepsItsOwnText ()
        {
            var toggle = new AJutToggleButton(TestHost.RequiredContext) { Text = "Bold" };
            toggle.Checked = true;
            Assert.AreEqual("Bold", toggle.Text, "A stock ToggleButton would show its textOn here");

            toggle.Checked = false;
            Assert.AreEqual("Bold", toggle.Text, "and its textOff here");
        }

        [TestMethod]
        public void ToggleButton_FromLayout_KeepsTheLayoutsTextAndCheckedSlots ()
        {
            View root = LayoutInflater.From(TestHost.RequiredContext)!.Inflate(Resource.Layout.ajut_buttons_test, null)!;
            var toggle = root.FindViewById<AJutToggleButton>(Resource.Id.ajut_toggle_button)!;
            Assert.IsTrue(toggle.Checked);
            Assert.AreEqual("Bold", toggle.Text, "ToggleButton's own constructor writes its textOff over android:text; the toggle takes it back");
            Assert.AreEqual(unchecked((int)0xFF123456), toggle.CheckedBackground!.Value.ToArgb());
            Assert.IsNull(toggle.NormalBackground, "A slot the layout leaves out stays unset");
        }

        [TestMethod]
        public void RepeatButton_HeldSpace_ClicksOnThePressAndNotAgainOnTheRelease ()
        {
            int clicks = 0;
            var button = new AJutRepeatButton(TestHost.RequiredContext);
            button.Click += _OnClick;
            try
            {
                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Space, 0));
                Assert.AreEqual(1, clicks, "The press clicks at once");
                Assert.IsTrue(button.Pressed, "Space holds the button down");

                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Space, 1));
                Assert.AreEqual(1, clicks, "A held key's own auto repeat is not a new press; the schedule times the repeats");

                button.DispatchKeyEvent(_Key(KeyEventActions.Up, Keycode.Space, 0));
                Assert.AreEqual(1, clicks, "Letting go ends the press without clicking again");
            }
            finally
            {
                button.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void RepeatButton_HeldEnter_ClicksOnceAndNeverRepeats ()
        {
            int clicks = 0;
            var button = new AJutRepeatButton(TestHost.RequiredContext);
            button.Click += _OnClick;
            try
            {
                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Enter, 0));
                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Enter, 1));
                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Enter, 2));
                Assert.AreEqual(0, clicks, "Enter clicks on its release");
                Assert.IsFalse(button.Pressed, "and never holds the button down, so nothing starts repeating");

                button.DispatchKeyEvent(_Key(KeyEventActions.Up, Keycode.Enter, 0));
                Assert.AreEqual(1, clicks);
            }
            finally
            {
                button.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void RepeatButton_DisabledAndEnabledByItsOwnClick_ClicksOnceForThePress ()
        {
            // A handler that runs again for its own press would never return, so past this many it leaves the button alone
            const int kMostClicks = 5;

            int clicks = 0;
            var button = new AJutRepeatButton(TestHost.RequiredContext);
            button.Click += _OnClick;
            try
            {
                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Space, 0));
                Assert.AreEqual(1, clicks, "Enabled again while still held is the same press");

                button.DispatchKeyEvent(_Key(KeyEventActions.Up, Keycode.Space, 0));
                Assert.AreEqual(1, clicks, "and letting go is the end of it");

                button.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Space, 0));
                Assert.AreEqual(2, clicks, "The next press clicks again");
            }
            finally
            {
                button.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e)
            {
                if (++clicks < kMostClicks)
                {
                    button.Enabled = false;
                    button.Enabled = true;
                }
            }
        }

        [TestMethod]
        public async Task RepeatButton_EnabledAgainBeforeTheFingerLifts_ClicksOnceForTheTap ()
        {
            int clicks = 0;
            var button = new AJutRepeatButton(TestHost.RequiredContext);
            button.Click += _OnClick;
            using IDisposable attached = TestViews.AttachSized(button, kButtonHeightDp);
            await TestViews.LayOutAsync(button);
            try
            {
                for (int tap = 1; tap <= 2; ++tap)
                {
                    // The command behind the button finishes while the finger is still down, as a short one does within a tap
                    _Touch(button, MotionEventActions.Down);
                    button.Enabled = true;
                    Assert.AreEqual(tap, clicks, "Enabled again while still held is the same press");

                    _Touch(button, MotionEventActions.Up);
                    await _LetPostedWorkRun(button);
                    Assert.AreEqual(tap, clicks, "The click Android sends for the lift is the end of the press, not another click");
                }
            }
            finally
            {
                button.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e)
            {
                ++clicks;
                button.Enabled = false;
            }
        }

        [TestMethod]
        public async Task RepeatButton_TouchCanceledWhileDisabled_IsNotStillHeldOnceEnabled ()
        {
            int clicks = 0;
            var button = new AJutRepeatButton(TestHost.RequiredContext);
            button.Click += _OnClick;
            using IDisposable attached = TestViews.AttachSized(button, kButtonHeightDp);
            await TestViews.LayOutAsync(button);
            try
            {
                _Touch(button, MotionEventActions.Down);
                _Touch(button, MotionEventActions.Cancel);
                button.Enabled = true;
                Assert.AreEqual(1, clicks, "Nothing is held, so enabling it clicks nothing");
                Assert.IsFalse(button.Pressed);

                _Touch(button, MotionEventActions.Down);
                Assert.AreEqual(2, clicks, "The next press clicks again");
                _Touch(button, MotionEventActions.Cancel);
            }
            finally
            {
                button.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e)
            {
                ++clicks;
                button.Enabled = false;
            }
        }

        [TestMethod]
        public async Task RepeatButton_DisabledWhileTheFingerIsOffIt_IsNoLongerHeldWhenTheFingerComesBack ()
        {
            var button = new AJutRepeatButton(TestHost.RequiredContext);
            using IDisposable attached = TestViews.AttachSized(button, kButtonHeightDp);
            await TestViews.LayOutAsync(button);

            _Touch(button, MotionEventActions.Down);
            Assert.IsTrue(button.Pressed);
            _Touch(button, MotionEventActions.Move, y: button.Height * 10f);
            Assert.IsFalse(button.Pressed, "Off the button, the hold is paused");
            button.Enabled = false;
            button.Enabled = true;
            _Touch(button, MotionEventActions.Move);

            Assert.IsFalse(button.Pressed, "The hold ended when the button was disabled, so coming back resumes nothing");
            _Touch(button, MotionEventActions.Up);
        }

        [TestMethod]
        public void CustomShape_BigEnoughForAFinger_TakesTouchesOnlyInsideItself ()
        {
            AJutButton button = _LaidOut(kDiamond);
            Assert.IsTrue(_Touches(button, kTouchSide / 2, kTouchSide / 2), "The middle of the diamond takes the touch");
            Assert.IsFalse(_Touches(button, 10, 10), "A box corner the diamond leaves empty lets it fall through");
        }

        [TestMethod]
        public void CustomShape_TooThinForAFinger_TakesTouchesAnywhereInTheBox ()
        {
            AJutButton button = _LaidOut(kThinDiagonal);
            Assert.IsTrue(_Touches(button, kTouchSide - 20, 20), "Off the band, but the band is too thin for a finger to find, so the box takes it");
        }

        [TestMethod]
        public void NoCustomShape_TakesTouchesAnywhereInTheBox ()
        {
            var button = new AJutButton(TestHost.RequiredContext);
            _Lay(button);
            Assert.IsTrue(_Touches(button, 10, 10));
        }

        // ===========[ Helper Methods ]===================================
        private static AJutButton _LaidOut (string shape)
        {
            var button = new AJutButton(TestHost.RequiredContext)
            {
                CustomShape = PathMarkup.Parse(shape),
                CustomShapeStretch = ePathStretch.Fill,
            };

            _Lay(button);
            return button;
        }

        private static void _Lay (View view)
        {
            view.Measure(
                View.MeasureSpec.MakeMeasureSpec(kTouchSide, MeasureSpecMode.Exactly),
                View.MeasureSpec.MakeMeasureSpec(kTouchSide, MeasureSpecMode.Exactly)
            );
            view.Layout(0, 0, kTouchSide, kTouchSide);
        }

        // Whether the button takes a finger coming down at this point; the touch is cancelled after, so nothing clicks
        private static bool _Touches (View view, float x, float y)
        {
            long now = SystemClock.UptimeMillis();
            using MotionEvent down = MotionEvent.Obtain(now, now, MotionEventActions.Down, x, y, 0)!;
            bool isTaken = view.DispatchTouchEvent(down);
            using MotionEvent cancel = MotionEvent.Obtain(now, now, MotionEventActions.Cancel, x, y, 0)!;
            view.DispatchTouchEvent(cancel);
            return isTaken;
        }

        // One event of a finger in the middle of the view, or at a height of its own
        private static void _Touch (View view, MotionEventActions action, float? y = null)
        {
            long now = SystemClock.UptimeMillis();
            using MotionEvent motion = MotionEvent.Obtain(now, now, action, view.Width / 2f, y ?? (view.Height / 2f), 0)!;
            view.DispatchTouchEvent(motion);
        }

        // Android posts the click for a lifted finger, and the end of the press after it. This runs once both have.
        private static Task _LetPostedWorkRun (View view)
        {
            // Android keeps a press it had to hurry on screen this long before it lets go of it
            var done = new TaskCompletionSource();
            view.PostDelayed(() => done.SetResult(), 2 * ViewConfiguration.PressedStateDuration);
            return done.Task;
        }

        private static KeyEvent _Key (KeyEventActions action, Keycode key, int repeatCount)
        {
            long now = SystemClock.UptimeMillis();
            return new KeyEvent(now, now, action, key, repeatCount);
        }
    }
}
