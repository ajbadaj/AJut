namespace AJut.UX.Controls
{
    using System;
    using System.Globalization;
    using AJut.DateAndTime;

    // ===========[ TimeOfDayEditor ]============================================
    // The hour and the minute of a DateTimeEditIngressControl's pickers, since GTK has a calendar and
    // no time picker: a spin button for each, and on a twelve hour clock a button for which half of
    // the day it is. What a step or a typed hour comes to is TimeOfDayRules, which WPF's time editor
    // goes by too: stepping past 11 goes on into the other half of the day, as a clock does, an hour
    // typed stays in the half it is in, and text that is no hour or minute changes nothing.
    //
    // A spin button caps what is typed to its range before it says anything, so the range of the hour
    // is the whole day's on either clock, and what was typed is read from the text itself.
    [GObject.Subclass<CustomWidget>]
    internal partial class TimeOfDayEditor : CustomWidget
    {
        private const int kHoursPerDay = 24;
        private const int kHoursPerPage = 3;
        private const int kMinutesPerHour = 60;

        private readonly Gtk.SpinButton m_hour = Gtk.SpinButton.NewWithRange(0, kHoursPerDay - 1, 1);
        private readonly Gtk.Label m_colon = Gtk.Label.New(":");
        private readonly Gtk.SpinButton m_minute = Gtk.SpinButton.NewWithRange(0, kMinutesPerHour - 1, 1);
        private readonly AJutButton m_halfOfDay = AJutButton.New();
        private TimeSpan m_time;
        private bool m_usesTwelveHourClock;
        private bool m_isShowing;
        private string m_typedHour;
        private string m_typedMinute;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static TimeOfDayEditor New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kSpacing = 4;
            const int kMinutesPerPage = 15;

            // 1. Side by side, whichever way text runs, as a time is written
            Gtk.BoxLayout layout = Gtk.BoxLayout.New(Gtk.Orientation.Horizontal);
            layout.SetSpacing(kSpacing);
            this.SetLayoutManager(layout);
            this.SetDirection(Gtk.TextDirection.Ltr);

            // 2. Both go around: from the last hour to the first, and within the hour
            foreach (Gtk.SpinButton spinner in new[] { m_hour, m_minute })
            {
                spinner.SetWrap(true);
                spinner.SetNumeric(true);
                spinner.SetValign(Gtk.Align.Center);
            }

            m_hour.SetIncrements(1, kHoursPerPage);
            m_hour.SetAccessibleName("Hour");
            m_hour.OnOutput += OnHourOutput;
            m_hour.OnValueChanged += WeakRelay.For<TimeOfDayEditor, Gtk.SpinButton>(this, OnHourChanged);
            m_minute.SetIncrements(1, kMinutesPerPage);
            m_minute.SetAccessibleName("Minute");
            m_minute.OnOutput += OnMinuteOutput;
            m_minute.OnValueChanged += WeakRelay.For<TimeOfDayEditor, Gtk.SpinButton>(this, OnMinuteChanged);
            m_halfOfDay.SetValign(Gtk.Align.Center);
            m_halfOfDay.Clicked += WeakRelay.ForEvent<TimeOfDayEditor, EventArgs>(this, OnHalfOfDayClicked);

            m_hour.SetParent(this);
            m_colon.SetParent(this);
            m_minute.SetParent(this);
            m_halfOfDay.SetParent(this);
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when a person picks another time, with a step, by typing, or by the half of the day. <see cref="Show"/> doesn't raise it.</summary>
        public event EventHandler<EventArgs> TimePicked;

        // GTK asks for a new value's text while the old text is still there: the text this last showed for a step, and anything else for a
        //  number typed. These two hold nothing of the editor's, so they are plain handlers.
        private static bool OnHourOutput (Gtk.SpinButton hour, EventArgs e)
        {
            if (hour.GetParent() is TimeOfDayEditor editor)
            {
                string text = hour.GetText();
                editor.m_typedHour = (text == editor.HourText) ? null : text;
            }

            return false;
        }

        private static bool OnMinuteOutput (Gtk.SpinButton minute, EventArgs e)
        {
            if (minute.GetParent() is TimeOfDayEditor editor)
            {
                string shown = minute.GetText();
                editor.m_typedMinute = (shown == editor.MinuteText) ? null : shown;
            }

            ShowText(minute, FormatMinute(minute.GetValueAsInt()));
            return true;
        }

        private static void OnHourChanged (TimeOfDayEditor self, Gtk.SpinButton sender)
        {
            if (self.m_isShowing)
            {
                return;
            }

            if (self.m_typedHour != null)
            {
                TimeOfDayRules.TryReadHour(self.m_typedHour, self.m_time, self.m_usesTwelveHourClock, out TimeSpan typed);
                self.PickTyped(typed);
                return;
            }

            // On a twelve hour clock a step past 12 or below 1 is still in the button's range, and its size says where it goes
            int hour = self.m_hour.GetValueAsInt();
            int steps = hour - TimeOfDayRules.GetClockHour(self.m_time, self.m_usesTwelveHourClock);
            bool isAnEndOfTheRange = (hour == 0) || (hour == kHoursPerDay - 1);
            if (isAnEndOfTheRange && (Math.Abs(steps) > kHoursPerPage))
            {
                // Further than any step: Ctrl with Home or End, or around from the last hour to the first
                self.Pick(new TimeSpan(hour, self.m_time.Minutes, self.m_time.Seconds));
            }
            else if (steps != 0)
            {
                self.Pick(TimeOfDayRules.StepHour(self.m_time, steps));
            }
        }

        private static void OnMinuteChanged (TimeOfDayEditor self, Gtk.SpinButton sender)
        {
            if (self.m_isShowing)
            {
                return;
            }

            if (self.m_typedMinute != null)
            {
                TimeOfDayRules.TryReadMinute(self.m_typedMinute, self.m_time, out TimeSpan typed);
                self.PickTyped(typed);
                return;
            }

            if (self.m_minute.GetValueAsInt() != self.m_time.Minutes)
            {
                self.Pick(new TimeSpan(self.m_time.Hours, self.m_minute.GetValueAsInt(), 0));
            }
        }

        private static void OnHalfOfDayClicked (TimeOfDayEditor self, EventArgs e) => self.Pick(TimeOfDayRules.ToggleHalfOfDay(self.m_time));

        // ===========[ Properties ]============================================
        /// <summary>The time of day it shows</summary>
        public TimeSpan Time => m_time;

        // What each box shows for the time, untouched
        private string HourText => TimeOfDayRules.GetClockHour(m_time, m_usesTwelveHourClock).ToString(CultureInfo.InvariantCulture);
        private string MinuteText => FormatMinute(m_time.Minutes);

        internal Gtk.SpinButton Hour => m_hour;
        internal Gtk.SpinButton Minute => m_minute;
        internal AJutButton HalfOfDay => m_halfOfDay;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Shows a time of day on one clock or the other, without raising <see cref="TimePicked"/></summary>
        public void Show (TimeSpan time, bool usesTwelveHourClock)
        {
            m_time = time;
            m_usesTwelveHourClock = usesTwelveHourClock;
            this.ShowTime();
        }

        /// <summary>Takes a number that was typed and not yet entered, as leaving its box does</summary>
        public void TakeWhatIsTyped ()
        {
            m_hour.Update();
            m_minute.Update();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            for (Gtk.Widget child = this.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                this.SnapshotChild(child, snapshot);
            }
        }

        // ===========[ Helper Methods ]========================================
        private static string FormatMinute (int minute) => minute.ToString("00", CultureInfo.InvariantCulture);

        private static void ShowText (Gtk.SpinButton box, string text)
        {
            if (box.GetText() != text)
            {
                box.SetText(text);
            }
        }

        // Text that is no hour or minute reads as the time held, and only goes back to it
        private void PickTyped (TimeSpan time)
        {
            if (time == m_time)
            {
                this.ShowTime();
            }
            else
            {
                this.Pick(time);
            }
        }

        private void Pick (TimeSpan time)
        {
            m_time = time;
            this.ShowTime();
            this.TimePicked?.Invoke(this, EventArgs.Empty);
        }

        private void ShowTime ()
        {
            m_isShowing = true;
            m_hour.SetValue(TimeOfDayRules.GetClockHour(m_time, m_usesTwelveHourClock));
            m_minute.SetValue(m_time.Minutes);

            // Setting a spin button's value while it says that it changed has GTK say so all over again once this is done, since an
            //  adjustment's value-changed doesn't nest (G_SIGNAL_NO_RECURSE). The box would then still hold what it held before, and that would
            //  be taken for something typed. With the text put right here, the second time finds nothing new.
            // https://gitlab.gnome.org/GNOME/gtk/-/blob/main/gtk/gtkadjustment.c
            ShowText(m_hour, this.HourText);
            ShowText(m_minute, this.MinuteText);
            m_isShowing = false;

            // A culture that writes its time on a twenty four hour clock can have no words for these
            DateTimeFormatInfo format = CultureInfo.CurrentCulture.DateTimeFormat;
            bool isAfternoon = TimeOfDayRules.IsAfternoon(m_time);
            string designator = isAfternoon ? format.PMDesignator : format.AMDesignator;
            m_halfOfDay.Title = String.IsNullOrEmpty(designator) ? (isAfternoon ? "PM" : "AM") : designator;
            m_halfOfDay.SetVisible(m_usesTwelveHourClock);
        }
    }
}
