namespace AJut.UX.Controls
{
    using System;
    using Android.Content;
    using Android.Content.Res;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;

    /// <summary>
    /// An <see cref="AJutButton"/> that clicks as soon as it is pressed, again once <see cref="Delay"/> has passed, then
    /// every <see cref="Interval"/> until it is let go, on AJut.UX's <see cref="RepeatClickSchedule"/>, the timing every
    /// AJut stack's repeat button shares. A held hardware keyboard Space repeats the same way; Enter clicks once. A finger
    /// that slides off pauses the repeats, and coming back on goes on at the interval with no new delay; letting go off the
    /// button clicks nothing. Disabling the button ends the hold for good: enabled again with the finger or key still down,
    /// it clicks nothing until it is let go and pressed again.
    /// </summary>
    /// <remarks>
    /// The timing is the button's own Delay and Interval, or, left null, the shared defaults, which
    /// ApplicationUtilities.RunOnetimeSetup sets from Android's own key repeat timing (ViewConfiguration's key repeat
    /// timeout and delay, 400 ms and 50 ms by default). The layout attributes ajutRepeatDelay and ajutRepeatInterval take
    /// milliseconds.
    /// </remarks>
    [Register("ajut.ux.controls.AJutRepeatButton")]
    public class AJutRepeatButton : AJutButton
    {
        private readonly RepeatClickSchedule m_schedule = new RepeatClickSchedule();
        private Java.Lang.Runnable? m_repeatTick;
        private Java.Lang.Runnable? m_clearPressClick;
        private int m_touchSlop;
        private bool m_wasPressed;
        private bool m_isPressSpent;
        private bool m_isFingerDown;
        private bool m_isEnterDown;
        private bool m_isPressClickPending;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutRepeatButton (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AJutRepeatButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AJutRepeatButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        protected AJutRepeatButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        // ===========[ Properties ]===================================
        /// <summary>How long a held button waits after its first click before it repeats. Null, the default, follows the shared default.</summary>
        public TimeSpan? Delay
        {
            get => m_schedule.Delay;
            set => m_schedule.Delay = value;
        }

        /// <summary>How often a held button clicks once it is repeating. Null, the default, follows the shared default.</summary>
        public TimeSpan? Interval
        {
            get => m_schedule.Interval;
            set => m_schedule.Interval = value;
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// The button already clicked on the press, and keeps clicking while held, so the click Android sends when the press
        /// ends is the end of that press, not another click. Any other click (TalkBack's, or from code) clicks as usual.
        /// </summary>
        public override bool PerformClick ()
        {
            if (m_isPressClickPending)
            {
                m_isPressClickPending = false;
                return true;
            }

            return base.PerformClick();
        }

        // Android takes the press away when a finger slides past the touch slop, and does not give it back when the finger
        // returns. Here the finger still down is the hold: off the button the repeats pause, and back within the slop the
        // press is given back, which resumes them. Letting go after sliding off clicks nothing, since there is no press
        // left for Android to click with.
        public override bool OnTouchEvent (MotionEvent? e)
        {
            if (e == null)
            {
                return base.OnTouchEvent(e);
            }

            MotionEventActions action = e.ActionMasked;
            if (action == MotionEventActions.Down)
            {
                m_isFingerDown = true;
            }

            bool handled = base.OnTouchEvent(e);
            switch (action)
            {
                case MotionEventActions.Down:
                    m_isFingerDown = handled && this.Enabled;
                    break;

                case MotionEventActions.Move:
                    if (m_isFingerDown && m_schedule.IsPaused && this.IsWithinSlop(e.GetX(), e.GetY()))
                    {
                        this.Pressed = true;
                    }
                    break;

                case MotionEventActions.Up:
                case MotionEventActions.Cancel:
                    m_isFingerDown = false;
                    if (!this.Enabled && this.Pressed)
                    {
                        // Android lets go of a disabled button for a lifted finger but not for a canceled touch, which would
                        //  leave it pressed once it is enabled, with nothing touching it
                        this.Pressed = false;
                    }

                    if (m_schedule.IsPaused)
                    {
                        // The press already went when the finger slid off, so nothing else will end this hold
                        this.EndHold();
                    }
                    break;
            }

            return handled;
        }

        // Space is a held press (Android presses the view on Space, as on Enter), so it repeats. Enter, and a d-pad's
        // center, click once on their release and never start a hold.
        public override bool OnKeyDown (Keycode keyCode, KeyEvent? e)
        {
            if (IsClickOnceKey(keyCode) && this.Enabled)
            {
                if ((e?.RepeatCount ?? 0) == 0)
                {
                    m_isEnterDown = true;
                }

                return true;
            }

            return base.OnKeyDown(keyCode, e);
        }

        public override bool OnKeyUp (Keycode keyCode, KeyEvent? e)
        {
            if (IsClickOnceKey(keyCode) && m_isEnterDown)
            {
                m_isEnterDown = false;
                if (this.Enabled && !(e?.IsCanceled ?? false))
                {
                    base.PerformClick();
                }

                return true;
            }

            return base.OnKeyUp(keyCode, e);
        }

        protected override void DrawableStateChanged ()
        {
            base.DrawableStateChanged();
            this.TrackPress();
        }

        protected override void OnDetachedFromWindow ()
        {
            this.StopRepeating();
            base.OnDetachedFromWindow();
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            m_touchSlop = ViewConfiguration.Get(context)?.ScaledTouchSlop ?? 0;
            m_repeatTick = new Java.Lang.Runnable(this.OnRepeatTick);
            m_clearPressClick = new Java.Lang.Runnable(this.OnClearPressClick);
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutRepeatButton);
                if (values.HasValue(Resource.Styleable.AJutRepeatButton_ajutRepeatDelay))
                {
                    m_schedule.Delay = TimeSpan.FromMilliseconds(values.GetInt(Resource.Styleable.AJutRepeatButton_ajutRepeatDelay, 0));
                }

                if (values.HasValue(Resource.Styleable.AJutRepeatButton_ajutRepeatInterval))
                {
                    m_schedule.Interval = TimeSpan.FromMilliseconds(values.GetInt(Resource.Styleable.AJutRepeatButton_ajutRepeatInterval, 0));
                }

                values.Recycle();
            }
        }

