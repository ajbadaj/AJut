namespace AJut.UX.Controls
{
    using System;
    using System.Windows;
    using System.Windows.Input;
    using System.Windows.Threading;
    using DPUtils = AJut.UX.DPUtils<AJutRepeatButton>;

    /// <summary>
    /// An <see cref="AJutButton"/> that clicks on the press, and again and again while it is held: once after
    /// <see cref="Delay"/>, then every <see cref="Interval"/>, until it is let go. Click and Command run on the press and on
    /// every repeat. The timing is AJut.UX's <see cref="RepeatClickSchedule"/>, the same on every AJut stack.
    /// </summary>
    /// <remarks>
    /// It behaves the way WPF's own RepeatButton does. Its ClickMode is Press. Sliding the mouse off the held button pauses
    /// the repeats, and coming back resumes them at the interval with no new delay; letting go while off clicks nothing.
    /// Holding Space repeats on the same timing as a held press, and Enter clicks once. Each repeat raises the automation
    /// Invoked event, as a click does.
    ///
    /// It is built on AJutButton rather than the stock RepeatButton, which keeps its timer private, so the shared schedule
    /// could not drive it.
    /// </remarks>
    public class AJutRepeatButton : AJutButton
    {
        /// <summary>The value <see cref="Delay"/> and <see cref="Interval"/> take to follow the shared defaults</summary>
        public const int kFollowDefaults = -1;

        private readonly RepeatClickSchedule m_schedule = new RepeatClickSchedule();
        private DispatcherTimer m_timer;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutRepeatButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutRepeatButton), new FrameworkPropertyMetadata(typeof(AJutRepeatButton)));
        }

        public AJutRepeatButton ()
        {
            // Its own event, so the handler lives exactly as long as the button and needs no unsubscribe
            this.Unloaded += this.OnUnloaded;
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty DelayProperty = DPUtils.Register(_ => _.Delay, kFollowDefaults, (d, e) => d.m_schedule.Delay = ToTiming(e.NewValue));
        /// <summary>
        /// The milliseconds a held button waits after its first click before it repeats. Left at
        /// <see cref="kFollowDefaults"/> (the default) or any negative value, it follows
        /// <see cref="RepeatClickSchedule.DefaultDelay"/>, which RunOnetimeSetup sets from the system's keyboard repeat
        /// delay.
        /// </summary>
        public int Delay
        {
            get => (int)this.GetValue(DelayProperty);
            set => this.SetValue(DelayProperty, value);
        }

        public static readonly DependencyProperty IntervalProperty = DPUtils.Register(_ => _.Interval, kFollowDefaults, (d, e) => d.m_schedule.Interval = ToTiming(e.NewValue));
        /// <summary>
        /// The milliseconds between clicks once a held button is repeating. Left at <see cref="kFollowDefaults"/> (the
        /// default) or any negative value, it follows <see cref="RepeatClickSchedule.DefaultInterval"/>, which
        /// RunOnetimeSetup sets from the system's keyboard repeat speed.
        /// </summary>
        public int Interval
        {
            get => (int)this.GetValue(IntervalProperty);
            set => this.SetValue(IntervalProperty, value);
        }

        // ===========[ Properties ]===================================
        /// <summary>How long until the next repeat click, or null when none is due (released, paused or disabled)</summary>
        internal TimeSpan? TimeUntilNextRepeat => m_schedule.TimeUntilNextClick;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>The repeat timer fired: clicks if the schedule says so, then waits for the next one</summary>
        internal void OnRepeatTimerElapsed ()
        {
            if (!this.IsEnabled)
            {
                m_schedule.Release();
            }

            if (m_schedule.OnTimerElapsed())
            {
                // OnClick raises Click, runs Command and raises the automation Invoked event, as a press does
                this.OnClick();
            }

            this.RestartTimer();
        }

        private static TimeSpan? ToTiming (int milliseconds) => milliseconds < 0 ? null : TimeSpan.FromMilliseconds(milliseconds);

        private void RestartTimer ()
        {
            TimeSpan? wait = m_schedule.TimeUntilNextClick;
            if (wait == null)
            {
                this.StopTimer();
                return;
            }

            if (m_timer == null)
            {
                m_timer = new DispatcherTimer(DispatcherPriority.Input, this.Dispatcher);
                m_timer.Tick += this.OnTimerTick;
            }

            m_timer.Stop();
            m_timer.Interval = wait.Value;
            m_timer.Start();
        }

        private void StopTimer ()
        {
            if (m_timer != null)
            {
                m_timer.Stop();
                m_timer.Tick -= this.OnTimerTick;
                m_timer = null;
            }
        }

        // ===========[ Events ]===================================
        // ButtonBase says what the press is doing through IsPressed: it goes true on a mouse press or Space, drops while the
        //  held mouse is off the button (the button keeps the mouse captured), comes back when it returns, and drops for good
        //  on release or a lost capture. With ClickMode Press, ButtonBase clicks the first press itself, so a new press here
        //  only starts the schedule, and coming back is a resume, never a click.
        protected override void OnPropertyChanged (DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if ((e.Property != IsPressedProperty) && (e.Property != IsEnabledProperty))
            {
                return;
            }

            if (!this.IsEnabled)
            {
                m_schedule.Release();
            }
            else if (this.IsPressed)
            {
                if (m_schedule.IsPaused)
                {
                    m_schedule.Resume();
                }
                else
                {
                    m_schedule.Press();
                }
            }
            else if (this.IsMouseCaptured)
            {
                m_schedule.Pause();
            }
            else
            {
                m_schedule.Release();
            }

            this.RestartTimer();
        }

        protected override void OnLostMouseCapture (MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (!this.IsPressed)
            {
                m_schedule.Release();
                this.RestartTimer();
            }
        }

        private void OnTimerTick (object sender, EventArgs e) => this.OnRepeatTimerElapsed();

        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            m_schedule.Release();
            this.StopTimer();
        }
    }
}
