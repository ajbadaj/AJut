namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut;
    using AJut.DateAndTime;
    using AJut.UX;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;

    /// <summary>The model the DateTimeEditIngressControl page binds its date only sample to</summary>
    public sealed class DateSampleModel : NotifyPropertyChanged
    {
        private DateTime? m_due;

        public DateTime? Due
        {
            get => m_due;
            set => this.SetAndRaiseIfChanged(ref m_due, value);
        }
    }

    public sealed class DateTimeEditIngressControlPage : ShowroomPage
    {
        private readonly DateSampleModel m_model = new DateSampleModel();
        private readonly BindingSet m_bindings = new BindingSet();
        private readonly DateTimeEditIngressControl m_dateAndTime;
        private readonly Gtk.Label m_editReadout = ShowroomStyle.Understated("No edit yet");

        // ===========[ Setup/Construction/Teardown ]===========================
        public DateTimeEditIngressControlPage ()
            : base("DateTimeEditIngressControl", "Shows a date, a time, or both, and takes typed text as well as picks from a calendar and a time. Try: today, tomorrow, friday, next friday, in two weeks, +3d, -2w, 2026-12-24, friday 3pm, tomorrow at 15:30. Return takes what is typed, and Escape puts the value back. The rules are the ones every stack's DateTimeEditIngressControl follows, so the same text gets the same value on each.")
        {
            // 1. Date only, bound to a model
            DateTimeEditIngressControl dateOnly = MakeControl(control => control.UnsetTextPrompt = "No date");
            m_bindings.BindEditDateTime(dateOnly, m_model, nameof(DateSampleModel.Due), this.ReadDue, this.WriteDue);
            this.AddLabeledDemo("Date only", dateOnly);

            Gtk.Label modelReadout = ShowroomStyle.Understated(String.Empty);
            m_bindings.BindLabel(modelReadout, m_model, nameof(DateSampleModel.Due), this.ReadDueText);
            this.AddLabeledDemo("Model says", modelReadout);

            // 2. Time only, then both on each clock, whatever the culture
            this.AddLabeledDemo("Time only", MakeControl(control =>
            {
                control.IncludeDate = false;
                control.IncludeTime = true;
                control.UnsetTextPrompt = "No time";
            }));
            this.AddLabeledDemo("Date and time on a twenty four hour clock", MakeControl(control => ShowNow(control, eTimeFormat.TwentyFourHour)));
            this.AddLabeledDemo("Date and time on a twelve hour clock", MakeControl(control => ShowNow(control, eTimeFormat.TwelveHour)));

            // 3. In a format of its own, saying when a person changes it
            m_dateAndTime = MakeControl(control =>
            {
                control.IncludeTime = true;
                control.DisplayFormat = "ddd, MMM d yyyy 'at' h:mm tt";
            });
            m_dateAndTime.UserEditComplete += this.OnDateAndTimeEdited;
            this.AddLabeledDemo("Date and time, shown in a format of its own", m_dateAndTime);
            this.AddLabeledDemo("Last edit", m_editReadout);

            // 4. The rest of the settings
            this.AddLabeledDemo("A resolver of its own: q1 to q4 are quarters, and values show as one", MakeControl(control => control.TextResolver = new QuarterResolver()));
            this.AddLabeledDemo("Empty is invalid", MakeControl(control =>
            {
                control.TreatEmptyAsInvalid = true;
                control.UnsetTextPrompt = "A date is needed";
            }));
            this.AddLabeledDemo("Read only", MakeControl(control =>
            {
                ShowNow(control, eTimeFormat.CurrentCulture);
                control.IsReadOnly = true;
            }));
            this.AddLabeledDemo("Compact: TextBoxHeight 18, and padding 2 across", MakeControl(control =>
            {
                control.UnsetTextPrompt = "Type a date";
                control.TextBoxHeight = 18.0;
                control.TextBoxPadding = new AJutButton.ButtonPadding(2, 0, 2, 0);
            }));

            this.AddCode(
@"DateTimeEditIngressControl due = DateTimeEditIngressControl.New();
due.UnsetTextPrompt = ""No date"";
bindings.BindEditDateTime(
    due, model, nameof(Model.Due),
    () => model.Due, value => model.Due = value
);

DateTimeEditIngressControl starts = DateTimeEditIngressControl.New();
starts.IncludeTime = true;
starts.DisplayFormat = ""ddd, MMM d yyyy 'at' h:mm tt"";

// A resolver of its own, an IDateTimeTextResolver, reads the text and writes the value
starts.TextResolver = new QuarterResolver();"
            );
        }

        protected override void OnTeardown ()
        {
            m_dateAndTime.UserEditComplete -= this.OnDateAndTimeEdited;
            m_bindings.Dispose();
        }

        // ===========[ Events ]================================================
        private void OnDateAndTimeEdited (object sender, UserEditAppliedEventArgs e) => m_editReadout.SetText($"{e.OldValue ?? "(none)"} to {e.NewValue ?? "(none)"}");

        // ===========[ Helper Methods ]========================================
        private DateTime? ReadDue () => m_model.Due;
        private void WriteDue (DateTime? value) => m_model.Due = value;
        private string ReadDueText () => m_model.Due?.ToString("D") ?? "(none)";

        private static void ShowNow (DateTimeEditIngressControl control, eTimeFormat clock)
        {
            control.IncludeTime = true;
            control.TimeFormat = clock;
            control.EditDateTime = DateTime.Now;
        }

        private static DateTimeEditIngressControl MakeControl (Action<DateTimeEditIngressControl> style)
        {
            const int kControlWidth = 280;

            DateTimeEditIngressControl control = DateTimeEditIngressControl.New();
            control.SetSizeRequest(kControlWidth, -1);
            style(control);
            return control;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>
        /// Reads q1 to q4 (and "q1 2027") as the first day of that quarter, shows any value as its quarter, and leaves
        /// everything else typed to the default resolver
        /// </summary>
        private sealed class QuarterResolver : IDateTimeTextResolver
        {
            private const int kMonthsPerQuarter = 3;

            public DateTimeTextResolution Resolve (string text, DateTimeTextContext context)
            {
                // q1 to q4, alone for this year, or with a year after it, which is how a value shows ("Q4 2026"), so the
                //  shown text can be edited and read back
                string[] words = text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if ((words.Length is 1 or 2) && (words[0] is "q1" or "q2" or "q3" or "q4"))
                {
                    int year = context.Now.Year;
                    if ((words.Length == 2)
                        && (!Int32.TryParse(words[1], out year) || (year < DateTime.MinValue.Year) || (year > DateTime.MaxValue.Year)))
                    {
                        return DateTimeTextResolution.Failed($"'{words[1]}' isn't a year");
                    }

                    int quarter = words[0][1] - '0';
                    return DateTimeTextResolution.Resolved(new DateTime(year, ((quarter - 1) * kMonthsPerQuarter) + 1, 1));
                }

                return DateTimeTextResolver.Default.Resolve(text, context);
            }

            public string Format (DateTime? value, DateTimeTextContext context)
            {
                return (value == null) ? String.Empty : $"Q{((value.Value.Month - 1) / kMonthsPerQuarter) + 1} {value.Value.Year}";
            }
        }
    }
}
