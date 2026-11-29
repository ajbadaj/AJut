namespace AJut.UX.Controls
{
    using System;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using DPUtils = AJut.UX.DPUtils<AJutRepeatButton>;

    /// <summary>
    /// An <see cref="AJutButton"/> that keeps clicking while it is held: once on the press, again after
    /// <see cref="Delay"/>, then every <see cref="Interval"/> until it is let go, on the timing every AJut stack shares
    /// (<see cref="RepeatClickSchedule"/>). Click and Command run on the press and on every repeat. A pointer that slides
    /// off while held pauses the repeats, and coming back resumes them at the interval with no new delay; letting go off
    /// the button clicks nothing. Holding Space repeats on the same timing; Enter clicks once.
    /// </summary>
    /// <remarks>
    /// How a repeat clicks: ButtonBase raises Click only from inside the framework (there is no OnClick to call), and the
    /// stock RepeatButton is sealed. The button's own automation peer is the one way in: a ButtonAutomationPeer's Invoke
    /// raises Click once, synchronously, with the button as the sender, and runs Command, the same as a press. It throws
    /// (COMException 0x80040200) on a disabled button, a Command that cannot execute included, so each repeat checks
    /// IsEnabled first. Every repeat raises the automation Invoked event, as WPF's RepeatButton does on each of its
    /// repeats, so a screen reader hears what it would from a stock repeat button. Use this route only where a button
    /// genuinely clicks from code on its own behalf; it is not a way to click buttons programmatically for tests or other
    /// controls. Debug fact winui3-raise-click-from-code.
    ///
    /// The press clicks through the framework itself, since ClickMode is Press here. ButtonBase drops IsPressed when a
    /// held pointer slides off and raises it again when it comes back, clicking only on the first press, so while the
    /// pointer is still captured IsPressed going false is a pause and coming back true a resume. Space sets IsPressed
    /// with no capture, so its release is a release.
    /// </remarks>
    public class AJutRepeatButton : AJutButton
    {
        /// <summary>The value <see cref="Delay"/> and <see cref="Interval"/> take to follow the shared defaults</summary>
        public const int kFollowSharedDefaults = -1;

        private readonly RepeatClickSchedule m_schedule = new RepeatClickSchedule();
        private DispatcherQueueTimer m_timer;
        private bool m_isPointerHeld;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutRepeatButton ()
        {
            this.DefaultStyleKey = typeof(AJutRepeatButton);

            // A repeat button clicks on the press; the repeats that follow are timed here
            this.ClickMode = ClickMode.Press;

            // Its own property and event, so both live exactly as long as the button and need no unregister
            this.RegisterPropertyChangedCallback(IsPressedProperty, this.OnIsPressedChanged);
            this.Unloaded += this.OnUnloaded;
        }

        // ===========[ Events ]===================================
        private void OnIsPressedChanged (DependencyObject sender, DependencyProperty property)
        {
            if (this.IsPressed && this.IsEnabled)
            {
                if (m_schedule.IsHeld)
                {
                    m_schedule.Resume();
                }
                else
                {
                    m_schedule.Press();
                }
            }
            else if (m_isPointerHeld && this.IsEnabled)
            {
                // Still captured, so the pointer slid off rather than let go
                m_schedule.Pause();
            }
            else
            {
                m_schedule.Release();
            }

            this.RestartTimer();
        }

        private void OnTimerTick (DispatcherQueueTimer sender, object args)
        {
            if (!this.IsEnabled)
            {
                m_schedule.Release();
            }

            if (m_schedule.OnTimerElapsed())
            {
                this.RaiseRepeatClick();
            }

            this.RestartTimer();
        }

        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            m_isPointerHeld = false;
            m_schedule.Release();
            this.StopTimer();
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty DelayProperty = DPUtils.Register(_ => _.Delay, kFollowSharedDefaults, (d, e) => d.m_schedule.Delay = ToTiming(e.NewValue));
        /// <summary>
        /// The milliseconds a held button waits after its first click before it repeats. Left at
        /// <see cref="kFollowSharedDefaults"/>, it follows <see cref="RepeatClickSchedule.DefaultDelay"/>, looked up on each
        /// press, which RunOnetimeSetup sets to WinUI3's own 250.
        /// </summary>
        public int Delay
        {
            get => (int)this.GetValue(DelayProperty);
            set => this.SetValue(DelayProperty, value);
        }

        public static readonly DependencyProperty IntervalProperty = DPUtils.Register(_ => _.Interval, kFollowSharedDefaults, (d, e) => d.m_schedule.Interval = ToTiming(e.NewValue));
        /// <summary>
        /// The milliseconds between clicks once a held button is repeating. Left at <see cref="kFollowSharedDefaults"/>, it
        /// follows <see cref="RepeatClickSchedule.DefaultInterval"/>, which RunOnetimeSetup sets to WinUI3's own 250.
        /// </summary>
        public int Interval
        {
            get => (int)this.GetValue(IntervalProperty);
            set => this.SetValue(IntervalProperty, value);
        }

        // ===========[ Public Interface Methods ]===================================
        protected override void OnPointerPressed (PointerRoutedEventArgs e)
        {
            base.OnPointerPressed(e);
            m_isPointerHeld = this.IsPressed;
        }

        protected override void OnPointerReleased (PointerRoutedEventArgs e)
        {
            this.EndPointerHold();
            base.OnPointerReleased(e);
        }

        protected override void OnPointerCaptureLost (PointerRoutedEventArgs e)
        {
            this.EndPointerHold();
            base.OnPointerCaptureLost(e);
        }

        protected override void OnPointerCanceled (PointerRoutedEventArgs e)
        {
            this.EndPointerHold();
            base.OnPointerCanceled(e);
        }

        /// <summary>
        /// Raises one repeat's Click and Command through the button's automation peer. A disabled button clicks nothing.
        /// </summary>
        /// <returns>Whether the click was raised</returns>
        internal bool RaiseRepeatClick ()
        {
            // Invoke throws on a disabled button, a Command that cannot execute included
            if (!this.IsEnabled)
            {
                return false;
            }

            if (FrameworkElementAutomationPeer.CreatePeerForElement(this) is not IInvokeProvider invoke)
            {
                return false;
            }

            invoke.Invoke();
            return true;
        }

        private static TimeSpan? ToTiming (int milliseconds) => milliseconds < 0 ? null : TimeSpan.FromMilliseconds(milliseconds);

        private void EndPointerHold ()
        {
            m_isPointerHeld = false;
            m_schedule.Release();
            this.RestartTimer();
        }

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
                m_timer = this.DispatcherQueue.CreateTimer();
                m_timer.IsRepeating = false;
                m_timer.Tick += this.OnTimerTick;
            }

            m_timer.Interval = wait.Value;
            m_timer.Start();
        }

        // The running timer is held by the dispatcher queue, and its Tick holds this button, so it is stopped and let go
        //  whenever nothing is due rather than kept for the next press
        private void StopTimer ()
        {
            if (m_timer != null)
            {
                m_timer.Stop();
                m_timer.Tick -= this.OnTimerTick;
                m_timer = null;
            }
        }
    }
}
