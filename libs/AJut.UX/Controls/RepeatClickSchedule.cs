namespace AJut.UX.Controls
{
    using System;

    /// <summary>
    /// When a held repeat button clicks, toolkit free, so every stack's AJutRepeatButton keeps the same timing. A press
    /// clicks at once; held, it clicks again once the delay has passed, then every interval until it is let go. A pointer
    /// that slides off the button while it is held pauses the repeats, and coming back onto it resumes them at the
    /// interval, with no new delay and no click of its own. Letting go while off the button clicks nothing. That is what a
    /// WPF RepeatButton does: its timer keeps running while the pointer is off, and its ticks click nothing until it is
    /// back.
    /// </summary>
    /// <remarks>
    /// The schedule keeps no clock. Each stack runs its own one shot timer: after any call here it starts that timer for
    /// <see cref="TimeUntilNextClick"/>, or stops it when that is null, and calls <see cref="OnTimerElapsed"/> when it
    /// fires. A press from the keyboard (a held Space) is the same press on the same timing: a key held down repeats on
    /// this schedule, and the key's own auto repeat presses are ignored, since a press while already held is not a new
    /// press.
    ///
    /// The timing is the button's own <see cref="Delay"/> and <see cref="Interval"/> when it has them, and otherwise the
    /// shared defaults, looked up on every press and never stored, so a button made before the defaults were set still
    /// follows them. Each stack's RunOnetimeSetup sets the defaults to that platform's own repeat timing through
    /// <see cref="SetDefaults"/>; an app that wants its own calls it after RunOnetimeSetup. An app that never calls
    /// RunOnetimeSetup gets <see cref="kFallbackDelayMilliseconds"/> and <see cref="kFallbackIntervalMilliseconds"/>.
    /// </remarks>
    public sealed class RepeatClickSchedule
    {
        /// <summary>The delay a held button waits before it repeats, for a stack or test that never sets the defaults</summary>
        public const int kFallbackDelayMilliseconds = 350;

        /// <summary>The time between repeats once a held button is repeating, for a stack or test that never sets the defaults</summary>
        public const int kFallbackIntervalMilliseconds = 45;

        // A zero interval would ask a timer to fire as fast as it can, which floods the UI thread
        private static readonly TimeSpan kMinimumInterval = TimeSpan.FromMilliseconds(1);

        private static TimeSpan g_defaultDelay = TimeSpan.FromMilliseconds(kFallbackDelayMilliseconds);
        private static TimeSpan g_defaultInterval = TimeSpan.FromMilliseconds(kFallbackIntervalMilliseconds);

        private TimeSpan? m_delay;
        private TimeSpan? m_interval;
        private TimeSpan m_pressDefaultDelay;
        private TimeSpan m_pressDefaultInterval;
        private bool m_isPastDelay;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <summary>A schedule that follows the shared defaults until it is given a delay or interval of its own</summary>
        public RepeatClickSchedule ()
        {
        }

        /// <summary>A schedule with its own delay and interval. Either may be null to follow the shared default.</summary>
        public RepeatClickSchedule (TimeSpan? delay, TimeSpan? interval)
        {
            this.Delay = delay;
            this.Interval = interval;
        }

        // ===========[ Properties ]===================================
        /// <summary>The delay every schedule with none of its own uses (see <see cref="SetDefaults"/>)</summary>
        public static TimeSpan DefaultDelay => g_defaultDelay;

        /// <summary>The interval every schedule with none of its own uses (see <see cref="SetDefaults"/>)</summary>
        public static TimeSpan DefaultInterval => g_defaultInterval;

        /// <summary>
        /// How long a held button waits after its first click before it repeats, or null to follow
        /// <see cref="DefaultDelay"/>. A negative delay is taken as none.
        /// </summary>
        public TimeSpan? Delay
        {
            get => m_delay;
            set => m_delay = value.HasValue ? ClampDelay(value.Value) : null;
        }

        /// <summary>
        /// How often a held button clicks once it is repeating, or null to follow <see cref="DefaultInterval"/>. Anything
        /// under a millisecond is taken as one. A change while repeating takes the next tick.
        /// </summary>
        public TimeSpan? Interval
        {
            get => m_interval;
            set => m_interval = value.HasValue ? ClampInterval(value.Value) : null;
        }

        /// <summary>Whether the button is held down, whether or not the pointer is over it right now</summary>
        public bool IsHeld { get; private set; }

        /// <summary>Whether the button is held but the pointer has slid off it, so it is not repeating</summary>
        public bool IsPaused { get; private set; }

        /// <summary>Whether a timer should be running: held, with the pointer on the button</summary>
        public bool IsRepeating => this.IsHeld && !this.IsPaused;

        /// <summary>How long to wait for the next click: the delay, then the interval. Null when nothing is due, so the timer stops.</summary>
        public TimeSpan? TimeUntilNextClick
        {
            get
            {
                if (!this.IsRepeating)
                {
                    return null;
                }

                // The button's own values are read live, so a change while held takes the next tick, as WPF's does; the
                //  shared defaults are the ones in force when it was pressed
                return m_isPastDelay ? (m_interval ?? m_pressDefaultInterval) : (m_delay ?? m_pressDefaultDelay);
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Sets the delay and interval every schedule with none of its own follows, from its next press on. Each stack's
        /// RunOnetimeSetup calls this with its platform's own repeat timing.
        /// </summary>
        public static void SetDefaults (TimeSpan delay, TimeSpan interval)
        {
            g_defaultDelay = ClampDelay(delay);
            g_defaultInterval = ClampInterval(interval);
        }

        /// <summary>The button went down</summary>
        /// <returns>Whether to click now: true for a new press, false for a press while already held (a key's auto repeat)</returns>
        public bool Press ()
        {
            if (this.IsHeld)
            {
                return false;
            }

            this.IsHeld = true;
            this.IsPaused = false;
            m_isPastDelay = false;
            m_pressDefaultDelay = g_defaultDelay;
            m_pressDefaultInterval = g_defaultInterval;
            return true;
        }

        /// <summary>The pointer slid off the button while it is still held: the repeats stop until it comes back</summary>
        public void Pause ()
        {
            if (this.IsHeld)
            {
                this.IsPaused = true;
            }
        }

        /// <summary>The pointer came back onto the held button: the repeats go on at the interval, with no new delay and no click now</summary>
        public void Resume ()
        {
            if (this.IsHeld && this.IsPaused)
            {
                this.IsPaused = false;
                m_isPastDelay = true;
            }
        }

        /// <summary>The button was let go, or the press was lost (capture taken, disabled, removed). Nothing clicks for it.</summary>
        public void Release ()
        {
            this.IsHeld = false;
            this.IsPaused = false;
            m_isPastDelay = false;
        }

        /// <summary>The stack's timer fired</summary>
        /// <returns>Whether to click now. A tick that was already on its way when the button was let go or paused clicks nothing.</returns>
        public bool OnTimerElapsed ()
        {
            if (!this.IsRepeating)
            {
                return false;
            }

            m_isPastDelay = true;
            return true;
        }

        private static TimeSpan ClampDelay (TimeSpan delay) => delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
        private static TimeSpan ClampInterval (TimeSpan interval) => interval < kMinimumInterval ? kMinimumInterval : interval;
    }
}
