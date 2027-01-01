namespace AJut.UX.Controls
{
    using System;
    using AJut.DateAndTime;
    using AJut.UX.Theming;
    using static AJut.UX.Controls.AJutButton;

    // ===========[ DateTimeEditIngressControl ]=================================
    // A date and time field with a picker button, the GTK counterpart of the control of the same name
    // on every other stack. At rest the field shows the value, in DisplayFormat or the culture's own
    // short form. Typed text is read by TextResolver (DateTimeTextResolver when there is none), so
    // "in two weeks", "friday", and "+3d" are as good as a written date. The button opens a popover
    // holding GTK's calendar, an hour and a minute, or both, as IncludeDate and IncludeTime ask.
    //
    // What typed text comes to, what a picked date or time does to the value, and when an edit is
    // complete are AJut.UX's DateTimeEditController. This class shows the result and has the pickers.
    //
    // The look is PathSelectionControl's: a bordered row (thicker along the bottom, rounded at every
    // corner) holding the text in a well that lights up while focused, the warning sign while the text
    // can't be read, then the picker button. The border is the accent while the text has the focus, and
    // the invalid color while the text can't be read, which wins.
    //
    // Editing:
    //  - Every keystroke reads the text again, for the invalid look and the tooltip, and changes
    //    nothing yet.
    //  - Return, or leaving the field, makes valid text the value; text that can't be read stays, to
    //    be fixed. Going to another window isn't leaving the field.
    //  - Escape puts the value back. With nothing typed it is left for whatever else wants it, such as
    //    a dialog to close.
    //  - The picker button settles anything typed, then opens the pickers on the value. A pick changes
    //    the value right away; with only a date to pick, picking it closes them. UserEditComplete is
    //    raised when they close, if the value changed.
    //
    // The text is a Gtk.Text, GTK's editable text with no frame of its own. It takes the AJut palette
    // through the "ajut-date" rules in StockWidgetTheme. Everything put on it, the button, and the
    // pickers goes through WeakRelay, or the control would never be collected.
    /// <summary>
    /// A date and time field that takes free-form typed text ("tomorrow", "in two weeks", "friday 3pm", a written date) and has a
    /// button that opens a calendar and a time to pick from. It judges typed text as it is typed and shows text it can't read with a
    /// red border, a warning sign, and the reason as its tooltip.
    /// </summary>
    [GObject.Subclass<CustomWidget>]
    public partial class DateTimeEditIngressControl : CustomWidget, IUserEditNotifier, IDateTimeEditHost
    {
        private const int kButtonWidth = 26;
        private const double kBorderThickness = SnapshotXT.kFieldBorderThickness;
        private const double kWellMargin = 3.0;
        private const int kWarningWidth = 22;

        // GTK's own classes. Unthemed the first is all that dims the text; the themed rules take over from it.
        private const string kDimClass = "dim-label";
        private const string kCalendarDayClass = "day-number";

        private readonly Gtk.Text m_text = Gtk.Text.New();
        private readonly DateTimePickerButton m_pickerButton = DateTimePickerButton.New();

        private DateTimeEditController m_controller;
        private FieldLeaveWatch m_textLeaveWatch;
        private string m_unsetTextPrompt;
        private double m_textBoxHeight = 22.0;
        private ButtonPadding m_textBoxPadding = new ButtonPadding(7.0, 2.0, 7.0, 2.0);
        private bool m_isFocused;
        private Gtk.Popover m_popover;
        private Gtk.Calendar m_calendar;
        private TimeOfDayEditor m_timeEditor;
        private bool m_isOpen;
        private bool m_isSyncingPickers;
        private bool m_isCalendarPressed;
        private bool m_isPressOnShownDay;
        private bool m_shouldCloseOnRelease;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a control with no value yet, for a date</summary>
        public static DateTimeEditIngressControl New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kFewestCharacters = 6;
            const int kUsualCharacters = 22;

            m_controller = new DateTimeEditController(this);

            // 1. The text
            m_text.AddCssClass("ajut-date");
            m_text.SetWidthChars(kFewestCharacters);
            m_text.SetMaxWidthChars(kUsualCharacters);
            m_text.OnChanged += WeakRelay.For<DateTimeEditIngressControl, Gtk.Editable>(this, OnTextChanged);

            Gtk.EventControllerFocus focus = Gtk.EventControllerFocus.New();
            focus.OnEnter += WeakRelay.For<DateTimeEditIngressControl, Gtk.EventControllerFocus>(this, OnTextFocused);
            focus.OnLeave += WeakRelay.For<DateTimeEditIngressControl, Gtk.EventControllerFocus>(this, OnTextUnfocused);
            m_text.AddController(focus);
            m_textLeaveWatch = new FieldLeaveWatch(m_text, this.OnTextLeft);

            // Ahead of the text, which would keep Escape and Return for itself
            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            keys.OnKeyPressed += WeakRelay.For<DateTimeEditIngressControl, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnTextKeyPressed);
            m_text.AddController(keys);
            m_text.SetParent(this);

            // 2. The button
            m_pickerButton.Clicked += WeakRelay.ForEvent<DateTimeEditIngressControl, EventArgs>(this, OnPickerButtonClicked);
            m_pickerButton.SetParent(this);

            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
            this.OnMap += this.OnOwnMap;
            this.OnUnmap += this.OnOwnUnmap;

            this.SayWhatItIs();
            m_controller.ShowValueAsText();
        }

        // ===========[ Events ]================================================
        /// <summary>Raised whenever <see cref="EditDateTime"/> changes: from typing, a picker, or code. Bind two-way through this.</summary>
        public event EventHandler<EventArgs> EditDateTimeChanged;

        /// <summary>
        /// Raised once a person has changed the value: when typed text is taken, and when the pickers close on a different value than
        /// they opened on. Values set from code don't raise it. Old and new values are DateTime?.
        /// </summary>
        public event EventHandler<UserEditAppliedEventArgs> UserEditComplete;

        private static void OnTextChanged (DateTimeEditIngressControl self, Gtk.Editable text) => self.m_controller.OnTextEdited(self.m_text.GetText());
        private static void OnTextFocused (DateTimeEditIngressControl self, Gtk.EventControllerFocus focus) => self.SetFocused(true);

        private static void OnTextUnfocused (DateTimeEditIngressControl self, Gtk.EventControllerFocus focus) => self.SetFocused(false);
        private void OnTextLeft () => m_controller.CommitText();

        private static bool OnTextKeyPressed (DateTimeEditIngressControl self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            switch (e.Keyval)
            {
                case Gdk.Constants.KEY_Return:
                case Gdk.Constants.KEY_KP_Enter:
                case Gdk.Constants.KEY_ISO_Enter:
                    // Keeps the field focused, and takes the text, as leaving it does
                    self.m_controller.CommitText();
                    return true;

                case Gdk.Constants.KEY_Escape when self.m_controller.HasUncommittedText:
                    self.m_controller.ShowValueAsText();
                    return true;

                default:
                    return false;
            }
        }

        private static void OnPickerButtonClicked (DateTimeEditIngressControl self, EventArgs e) => self.OpenPickers();
        private static void OnDaySelected (DateTimeEditIngressControl self, Gtk.Calendar calendar) => self.TakePickedDate();

        // GTK selects a day as it is pressed. Two things are done from here, once the click is over:
        //  - Closing the pickers. Closed with the button still down, GTK gives the next click on the control to nobody.
        //  - A pick of the day that is selected already, which GTK says nothing of. Paging to another month takes the selected day along, so it can
        //    be a date that hasn't been picked.
        private static void OnCalendarPressed (DateTimeEditIngressControl self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            self.m_isCalendarPressed = true;
            Gtk.Widget pressed = self.m_calendar?.Pick(e.X, e.Y, Gtk.PickFlags.Default);
            self.m_isPressOnShownDay = (pressed != null) && pressed.HasCssClass(kCalendarDayClass) && ((pressed.GetStateFlags() & Gtk.StateFlags.Selected) != 0);
        }

        private static void OnCalendarReleased (DateTimeEditIngressControl self, Gtk.GestureClick click, Gtk.GestureClick.ReleasedSignalArgs e) => self.EndCalendarPress(self.m_isPressOnShownDay);
        private static void OnCalendarPressCanceled (DateTimeEditIngressControl self, Gtk.Gesture click, Gtk.Gesture.CancelSignalArgs e) => self.EndCalendarPress(isPick: false);

        private static void OnTimePicked (DateTimeEditIngressControl self, EventArgs e) => self.m_controller.PickTimeOfDay(self.m_timeEditor.Time);

        private static void OnPopoverClosed (DateTimeEditIngressControl self, Gtk.Popover popover)
        {
            if (popover == self.m_popover)
            {
                self.OnPickersClosed();
            }
        }

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            if (this.IsSensitive())
            {
                m_text.RemoveCssClass(kDimClass);
            }
            else
            {
                m_text.AddCssClass(kDimClass);
            }

            this.QueueDraw();
        }

        // Going from its window, or being hidden, with the pickers open: GTK hides them along with the control, and they are left at that. Taken
        //  out right now, the window goes on holding the control (see PopupMenuButton). They are taken out if the control comes back.
        private void OnOwnUnmap (Gtk.Widget sender, EventArgs e) => this.OnPickersClosed();
        private void OnOwnMap (Gtk.Widget sender, EventArgs e) => this.DropPickers();

        // ===========[ Properties ]============================================
        /// <summary>
        /// The date and time being edited, or null for none. A date only control keeps it at midnight when it sets it, and a time only
        /// control leaves its date as it was.
        /// </summary>
        public DateTime? EditDateTime
        {
            get => m_controller.Value;
            set => m_controller.Value = value;
        }

        /// <summary>Whether the date is edited. With this and <see cref="IncludeTime"/> both off, both are edited.</summary>
        public bool IncludeDate
        {
            get => m_controller.IncludeDate;
            set
            {
                m_controller.IncludeDate = value;
                this.SayWhatItIs();
            }
        }

        /// <summary>Whether the time of day is edited</summary>
        public bool IncludeTime
        {
            get => m_controller.IncludeTime;
            set
            {
                m_controller.IncludeTime = value;
                this.SayWhatItIs();
            }
        }

        /// <summary>
        /// The .NET date and time format the value is shown in ("yyyy-MM-dd", "ddd, MMM d"). With none, it is the culture's short date,
        /// short time, or both, by what is edited. A format .NET can't use (one half typed, say) shows the culture's form as well,
        /// until it is fixed.
        /// </summary>
        public string DisplayFormat
        {
            get => m_controller.DisplayFormat;
            set => m_controller.DisplayFormat = value;
        }

        /// <summary>
        /// The clock a time is shown and picked on: the culture's own (the default), twelve hour with AM and PM, or twenty four hour
        /// with neither. It sets the shown text while there is no <see cref="DisplayFormat"/>, and the time picker either way.
        /// </summary>
        public eTimeFormat TimeFormat
        {
            get => m_controller.TimeFormat;
            set => m_controller.TimeFormat = value;
        }

        /// <summary>What reads typed text and writes the value as text. With none, <see cref="DateTimeTextResolver.Default"/> does both.</summary>
        public IDateTimeTextResolver TextResolver
        {
            get => m_controller.TextResolver;
            set => m_controller.TextResolver = value;
        }

        /// <summary>When true, empty text is invalid rather than a way to set no value</summary>
        public bool TreatEmptyAsInvalid
        {
            get => m_controller.TreatEmptyAsInvalid;
            set => m_controller.TreatEmptyAsInvalid = value;
        }

        /// <summary>
        /// Shows the value without letting it change: the field takes no typing, and its text is in italics. The picker button still
        /// opens the pickers, marked read-only, to show the value, and they take no picks.
        /// </summary>
        public bool IsReadOnly
        {
            get => m_controller.IsReadOnly;
            set
            {
                // Read-only looks as editable does but for the text, in italics and a touch faded
                const double kReadOnlyTextOpacity = 0.85;
                const string kItalicFromStartToEnd = "0 -1 style italic";

                m_controller.IsReadOnly = value;
                m_text.SetEditable(!value);
                m_text.SetOpacity(value ? kReadOnlyTextOpacity : 1.0);
                using (Pango.AttrList attributes = value ? Pango.AttrList.FromString(kItalicFromStartToEnd) : Pango.AttrList.New())
                {
                    m_text.SetAttributes(attributes);
                }
            }
        }

        /// <summary>The prompt the field shows while there is no value and nothing typed</summary>
        public string UnsetTextPrompt
        {
            get => m_unsetTextPrompt;
            set
            {
                m_unsetTextPrompt = value;
                m_text.SetPlaceholderText(value);
                this.SayWhatItIs();
            }
        }

        /// <summary>
        /// The picture the picker button shows, drawn in the button's glyph color, taking only its shape from the picture. With none, it
        /// is a calendar, or a clock for a time only control.
        /// </summary>
        public Gdk.Paintable PickerButtonContent
        {
            get => m_pickerButton.Content;
            set => m_pickerButton.Content = value;
        }

        /// <summary>Whether the text in the field can be read as a value</summary>
        public bool IsTextValid => m_controller.IsTextValid;

        /// <summary>Why the text in the field can't be read, or null when it can</summary>
        public string InvalidTextReason => m_controller.InvalidTextReason;

        /// <summary>The control's tooltip: what typed text will come to, or why it can't be read</summary>
        public string CurrentToolTip => m_controller.CurrentToolTip;

        /// <summary>True while the pickers are open</summary>
        public bool ShowEditDisplay => m_isOpen;

        /// <summary>The height of the field's well, in pixels, as PathSelectionControl's: 22 by default</summary>
        public double TextBoxHeight
        {
            get => m_textBoxHeight;
            set
            {
                m_textBoxHeight = value;
                this.QueueResize();
            }
        }

        /// <summary>The space between the field's well and its text: 2 above and below and 7 across by default, which keeps the text clear of the frame</summary>
        public ButtonPadding TextBoxPadding
        {
            get => m_textBoxPadding;
            set
            {
                m_textBoxPadding = value;
                this.QueueResize();
            }
        }

        /// <summary>The text field inside, for anything not passed through here</summary>
        public Gtk.Text TextField => m_text;

        internal DateTimePickerButton PickerButton => m_pickerButton;
        internal Gtk.Calendar Calendar => m_calendar;
        internal TimeOfDayEditor TimeEditor => m_timeEditor;

        private int FrameHeight => (int)Math.Ceiling(m_textBoxHeight + (2.0 * kWellMargin) + (3.0 * kBorderThickness));

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // The button takes what it is given, and GTK wants every child asked
            m_pickerButton.Measure(orientation, -1, out _, out _, out _, out _);
            m_text.Measure(orientation, -1, out int textMinimum, out int textNatural, out _, out _);
            if (orientation == Gtk.Orientation.Vertical)
            {
                minimum = this.FrameHeight;
                natural = minimum;
                return;
            }

            // Always with room for the warning sign, so showing it never changes the control's size
            int around = (int)Math.Ceiling((2.0 * (kBorderThickness + kWellMargin)) + m_textBoxPadding.Left + m_textBoxPadding.Right + kWarningWidth + kButtonWidth);
            minimum = textMinimum + around;
            natural = Math.Max(minimum, textNatural + around);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            // 1. The button, inside the frame's border at its end
            double frameTop = this.FindFrameTop(height);
            PlaceChild(m_pickerButton, width - kBorderThickness - kButtonWidth, frameTop + kBorderThickness, kButtonWidth, this.FrameHeight - (3.0 * kBorderThickness));

            // 2. The text, which puts itself in the middle of the height it gets. A well shorter than a line of it still gets a whole line, around
            //  the same middle, and cuts it off when it draws.
            Box well = this.FindWell(width, height);
            m_text.Measure(Gtk.Orientation.Vertical, -1, out int lineHeight, out _, out _, out _);
            double roomHeight = well.Height - m_textBoxPadding.Top - m_textBoxPadding.Bottom;
            double textHeight = Math.Max(lineHeight, roomHeight);
            PlaceChild(
                m_text,
                well.X + m_textBoxPadding.Left,
                well.Y + m_textBoxPadding.Top + ((roomHeight - textHeight) / 2.0),
                well.Width - m_textBoxPadding.Left - m_textBoxPadding.Right,
                textHeight
            );

            // 3. GTK leaves placing a popover to the widget it hangs off, each time that widget is placed
            m_popover?.Present();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kWarningSize = 14.0;

            int width = this.GetWidth();
            int height = this.GetHeight();
            double frameTop = this.FindFrameTop(height);
            bool isEnabled = this.IsSensitive();
            Box well = this.FindWell(width, height);

            // 1. The frame's surface and everything on it, cut to its rounded corners
            snapshot.PushFieldFrame(isEnabled ? MobileLook.DateTimeEditIngressControl.FrameSurface : MobileLook.NumericEditor.FrameSurfaceDisabled, frameTop, width, this.FrameHeight);
            if (m_isFocused)
            {
                snapshot.AppendInsetWell(MobileLook.DateTimeEditIngressControl.WellSurface, well.X, well.Y, well.Width, well.Height);
            }

            if (!m_controller.IsTextValid)
            {
                double start = well.X + well.Width + kWellMargin + ((kWarningWidth - kWarningSize) / 2.0);
                double top = well.Y + ((well.Height - kWarningSize) / 2.0);
                snapshot.AppendWarningSign(start, top, kWarningSize, ThemedColors.Get(MobileLook.DateTimeEditIngressControl.WarningGlyph));
            }

            using (Graphene.Rect textRoom = SnapshotXT.MakeRect(well.X, well.Y, well.Width, well.Height))
            {
                snapshot.PushClip(textRoom);
                this.SnapshotChild(m_text, snapshot);
                snapshot.Pop();
            }

            this.SnapshotChild(m_pickerButton, snapshot);
            snapshot.Pop();

            // 2. The border
            snapshot.AppendFieldBorder(this.PickBorderKey(isEnabled), frameTop, width, this.FrameHeight);
        }

        // ===========[ IDateTimeEditHost Implementations ]=====================
        // New text loses the caret, so only a difference is written
        void IDateTimeEditHost.ShowText (string text)
        {
            if (m_text.GetText() != text)
            {
                m_text.SetText(text);
                m_text.SetPosition(-1);
            }
        }

        void IDateTimeEditHost.OnValueChanged (bool isFromPerson) => this.EditDateTimeChanged?.Invoke(this, EventArgs.Empty);

        void IDateTimeEditHost.ShowTextState ()
        {
            this.SetTooltipText(m_controller.CurrentToolTip);
            m_text.SetAccessibleDescription(m_controller.InvalidTextReason);

            // The warning sign takes its room from the text's, so nothing outside the control moves
            this.QueueAllocate();
            this.QueueDraw();
        }

        void IDateTimeEditHost.RaiseUserEditComplete (DateTime? oldValue, DateTime? newValue)
        {
            this.UserEditComplete?.Invoke(this, new UserEditAppliedEventArgs(oldValue, newValue));
        }

        // ===========[ Helper Methods ]========================================
        // The invalid border wins over the focused one. The well follows the focus alone.
        private string PickBorderKey (bool isEnabled)
        {
            if (!isEnabled)
            {
                return MobileLook.NumericEditor.FrameBorderDisabled;
            }

            if (!m_controller.IsTextValid)
            {
                return MobileLook.DateTimeEditIngressControl.FrameBorderInvalid;
            }

            return m_isFocused ? MobileLook.DateTimeEditIngressControl.FrameBorderFocused : MobileLook.DateTimeEditIngressControl.FrameBorder;
        }

        private void SetFocused (bool isFocused)
        {
            m_isFocused = isFocused;
            this.QueueDraw();
        }

        // What a screen reader calls the field: its prompt, or what it takes
        private void SayWhatItIs ()
        {
            bool showsDate = m_controller.ShowsDate;
            string whatItTakes = (showsDate && m_controller.ShowsTime) ? "Date and time" : (showsDate ? "Date" : "Time");
            m_text.SetAccessibleName(String.IsNullOrEmpty(m_unsetTextPrompt) ? whatItTakes : m_unsetTextPrompt);
            m_pickerButton.IsForTime = !showsDate;
        }

        private void OpenPickers ()
        {
            const int kPopoverGap = 2;

            if (m_isOpen || !this.IsSensitive() || !this.GetMapped() || !m_controller.BeginPickerEdit())
            {
                return;
            }

            // The last ones stay until now, since GTK is still using them as it says they closed
            this.DropPickers();
            m_isCalendarPressed = false;
            m_isPressOnShownDay = false;
            m_shouldCloseOnRelease = false;
            m_popover = Gtk.Popover.New();
            m_popover.SetChild(this.MakePickers());
            m_popover.SetPosition(Gtk.PositionType.Bottom);
            m_popover.SetOffset(0, kPopoverGap);
            m_popover.OnClosed += WeakRelay.For<DateTimeEditIngressControl, Gtk.Popover>(this, OnPopoverClosed);
            m_popover.LetGoOfWindowOnceClosed();
            m_popover.SetParent(this);

            // At the button, rather than the middle of the control
            m_popover.SetPointingTo(new Gdk.Rectangle { X = this.GetWidth() - kButtonWidth, Y = 0, Width = kButtonWidth, Height = this.GetHeight() });
            m_isOpen = true;
            m_pickerButton.IsOpen = true;
            m_popover.Popup();
        }

        private Gtk.Widget MakePickers ()
        {
            const string kReadOnlyNote = "<i>Read-only</i>";

            Gtk.Box pickers = Gtk.Box.New(Gtk.Orientation.Vertical, (int)MobileLook.DateTimeEditIngressControl.PickerSpacing);
            if (m_controller.IsReadOnly)
            {
                Gtk.Label note = Gtk.Label.New(null);
                note.SetMarkup(kReadOnlyNote);
                note.AddCssClass(kDimClass);
                pickers.Append(note);
            }

            // A calendar that is off can't page through the months, so read-only it stays on, and a date picked is put straight back
            m_calendar = null;
            if (m_controller.ShowsDate)
            {
                m_calendar = Gtk.Calendar.New();
                m_calendar.OnDaySelected += WeakRelay.For<DateTimeEditIngressControl, Gtk.Calendar>(this, OnDaySelected);
                Gtk.GestureClick click = Gtk.GestureClick.New();
                click.SetPropagationPhase(Gtk.PropagationPhase.Capture);
                click.OnPressed += WeakRelay.For<DateTimeEditIngressControl, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnCalendarPressed);
                click.OnReleased += WeakRelay.For<DateTimeEditIngressControl, Gtk.GestureClick, Gtk.GestureClick.ReleasedSignalArgs>(this, OnCalendarReleased);
                click.OnCancel += WeakRelay.For<DateTimeEditIngressControl, Gtk.Gesture, Gtk.Gesture.CancelSignalArgs>(this, OnCalendarPressCanceled);
                m_calendar.AddController(click);
                pickers.Append(m_calendar);
            }

            m_timeEditor = null;
            if (m_controller.ShowsTime)
            {
                m_timeEditor = TimeOfDayEditor.New();
                m_timeEditor.SetHalign(Gtk.Align.Center);
                m_timeEditor.SetSensitive(!m_controller.IsReadOnly);
                m_timeEditor.TimePicked += WeakRelay.ForEvent<DateTimeEditIngressControl, EventArgs>(this, OnTimePicked);
                pickers.Append(m_timeEditor);
            }

            this.SyncPickersToValue();
            return pickers;
        }

        private void DropPickers ()
        {
            Gtk.Popover popover = m_popover;
            m_popover = null;
            m_calendar = null;
            m_timeEditor = null;
            popover?.Unparent();
        }

        private void SyncPickersToValue ()
        {
            // A date goes in at the middle of its day, so no daylight saving change can move it onto another
            const int kMidday = 12;

            DateTime shown = m_controller.Value ?? DateTime.Now;
            m_isSyncingPickers = true;
            if (m_calendar != null)
            {
                using (GLib.DateTime date = GLib.DateTime.NewLocal(shown.Year, shown.Month, shown.Day, kMidday, 0, 0.0))
                {
                    m_calendar.SetDate(date);
                }
            }

            m_timeEditor?.Show(shown.TimeOfDay, m_controller.UsesTwelveHourClock);
            m_isSyncingPickers = false;
        }

        private void TakePickedDate ()
        {
            if (m_isSyncingPickers || !m_isOpen || (m_calendar == null))
            {
                return;
            }

            if (m_controller.IsReadOnly)
            {
                this.SyncPickersToValue();
                return;
            }

            using (GLib.DateTime date = m_calendar.GetDate())
            {
                if (m_controller.PickDate(new DateTime(date.GetYear(), date.GetMonth(), date.GetDayOfMonth())))
                {
                    m_shouldCloseOnRelease = m_isCalendarPressed;
                    if (!m_isCalendarPressed)
                    {
                        m_popover.Popdown();
                    }
                }
            }
        }

        private void EndCalendarPress (bool isPick)
        {
            m_isPressOnShownDay = false;
            m_isCalendarPressed = false;
            if (isPick)
            {
                this.TakePickedDate();
            }
            else if (m_shouldCloseOnRelease)
            {
                m_popover?.Popdown();
            }
        }

        private void OnPickersClosed ()
        {
            if (m_isOpen)
            {
                m_timeEditor?.TakeWhatIsTyped();
                m_isOpen = false;
                m_pickerButton.IsOpen = false;
                m_controller.EndPickerEdit();
            }
        }

        private double FindFrameTop (int height) => Math.Floor((height - this.FrameHeight) / 2.0);

        // The well runs from the frame's start to whatever comes first after it: the warning sign, or the button
        private Box FindWell (int width, int height)
        {
            double inset = kBorderThickness + kWellMargin;
            double end = width - kBorderThickness - kButtonWidth - kWellMargin;
            if (!m_controller.IsTextValid)
            {
                end -= kWarningWidth;
            }

            return new Box(inset, this.FindFrameTop(height) + inset, Math.Max(0.0, end - inset), Math.Max(0.0, m_textBoxHeight));
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A place in the control, in pixels from its top left corner</summary>
        private readonly record struct Box (double X, double Y, double Width, double Height);
    }
}