        // The press is the view's pressed state, which a finger, a mouse, a stylus and a held Space all set. Its first
        //  press clicks (the schedule says whether it is new), losing it with the finger still down pauses, getting it back
        //  resumes, and losing it otherwise ends the hold. Letting go clears the skipped release click only once the queue
        //  has run, since a key's release drops the press before it sends its click, where a touch's release sends its
        //  click first.
        //
        // Android keeps the view pressed while it is disabled, for as long as the finger or key is down. That press is
        //  spent: enabling the button again would otherwise look like a new press, and click once for every time a handler
        //  or a command turned the button off and on, or without end when it does both before it returns.
        private void TrackPress ()
        {
            // Android calls this from inside the Button constructor, before the runnables exist
            if (m_repeatTick == null)
            {
                return;
            }

            if (!this.Enabled && m_schedule.IsPaused)
            {
                // The finger is off the button, so there is no press to lose, and coming back would resume the hold
                this.EndHold();
            }

            if (!this.Pressed)
            {
                if (m_isPressSpent)
                {
                    m_isPressSpent = false;
                    this.PostClearPressClick();
                }
            }
            else if (!this.Enabled)
            {
                m_isPressSpent = true;
            }

            bool isPressed = this.Pressed && !m_isPressSpent;
            if (isPressed == m_wasPressed)
            {
                return;
            }

            m_wasPressed = isPressed;
            if (isPressed)
            {
                if (m_schedule.IsPaused)
                {
                    m_schedule.Resume();
                }
                else if (m_schedule.Press())
                {
                    m_isPressClickPending = true;
                    base.PerformClick();
                }
            }
            else if (m_isFingerDown && this.Enabled)
            {
                m_schedule.Pause();
            }
            else
            {
                this.EndHold();
                return;
            }

            this.ScheduleRepeatTick();
        }

        private void EndHold ()
        {
            m_schedule.Release();

            // A spent press has not been let go of yet, and Android still sends its click when it is
            if (!m_isPressSpent)
            {
                this.PostClearPressClick();
            }

            this.ScheduleRepeatTick();
        }

        private void PostClearPressClick ()
        {
            if (m_clearPressClick != null)
            {
                this.Post(m_clearPressClick);
            }
        }

        private void ScheduleRepeatTick ()
        {
            if (m_repeatTick == null)
            {
                return;
            }

            this.RemoveCallbacks(m_repeatTick);
            TimeSpan? wait = m_schedule.TimeUntilNextClick;
            if (wait != null)
            {
                this.PostDelayed(m_repeatTick, (long)wait.Value.TotalMilliseconds);
            }
        }

        private void StopRepeating ()
        {
            m_schedule.Release();
            m_wasPressed = false;
            m_isFingerDown = false;
            m_isEnterDown = false;
            m_isPressClickPending = false;
            if (m_repeatTick != null)
            {
                this.RemoveCallbacks(m_repeatTick);
            }

            if (m_clearPressClick != null)
            {
                this.RemoveCallbacks(m_clearPressClick);
            }
        }

        private bool IsWithinSlop (float x, float y)
        {
            return (x >= -m_touchSlop) && (y >= -m_touchSlop) && (x < (this.Width + m_touchSlop)) && (y < (this.Height + m_touchSlop));
        }

        private static bool IsClickOnceKey (Keycode keyCode)
        {
            return (keyCode == Keycode.Enter) || (keyCode == Keycode.NumpadEnter) || (keyCode == Keycode.DpadCenter);
        }

        private void OnRepeatTick ()
        {
            if (m_schedule.OnTimerElapsed())
            {
                base.PerformClick();
            }

            this.ScheduleRepeatTick();
        }

        private void OnClearPressClick ()
        {
            m_isPressClickPending = false;
        }
    }
}
