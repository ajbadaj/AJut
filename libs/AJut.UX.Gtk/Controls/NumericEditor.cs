namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ NumericEditor ]==============================================
    // A number field with nudge buttons: the GTK view over AJut.UX's NumericEditorController,
    // which owns every rule (keeping the value's numeric type, parsing, clamping to Minimum and
    // Maximum, decimal places, nudging, and what to do with out-of-range text). This class only
    // shows the text, the error and the buttons, and passes the user's edits in.
    //
    // It draws WinUI3's NumericEditor: a frame on the pop-out surface, with the number in a sunk
    // well on the left, and a narrow column on the right that is the increase button over its top
    // half and the decrease button over its bottom half, with a "#" drawn under both. The frame's
    // border shows focus, brightens under the mouse, and turns the error color for out-of-range
    // text, which also shows a warning sign beside the well, with the error as the tooltip. An
    // optional label sits in front of the frame.
    //
    // Editing, as on the other stacks:
    //  - Every keystroke updates Value (clamped), while out-of-range text stays on screen.
    //  - Return, or leaving the field, commits: FixOnCommit snaps the text to the clamped value,
    //    ErrorAndToolTip keeps the text and shows the error. Going to another window isn't leaving
    //    the field.
    //  - Up and Down arrows nudge, and so do the buttons, which repeat while held. Control nudges
    //    by BigNudge, Shift by SmallNudge. The mouse wheel is left to what the editor is in, so
    //    scrolling a page of editors never changes one.
    //
    // The number is a Gtk.Text, GTK's editable text with no frame of its own, so selecting,
    // copying, undo and input methods are GTK's. It takes the AJut palette through the
    // "ajut-number" rules in StockWidgetTheme. Everything put on it and on the buttons goes through
    // WeakRelay, or the editor would never be collected.
    [GObject.Subclass<CustomWidget>]
    public partial class NumericEditor : CustomWidget, INumericEditorHost
    {
        private const double kBorderThickness = 1.0;
        private const double kCornerRadius = 4.0;
        private const int kMinimumHeight = 24;
        private const int kStepColumnWidth = 22;

        // The well: its margin inside the frame, the shadow along its top and left, and the room around the number
        private const double kWellInset = 3.0;
        private const double kWellShadowThickness = SnapshotXT.kWellShadowThickness;
        private const double kTextPaddingX = 4.0;
        private const double kTextPaddingY = 2.0;

        private const double kWarningSize = 14.0;
        private const double kWarningSpacing = 2.0;

        // GTK's own class for what is dimmed. Unthemed it is all that dims the number; the themed rules take over from it.
        private const string kDimClass = "dim-label";

        // WinUI3's "#"
        private const string kMarkPathData = "m 5.7274579 31.027604 c 6.1e-4 -0.181901 0.29828 -1.991458 0.66146 -4.02124 0.36319 -2.02978 0.66034 -3.845483 0.66034 -4.034895 0 -0.264424 -0.76791 -0.344385 -3.3073 -0.344385 H 0.43466788 V 21.436459 20.245834 H 4.0015079 c 3.4835 0 3.56991 -0.01391 3.69861 -0.595313 0.32839 -1.483507 0.93664 -5.067738 0.93664 -5.519332 0 -0.468693 -0.25631 -0.499939 -4.10105 -0.499939 H 0.43466788 V 12.440625 11.25 H 4.8002979 c 2.40109 0 4.37335 -0.02976 4.3828 -0.06614 0.009 -0.03638 0.46088 -2.5069269 1.0031901 -5.4901039 l 0.98601 -5.42395898 1.40053 -0.08075 c 1.2453 -0.0718 1.38481 -0.02782 1.25873 0.396875 -0.24227 0.81606498 -1.75522 9.54501688 -1.75522 10.12673388 0 0.537766 0.0985 0.549066 4.16719 0.477924 l 4.16718 -0.07286 0.91985 -5.4901039 0.91985 -5.49010398 h 1.26297 c 1.02759 0 1.26239 0.08629 1.25991 0.46302 -0.002 0.254662 -0.3575 2.54661498 -0.7907 5.09322998 -0.4332 2.546614 -0.78902 4.8385669 -0.7907 5.0932289 -0.003 0.418257 0.34226 0.46302 3.56882 0.46302 h 3.57188 v 1.190625 1.190625 h -3.83646 c -2.11005 0 -3.83725 0.02977 -3.83821 0.06615 -9.7e-4 0.03638 -0.2383 1.435365 -0.52741 3.108854 -0.28912 1.67349 -0.52645 3.132005 -0.52742 3.241146 -9.6e-4 0.109141 1.96278 0.198438 4.36387 0.198438 h 4.36563 v 1.184377 1.184377 l -4.56406 0.07239 -4.56407 0.07239 -0.58489 3.439583 c -0.32169 1.891771 -0.6545 3.826537 -0.73959 4.29948 -0.14998 0.833622 -0.19476 0.859895 -1.46563 0.859895 -0.72101 0 -1.30978 -0.0893 -1.30838 -0.198437 10e-4 -0.109141 0.29791 -1.924844 0.65891 -4.034896 0.36101 -2.110052 0.65752 -3.988236 0.65892 -4.173741 0.002 -0.262543 -0.94974 -0.321173 -4.29481 -0.264584 l -4.2973501 0.0727 -0.77415 4.299479 -0.77415 4.299479 h -1.2785 c -0.84701 0 -1.27812 -0.111619 -1.27738 -0.330729 z M 18.823788 19.980316 c 0.30491 -0.493356 1.14494 -5.950483 0.94788 -6.157766 -0.10749 -0.113067 -2.03088 -0.172598 -4.2742 -0.132292 l -4.07876 0.07328 -0.54914 3.112841 c -0.30203 1.712062 -0.49141 3.170578 -0.42084 3.241145 0.25749 0.257487 8.21167 0.12717 8.37506 -0.137212 z";
        private static readonly PathMarkupData kMarkPath = PathMarkup.Parse(kMarkPathData);

        private readonly Gtk.Text m_text = Gtk.Text.New();
        private readonly NumericEditorNudgeButton m_increaseButton = NumericEditorNudgeButton.New(isPositive: true);
        private readonly NumericEditorNudgeButton m_decreaseButton = NumericEditorNudgeButton.New(isPositive: false);
        private NumericEditorController m_controller;
        private FieldLeaveWatch m_textLeaveWatch;
        private object m_value;
        private Type m_enforceNumericType;
        private double m_minimum = Double.NegativeInfinity;
        private double m_maximum = Double.PositiveInfinity;
        private int m_decimalPlacesAllowed = -1;
        private eOutOfBoundsResponse m_outOfBoundsResponse = eOutOfBoundsResponse.ErrorAndToolTip;
        private string m_errorMessage;
        private string m_label;
        private bool m_isReadOnly;
        private bool m_isFocused;
        private bool m_isPointerOverFrame;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes an editor with no value yet, which shows 0</summary>
        public static NumericEditor New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kFewestCharacters = 3;
            const int kUsualCharacters = 10;

            // 1. The number. Monospace is GTK's own class: digits then line up the same way as the value changes.
            m_text.AddCssClass("ajut-number");
            m_text.AddCssClass("monospace");
            m_text.SetWidthChars(kFewestCharacters);
            m_text.SetMaxWidthChars(kUsualCharacters);
            m_text.OnChanged += WeakRelay.For<NumericEditor, Gtk.Editable>(this, OnTextChanged);

            Gtk.EventControllerFocus focus = Gtk.EventControllerFocus.New();
            focus.OnEnter += WeakRelay.For<NumericEditor, Gtk.EventControllerFocus>(this, OnTextFocused);
            focus.OnLeave += WeakRelay.For<NumericEditor, Gtk.EventControllerFocus>(this, OnTextUnfocused);
            m_text.AddController(focus);
            m_textLeaveWatch = new FieldLeaveWatch(m_text, this.OnTextLeft);

            // Ahead of the text, which would take an arrow for its caret. Return is watched for here too: with
            //  GirCore 0.8.1, a handler on Gtk.Text's own activate signal has GTK report a misuse (g_value_type_compatible) at each Return.
            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            keys.OnKeyPressed += WeakRelay.For<NumericEditor, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnTextKeyPressed);
            m_text.AddController(keys);
            m_text.SetParent(this);

            // 2. The step buttons
            m_increaseButton.Clicked += WeakRelay.ForEvent<NumericEditor, EventArgs>(this, OnIncreaseClicked);
            m_decreaseButton.Clicked += WeakRelay.ForEvent<NumericEditor, EventArgs>(this, OnDecreaseClicked);
            m_increaseButton.SetParent(this);
            m_decreaseButton.SetParent(this);

            // 3. The pointer over the frame, the buttons and the number included
            Gtk.EventControllerMotion pointer = Gtk.EventControllerMotion.New();
            pointer.OnEnter += WeakRelay.For<NumericEditor, Gtk.EventControllerMotion, Gtk.EventControllerMotion.EnterSignalArgs>(this, OnPointerEntered);
            pointer.OnMotion += WeakRelay.For<NumericEditor, Gtk.EventControllerMotion, Gtk.EventControllerMotion.MotionSignalArgs>(this, OnPointerMoved);
            pointer.OnLeave += WeakRelay.For<NumericEditor, Gtk.EventControllerMotion>(this, OnPointerLeft);
            this.AddController(pointer);
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;

            m_controller = new NumericEditorController(this);
            m_controller.OnValueChanged(null);
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="Value"/> changes, from typing, nudging or code</summary>
        public event EventHandler<EventArgs> ValueChanged;

        private static void OnTextChanged (NumericEditor self, Gtk.Editable text) => self.TakeEditedText(self.m_text.GetText());
        private static void OnTextFocused (NumericEditor self, Gtk.EventControllerFocus focus) => self.SetFocused(true);

        private static void OnTextUnfocused (NumericEditor self, Gtk.EventControllerFocus focus) => self.SetFocused(false);
        private void OnTextLeft () => this.CommitText();

        private static bool OnTextKeyPressed (NumericEditor self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            if (self.m_isReadOnly)
            {
                return false;
            }

            if (e.Keyval is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter or Gdk.Constants.KEY_ISO_Enter)
            {
                self.CommitText();
                return true;
            }

            bool isUp = e.Keyval is Gdk.Constants.KEY_Up or Gdk.Constants.KEY_KP_Up;
            bool isDown = e.Keyval is Gdk.Constants.KEY_Down or Gdk.Constants.KEY_KP_Down;
            if (!isUp && !isDown)
            {
                return false;
            }

            self.NudgeFromInput(isUp, e.State);
            return true;
        }

        private static void OnIncreaseClicked (NumericEditor self, EventArgs e) => self.NudgeFromButton(true);
        private static void OnDecreaseClicked (NumericEditor self, EventArgs e) => self.NudgeFromButton(false);
        private static void OnPointerEntered (NumericEditor self, Gtk.EventControllerMotion pointer, Gtk.EventControllerMotion.EnterSignalArgs e) => self.SetPointerOverFrame(e.X >= self.FrameStart);
        private static void OnPointerMoved (NumericEditor self, Gtk.EventControllerMotion pointer, Gtk.EventControllerMotion.MotionSignalArgs e) => self.SetPointerOverFrame(e.X >= self.FrameStart);
        private static void OnPointerLeft (NumericEditor self, Gtk.EventControllerMotion pointer) => self.SetPointerOverFrame(false);
        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e) => this.ShowWhetherEditable();

        // ===========[ Properties ]============================================
        /// <summary>
        /// The number being edited. Its numeric type is kept: give it an int and every edit stays an int.
        /// Null shows 0 (as a double). Typing updates it on every keystroke, clamped to the bounds.
        /// </summary>
        public object Value
        {
            get => m_value;
            set
            {
                if (Equals(m_value, value))
                {
                    return;
                }

                m_value = value;
                m_controller.OnValueChanged(value);

                // A value that changed type on the way in (text, or a number of another type than the enforced one) was already
                //  written back through ShowValue, which raised ValueChanged. Raise here only when the value given is still the one
                //  kept, so a change raises once.
                if (Equals(m_value, value))
                {
                    this.ValueChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// The numeric type every value is kept in, however it arrives (text, or a number of another type); null, the
        /// default, keeps whatever type each value has. A value already set is converted to it, so the order the two
        /// are set in does not matter.
        /// </summary>
        public Type EnforceNumericType
        {
            get => m_enforceNumericType;
            set
            {
                if (m_enforceNumericType != value)
                {
                    m_enforceNumericType = value;
                    m_controller.OnEnforcedTypeChanged(value);
                }
            }
        }

        /// <summary>The lowest value allowed; negative infinity, the default, means no lower bound</summary>
        public double Minimum
        {
            get => m_minimum;
            set
            {
                m_minimum = value;
                m_controller.OnValueChanged(m_value);
            }
        }

        /// <summary>The highest value allowed; positive infinity, the default, means no upper bound</summary>
        public double Maximum
        {
            get => m_maximum;
            set
            {
                m_maximum = value;
                m_controller.OnValueChanged(m_value);
            }
        }

        /// <summary>How many decimal places typed text may keep; -1, the default, means no limit</summary>
        public int DecimalPlacesAllowed
        {
            get => m_decimalPlacesAllowed;
            set
            {
                m_decimalPlacesAllowed = value;
                m_controller.OnValueChanged(m_value);
            }
        }

        /// <summary>What happens to out-of-range text on commit: shown as an error (the default), or snapped to the bound</summary>
        public eOutOfBoundsResponse OutOfBoundsResponse
        {
            get => m_outOfBoundsResponse;
            set
            {
                m_outOfBoundsResponse = value;
                m_controller.RefreshErrorState();
            }
        }

        /// <summary>The step for a plain nudge</summary>
        public double Nudge { get; set; } = 1.0;

        /// <summary>The step for a nudge with Control held</summary>
        public double BigNudge { get; set; } = 5.0;

        /// <summary>The step for a nudge with Shift held. On an integer value it rounds away from zero, so it is never a step of 0.</summary>
        public double SmallNudge { get; set; } = 0.5;

        /// <summary>
        /// Shows the value without letting it be typed or nudged, in the editor's disabled look: the disabled surface, a plain
        /// border with no hover or focus change, and the number and # dimmed. The text can still be selected and copied, which
        /// it can't be in an editor that isn't Sensitive.
        /// </summary>
        public bool IsReadOnly
        {
            get => m_isReadOnly;
            set
            {
                m_isReadOnly = value;
                m_text.SetEditable(!value);
                m_increaseButton.SetSensitive(!value);
                m_decreaseButton.SetSensitive(!value);
                this.ShowWhetherEditable();
            }
        }

        /// <summary>The out-of-range message showing now, or null</summary>
        public string ErrorMessage => m_errorMessage;

        /// <summary>
        /// Text shown in front of the frame, the way a field's header reads, and what a screen reader calls the number; null or
        /// empty, the default, shows none and gives the frame the whole width
        /// </summary>
        public string Label
        {
            get => m_label;
            set
            {
                m_label = String.IsNullOrEmpty(value) ? null : value;
                m_text.SetAccessibleName(m_label);
                this.QueueResize();
            }
        }

        /// <summary>Where the number sits in the field, as GTK's editables say it: 0, the default, is its start and 1 its end</summary>
        public float TextAlignment
        {
            get => ((Gtk.Editable)m_text).GetAlignment();
            set => ((Gtk.Editable)m_text).SetAlignment(value);
        }

        /// <summary>The text field inside, for anything not passed through here</summary>
        public Gtk.Text TextField => m_text;

        internal NumericEditorNudgeButton IncreaseButton => m_increaseButton;
        internal NumericEditorNudgeButton DecreaseButton => m_decreaseButton;

        private bool LooksDisabled => m_isReadOnly || !this.IsSensitive();

        /// <summary>Where the frame starts, after the label</summary>
        private int FrameStart
        {
            get
            {
                const int kLabelSpacing = 6;
                if (m_label == null)
                {
                    return 0;
                }

                using (Pango.Layout layout = this.CreatePangoLayout(m_label))
                {
                    layout.GetPixelSize(out int width, out _);
                    return width + kLabelSpacing;
                }
            }
        }

        // ===========[ INumericEditorHost Implementations ]====================
        object INumericEditorSettings.Minimum => NumericEditorController.ToMinimumBound(m_minimum);
        object INumericEditorSettings.Maximum => NumericEditorController.ToMaximumBound(m_maximum);

        void INumericEditorHost.ShowText (string text)
        {
            text = text ?? String.Empty;
            if (m_text.GetText() == text)
            {
                return;
            }

            // New text puts GTK's caret at the start, so it goes back to where it was, or to the end of a shorter text
            int caret = m_text.GetPosition();
            m_text.SetText(text);
            m_text.SetPosition(Math.Min(caret, text.Length));
        }

        void INumericEditorHost.ShowValue (object value)
        {
            if (!Equals(m_value, value))
            {
                m_value = value;
                this.ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        void INumericEditorHost.ShowError (string errorMessage)
        {
            if (!String.Equals(m_errorMessage, errorMessage, StringComparison.Ordinal))
            {
                m_errorMessage = errorMessage;
                this.SetTooltipText(errorMessage);
                m_text.SetAccessibleDescription(errorMessage);

                // The warning sign takes its room from the number's, so nothing outside the editor moves
                this.QueueAllocate();
                this.QueueDraw();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            const double kAcrossWell = (2.0 * kWellInset) + kWellShadowThickness + (2.0 * kTextPaddingX);
            const double kDownWell = (2.0 * kWellInset) + kWellShadowThickness + (2.0 * kTextPaddingY);

            // The buttons take what they are given, and GTK wants every child asked
            m_increaseButton.Measure(orientation, -1, out _, out _, out _, out _);
            m_decreaseButton.Measure(orientation, -1, out _, out _, out _, out _);
            m_text.Measure(orientation, -1, out int textMinimum, out int textNatural, out _, out _);
            if (orientation == Gtk.Orientation.Vertical)
            {
                minimum = Math.Max(kMinimumHeight, (int)Math.Ceiling(textMinimum + kDownWell + (2.0 * kBorderThickness)));
                natural = Math.Max(minimum, (int)Math.Ceiling(textNatural + kDownWell + (2.0 * kBorderThickness)));
                return;
            }

            // Always with room for the warning sign at the least, so showing it never squeezes the number out
            int around = this.FrameStart + kStepColumnWidth + (int)Math.Ceiling(kAcrossWell + (2.0 * kBorderThickness));
            minimum = around + textMinimum + (int)Math.Ceiling(kWarningSize + (2.0 * kWarningSpacing));
            natural = Math.Max(minimum, around + textNatural);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            Box well = this.FindWell(width, height);
            double textStart = well.X + kWellShadowThickness + kTextPaddingX;
            double textTop = well.Y + kWellShadowThickness;
            PlaceChild(m_text, textStart, textTop, well.X + well.Width - kTextPaddingX - textStart, well.Y + well.Height - textTop);

            // Inside the frame's border, so a pressed button fills up to the outline and not over it
            double columnStart = width - kBorderThickness - kStepColumnWidth;
            double middle = Math.Round(height / 2.0);
            PlaceChild(m_increaseButton, columnStart, kBorderThickness, kStepColumnWidth, middle - kBorderThickness);
            PlaceChild(m_decreaseButton, columnStart, middle, kStepColumnWidth, height - kBorderThickness - middle);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int height = this.GetHeight();
            int frameStart = this.FrameStart;
            int frameWidth = this.GetWidth() - frameStart;
            bool looksDisabled = this.LooksDisabled;

            // 1. The label
            if (m_label != null)
            {
                using (Pango.Layout label = this.CreatePangoLayout(m_label))
                {
                    label.GetPixelSize(out _, out int labelHeight);
                    snapshot.AppendText(label, 0.0, (height - labelHeight) / 2.0, ThemedColors.Get(looksDisabled ? MobileLook.NumericEditor.ReadOnlyText : MobileLook.NumericEditor.Label));
                }
            }

            // 2. The frame's surface and everything on it, cut to its rounded corners
            using (Graphene.Rect frame = SnapshotXT.MakeRect(frameStart, 0.0, frameWidth, height))
            {
                var rounded = new Gsk.RoundedRect();
                rounded.InitFromRect(frame, (float)kCornerRadius);
                snapshot.PushRoundedClip(rounded);
            }

            snapshot.AppendThemedBox(looksDisabled ? MobileLook.NumericEditor.FrameSurfaceDisabled : MobileLook.NumericEditor.FrameSurface, frameStart, 0.0, frameWidth, height);
            Box well = this.FindWell(this.GetWidth(), height);
            snapshot.AppendInsetWell(MobileLook.NumericEditor.WellSurface, well.X, well.Y, well.Width, well.Height);
            this.DrawStepMark(snapshot, looksDisabled);
            if (m_errorMessage != null)
            {
                double start = this.GetWidth() - kBorderThickness - kStepColumnWidth - kWarningSpacing - kWarningSize;
                snapshot.AppendWarningSign(start, (height - kWarningSize) / 2.0, kWarningSize, ThemedColors.Get(MobileLook.NumericEditor.FrameBorderError));
            }

            this.SnapshotChild(m_text, snapshot);
            this.SnapshotChild(m_increaseButton, snapshot);
            this.SnapshotChild(m_decreaseButton, snapshot);
            snapshot.Pop();

            // 3. The border, by the rule every stack shares: an error first, then read-only, the pointer, and focus
            string borderKey = MobileLook.NumericEditor.FrameBorderFor(looksDisabled, m_errorMessage != null, m_isPointerOverFrame, m_isFocused);
            using (Graphene.Point frameCorner = SnapshotXT.MakePoint(frameStart, 0.0))
            {
                snapshot.Save();
                snapshot.Translate(frameCorner);
                snapshot.AppendRoundedSurface(frameWidth, height, kCornerRadius, default, ThemedColors.Get(borderKey), kBorderThickness);
                snapshot.Restore();
            }
        }

        // ===========[ Helper Methods ]========================================
        // What typing, the end of an edit, and a nudge come to. An editor whose number goes by rules of its own, as the hour of a clock does,
        //  has its say here.
        private protected virtual void TakeEditedText (string text) => m_controller.OnTextEdited(text);
        private protected virtual void CommitText () => m_controller.Commit();
        private protected virtual void NudgeBy (bool isPositive, double amount) => m_controller.Nudge(isPositive, amount);

        // The buttons repeat, so they go by the modifiers held now rather than when they were pressed
        private void NudgeFromButton (bool isPositive)
        {
            this.NudgeFromInput(isPositive, this.GetDisplay().GetDefaultSeat()?.GetKeyboard()?.GetModifierState() ?? default);
        }

        private void NudgeFromInput (bool isPositive, Gdk.ModifierType modifiers)
        {
            bool isBig = (modifiers & Gdk.ModifierType.ControlMask) != 0;
            bool isSmall = (modifiers & Gdk.ModifierType.ShiftMask) != 0;
            this.NudgeBy(isPositive, NumericEditorController.PickNudgeAmount(isBig, isSmall, this.Nudge, this.BigNudge, this.SmallNudge));
        }

        private void SetFocused (bool isFocused)
        {
            m_isFocused = isFocused;
            this.QueueDraw();
        }

        private void SetPointerOverFrame (bool isPointerOver)
        {
            if (m_isPointerOverFrame != isPointerOver)
            {
                m_isPointerOverFrame = isPointerOver;
                this.QueueDraw();
            }
        }

        private void ShowWhetherEditable ()
        {
            if (this.LooksDisabled)
            {
                m_text.AddCssClass(kDimClass);
            }
            else
            {
                m_text.RemoveCssClass(kDimClass);
            }

            this.QueueDraw();
        }

        // The well runs from the frame's start to the step column, or to the warning sign while that shows
        private Box FindWell (int width, int height)
        {
            double inset = kBorderThickness + kWellInset;
            double start = this.FrameStart + inset;
            double warning = (m_errorMessage == null) ? 0.0 : kWarningSize + (2.0 * kWarningSpacing) - kWellInset;
            double end = width - kBorderThickness - kStepColumnWidth - kWellInset - warning;
            return new Box(start, inset, Math.Max(0.0, end - start), Math.Max(0.0, height - (2.0 * inset)));
        }

        private void DrawStepMark (Gtk.Snapshot snapshot, bool looksDisabled)
        {
            const double kMarkInset = 6.0;

            var area = new Box(
                this.GetWidth() - kBorderThickness - kStepColumnWidth + kMarkInset,
                kBorderThickness + kMarkInset,
                kStepColumnWidth - (2.0 * kMarkInset),
                this.GetHeight() - (2.0 * (kBorderThickness + kMarkInset))
            );
            snapshot.AppendFittedShape(kMarkPath, area.X, area.Y, area.Width, area.Height, ThemedColors.Get(looksDisabled ? MobileLook.NumericEditor.ReadOnlyText : MobileLook.NumericEditor.StepGlyph));
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A place in the editor, in pixels from its top left corner</summary>
        private readonly record struct Box (double X, double Y, double Width, double Height);
    }
}
