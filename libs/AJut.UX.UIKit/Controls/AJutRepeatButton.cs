namespace AJut.UX.Controls
{
    using System;
    using Foundation;
    using ObjCRuntime;
    using UIKit;

    /// <summary>
    /// An AJutButton that clicks as soon as it is pressed, again after a delay, then steadily at an interval until it is let
    /// go. Sliding the finger off it while held pauses the repeats, coming back resumes them at the interval, and lifting
    /// off it clicks nothing. Holding Space on a hardware keyboard repeats the same way. The timing is AJut.UX's
    /// <see cref="RepeatClickSchedule"/>, the one every stack's AJutRepeatButton keeps.
    /// </summary>
    /// <remarks>
    /// Each click is the button's primary action and TouchUpInside, sent on the press and on every repeat, so a handler
    /// added either way hears every one. When the finger lifts on the button, UIKit sends both of those again, which would be
    /// one click more, so those release actions alone are swallowed: the repeats were the clicks. Every other control event
    /// (TouchDown, the drags, TouchUpOutside, TouchCancel) reaches its handlers as usual.
    /// </remarks>
    public class AJutRepeatButton : AJutButton
    {
        private readonly RepeatClickSchedule m_repeatSchedule = new RepeatClickSchedule();
        private NSTimer m_repeatTimer;
        private bool m_isSwallowingRelease;
        private bool m_isSendingRepeatClick;
        private bool m_isSpaceHeld;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutRepeatButton ()
        {
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected AJutRepeatButton (NativeHandle handle) : base(handle)
        {
        }

        protected override void Dispose (bool disposing)
        {
            if (disposing)
            {
                this.StopRepeating();
            }

            base.Dispose(disposing);
        }

        // ===========[ Events ]===================================
        private void OnRepeatTimerFired (NSTimer timer)
        {
            m_repeatTimer = null;
            if (!this.Enabled)
            {
                m_repeatSchedule.Release();
            }

            if (m_repeatSchedule.OnTimerElapsed())
            {
                this.SendRepeatClick();
            }

            this.ScheduleRepeatTimer();
        }

        private void OnReleaseSwallowed ()
        {
            m_isSwallowingRelease = false;
        }

        /// <summary>A window that stops being key, or an app going inactive, gets no key up, so a held Space lets go here</summary>
        internal override void OnLostFocus ()
        {
            if (m_isSpaceHeld)
            {
                this.EndSpaceHold();
            }

            base.OnLostFocus();
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// How long a held button waits after its first click before it repeats. Null, the default, follows
        /// <see cref="RepeatClickSchedule.DefaultDelay"/>, looked up on each press: UIKit's timing once RunOnetimeSetup has
        /// run, or whatever the app set with <see cref="RepeatClickSchedule.SetDefaults"/>.
        /// </summary>
        public TimeSpan? Delay
        {
            get => m_repeatSchedule.Delay;
            set => m_repeatSchedule.Delay = value;
        }

        /// <summary>How often a held button clicks once it is repeating. Null, the default, follows <see cref="RepeatClickSchedule.DefaultInterval"/>.</summary>
        public TimeSpan? Interval
        {
            get => m_repeatSchedule.Interval;
            set => m_repeatSchedule.Interval = value;
        }

        /// <summary>A held repeat button pauses while the finger is off it, and goes on at the interval when it comes back</summary>
        public override bool Highlighted
        {
            get => base.Highlighted;
            set
            {
                base.Highlighted = value;
                if (m_repeatSchedule.IsHeld && !m_isSpaceHeld)
                {
                    if (value)
                    {
                        m_repeatSchedule.Resume();
                    }
                    else
                    {
                        m_repeatSchedule.Pause();
                    }

                    this.ScheduleRepeatTimer();
                }
            }
        }

        // ===========[ Public Interface Methods ]===================================
        // A repeat button clicks as soon as it is pressed
        public override bool BeginTracking (UITouch uitouch, UIEvent uievent)
        {
            bool isTracking = base.BeginTracking(uitouch, uievent);
            if (this.Enabled && !m_isSpaceHeld)
            {
                this.BeginHold();
            }

            return isTracking;
        }

        public override void EndTracking (UITouch uitouch, UIEvent uievent)
        {
            // Read before the base lets the highlight go. The highlight follows UIKit's own reach for the finger, so a hold
            //  that is not paused is lifting on the button, where TouchUpInside and the primary action follow; one lifting
            //  off it gets TouchUpOutside, which is not a click and goes through.
            bool isLiftingOnButton = m_repeatSchedule.IsHeld && !m_repeatSchedule.IsPaused;
            base.EndTracking(uitouch, uievent);
            this.EndRepeatHold();
            if (isLiftingOnButton)
            {
                this.SwallowTheRelease();
            }
        }

        public override void CancelTracking (UIEvent uievent)
        {
            base.CancelTracking(uievent);
            this.EndRepeatHold();
        }

        /// <summary>
        /// Space on a hardware keyboard, held while the button has focus, repeats on the press's own schedule. The key is
        /// this button's while held, so UIKit's own activation on its release is not a click more. Every other key goes on.
        /// </summary>
        public override void PressesBegan (NSSet<UIPress> presses, UIPressesEvent evt)
        {
            if (this.Enabled && !m_repeatSchedule.IsHeld && IsSpace(presses))
            {
                // Held down, it shows pressed, as a held finger does
                m_isSpaceHeld = true;
                this.Highlighted = true;
                this.BeginHold();
                return;
            }

            base.PressesBegan(presses, evt);
        }

        public override void PressesEnded (NSSet<UIPress> presses, UIPressesEvent evt)
        {
            if (m_isSpaceHeld && IsSpace(presses))
            {
                this.EndSpaceHold();
                return;
            }

            base.PressesEnded(presses, evt);
        }

        public override void PressesCancelled (NSSet<UIPress> presses, UIPressesEvent evt)
        {
            if (m_isSpaceHeld && IsSpace(presses))
            {
                this.EndSpaceHold();
                return;
            }

            base.PressesCancelled(presses, evt);
        }

        /// <summary>
        /// While a lift on the button is being swallowed, the actions UIKit sends for it (TouchUpInside and the primary
        /// action) are the end of a press that already clicked, not another click. Every C# control event arrives through here.
        /// </summary>
        public override void SendAction (Selector action, NSObject target, UIEvent uievent)
        {
            if (m_isSwallowingRelease && !m_isSendingRepeatClick)
            {
                return;
            }

            base.SendAction(action, target, uievent);
        }

        /// <summary>The same as the selector form, for handlers added as a UIAction</summary>
        public override void SendAction (UIAction action)
        {
            if (m_isSwallowingRelease && !m_isSendingRepeatClick)
            {
                return;
            }

            base.SendAction(action);
        }

        // Taken out of a window mid hold, it lets go, so a button put back later neither repeats nor shows pressed
        public override void WillMoveToWindow (UIWindow window)
        {
            base.WillMoveToWindow(window);
            if (window == null)
            {
                if (m_isSpaceHeld)
                {
                    m_isSpaceHeld = false;
                    this.Highlighted = false;
                }

                this.StopRepeating();
            }
        }

        private static bool IsSpace (NSSet<UIPress> presses)
        {
            foreach (UIPress press in presses)
            {
                if (press.Key?.KeyCode == UIKeyboardHidUsage.KeyboardSpacebar)
                {
                    return true;
                }
            }

            return false;
        }

        private void BeginHold ()
        {
            if (m_repeatSchedule.Press())
            {
                this.SendRepeatClick();
            }

            this.ScheduleRepeatTimer();
        }

        private void EndSpaceHold ()
        {
            m_isSpaceHeld = false;
            this.Highlighted = false;
            this.EndRepeatHold();
        }

        private void SendRepeatClick ()
        {
            m_isSendingRepeatClick = true;
            this.SendActionForControlEvents(UIControlEvent.PrimaryActionTriggered | UIControlEvent.TouchUpInside);
            m_isSendingRepeatClick = false;
        }

        private void ScheduleRepeatTimer ()
        {
            this.InvalidateRepeatTimer();
            TimeSpan? wait = m_repeatSchedule.TimeUntilNextClick;
            if (wait != null)
            {
                m_repeatTimer = NSTimer.CreateScheduledTimer(wait.Value, this.OnRepeatTimerFired);
            }
        }

        private void InvalidateRepeatTimer ()
        {
            if (m_repeatTimer != null)
            {
                m_repeatTimer.Invalidate();
                m_repeatTimer = null;
            }
        }

        private void EndRepeatHold ()
        {
            m_repeatSchedule.Release();
            this.InvalidateRepeatTimer();
        }

        // The actions UIKit sends as the finger lifts come after EndTracking, within the same touch handling, so the
        //  swallow is lifted on the next turn of the main loop, once they have gone by
        private void SwallowTheRelease ()
        {
            m_isSwallowingRelease = true;
            this.BeginInvokeOnMainThread(this.OnReleaseSwallowed);
        }

        private void StopRepeating ()
        {
            m_repeatSchedule.Release();
            this.InvalidateRepeatTimer();
            m_isSwallowingRelease = false;
        }
    }
}
