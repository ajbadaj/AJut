namespace AJut.UX.Controls
{
    using System;
    using System.Globalization;
    using AJut.DateAndTime;

    // ===========[ TimeOfDayEditor ]============================================
    // The hour and the minute of a DateTimeEditIngressControl's pickers, since GTK has a calendar and
    // no time picker: a NumericEditor for each, and on a twelve hour clock a button for which half of
    // the day it is. What a step or a typed hour comes to is TimeOfDayRules, which WPF's time editor
    // goes by too: stepping past 11 goes on into the other half of the day, as a clock does, an hour
    // typed stays in the half it is in, and text that is no hour or minute changes nothing.
    //
    // What is typed counts once it is entered: with Return, by leaving the box, or by a step or the
    // half of the day, which both go on from it.
    [GObject.Subclass<CustomWidget>]
    internal partial class TimeOfDayEditor : CustomWidget
    {
        private const int kHoursPerBigStep = 3;
        private const int kMinutesPerBigStep = 15;

        private readonly TimePartEditor m_hour = TimePartEditor.New("Hour", kHoursPerBigStep);
        private readonly Gtk.Label m_colon = Gtk.Label.New(":");
        private readonly TimePartEditor m_minute = TimePartEditor.New("Minute", kMinutesPerBigStep);
        private readonly AJutButton m_halfOfDay = AJutButton.New();
        private TimeSpan m_time;
        private bool m_usesTwelveHourClock;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static TimeOfDayEditor New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kSpacing = 4;

            // Side by side, whichever way text runs, as a time is written
            Gtk.BoxLayout layout = Gtk.BoxLayout.New(Gtk.Orientation.Horizontal);
            layout.SetSpacing(kSpacing);
            this.SetLayoutManager(layout);
            this.SetDirection(Gtk.TextDirection.Ltr);

            m_hour.SetValign(Gtk.Align.Center);
            m_hour.TextEntered += WeakRelay.ForEvent<TimeOfDayEditor, EventArgs>(this, OnTextEntered);
            m_hour.Stepped += WeakRelay.ForEvent<TimeOfDayEditor, EventArgs<int>>(this, OnHourStepped);
            m_minute.SetValign(Gtk.Align.Center);
            m_minute.TextEntered += WeakRelay.ForEvent<TimeOfDayEditor, EventArgs>(this, OnTextEntered);
            m_minute.Stepped += WeakRelay.ForEvent<TimeOfDayEditor, EventArgs<int>>(this, OnMinuteStepped);
            m_halfOfDay.Clicked += WeakRelay.ForEvent<TimeOfDayEditor, EventArgs>(this, OnHalfOfDayClicked);

            m_hour.SetParent(this);
            m_colon.SetParent(this);
            m_minute.SetParent(this);
            m_halfOfDay.SetParent(this);
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when a person picks another time, with a step, by typing, or by the half of the day. <see cref="Show"/> doesn't raise it.</summary>
        public event EventHandler<EventArgs> TimePicked;

        private static void OnTextEntered (TimeOfDayEditor self, EventArgs e) => self.TakeWhatIsTyped();
        private static void OnHourStepped (TimeOfDayEditor self, EventArgs<int> e) => self.Pick(TimeOfDayRules.StepHour(self.ReadWhatIsTyped(), e.Value));

        // By how far it steps, so a big one lands on the quarters of the hour
        private static void OnMinuteStepped (TimeOfDayEditor self, EventArgs<int> e) => self.Pick(TimeOfDayRules.StepMinute(self.ReadWhatIsTyped(), Math.Sign(e.Value), Math.Abs(e.Value)));
        private static void OnHalfOfDayClicked (TimeOfDayEditor self, EventArgs e) => self.Pick(TimeOfDayRules.ToggleHalfOfDay(self.ReadWhatIsTyped()));

        // ===========[ Properties ]============================================
        /// <summary>The time of day it holds, without what is typed and not yet entered</summary>
        public TimeSpan Time => m_time;

        internal TimePartEditor Hour => m_hour;
        internal TimePartEditor Minute => m_minute;
        internal AJutButton HalfOfDay => m_halfOfDay;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Shows a time of day on one clock or the other, without raising <see cref="TimePicked"/></summary>
        public void Show (TimeSpan time, bool usesTwelveHourClock)
        {
            m_time = time;
            m_usesTwelveHourClock = usesTwelveHourClock;
            this.ShowTime();
        }

        /// <summary>Takes what is typed and not yet entered, as leaving its box does</summary>
        public void TakeWhatIsTyped () => this.Pick(this.ReadWhatIsTyped());

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            for (Gtk.Widget child = this.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                this.SnapshotChild(child, snapshot);
            }
        }

        // ===========[ Helper Methods ]========================================
        // A box that was not typed in reads as the time held, and so does one with no hour or minute in it
        private TimeSpan ReadWhatIsTyped ()
        {
            TimeOfDayRules.TryReadHour(m_hour.Text, m_time, m_usesTwelveHourClock, out TimeSpan time);
            TimeOfDayRules.TryReadMinute(m_minute.Text, time, out time);
            return time;
        }

        private void Pick (TimeSpan time)
        {
            bool isNewTime = time != m_time;
            m_time = time;

            // For the same time too, which puts back a box that was cleared
            this.ShowTime();
            if (isNewTime)
            {
                this.TimePicked?.Invoke(this, EventArgs.Empty);
            }
        }

        private void ShowTime ()
        {
            m_hour.Text = TimeOfDayRules.GetClockHour(m_time, m_usesTwelveHourClock).ToString(CultureInfo.InvariantCulture);
            m_minute.Text = m_time.Minutes.ToString("00", CultureInfo.InvariantCulture);

            // A culture that writes its time on a twenty four hour clock can have no words for these
            DateTimeFormatInfo format = CultureInfo.CurrentCulture.DateTimeFormat;
            bool isAfternoon = TimeOfDayRules.IsAfternoon(m_time);
            string designator = isAfternoon ? format.PMDesignator : format.AMDesignator;
            m_halfOfDay.Title = String.IsNullOrEmpty(designator) ? (isAfternoon ? "PM" : "AM") : designator;
            m_halfOfDay.SetVisible(m_usesTwelveHourClock);
        }
    }
}
