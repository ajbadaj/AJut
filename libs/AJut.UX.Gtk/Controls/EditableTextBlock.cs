namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Theming;

    // ===========[ EditableTextBlock ]==========================================
    // Text that reads as a label until it is double-clicked, then turns into a text field to edit it
    // in place: the GTK version of WPF's EditableTextBlock. EditTextInstigatorAction picks what
    // starts an edit, as on WPF: a double click (the default), the pointer coming over the text, or
    // only code through IsEditing. A click focuses the control, and with it focused Return starts an
    // edit too, as WPF's does.
    //
    // The edit rules are AJut.UX's EditableTextState, which every stack's EditableTextBlock but WPF's
    // shares, and they are WPF's: Text follows every keystroke, Return keeps it, and Escape puts back
    // what was there before. A canceled edit is kept, and the next edit picks it up. An edit that ends
    // any other way (Tab or a click moving the keyboard on, the control no longer showing or leaving
    // its window, or being disabled or made read only) is kept or canceled by LostFocusEditClose. A
    // click on empty space ends nothing, and neither does the window going inactive, as in any GTK
    // entry. An edit the pointer started ends when the pointer leaves, unless the field has been
    // clicked into by then.
    //
    // A canceled edit belongs to the text it was canceled on. Text set from code is taken for a new
    // item's, as when a list reuses its rows, so it leaves no canceled edit behind for that item to
    // start from, even when the two items have the same text.
    //
    // An edit goes on when the control is bound to another item under it, and a cancel then puts back
    // that item's text. Only a binding can say so. Any other text set during an edit may be the same
    // item's, written another way by its source, so a cancel still puts back what was there before
    // the edit. To show another item without a binding, end the edit first. A new object made for the
    // same item counts as another item, so a cancel then keeps what was typed until it was bound.
    //
    // A read only EditableTextBlock never edits, and its text can still be selected and copied. With
    // no text the label shows NoTextSetMessage, faded and italic, and an edit that starts empty shows
    // it as the field's placeholder. While editing, the control is a text box well, outlined in the
    // focused text box border, with the field laid where the label was, so the text does not move as
    // an edit starts.
    //
    // The label and the field are GTK's own, so selecting, copying, undo, and input methods are too.
    // They take the AJut palette through the "ajut-editable" rules in StockWidgetTheme. Everything put
    // on them goes through WeakRelay, or the control would never be collected.
    /// <summary>
    /// Text that shows as a label and is edited in place, once it is double-clicked or however <see cref="EditTextInstigatorAction"/>
    /// says. Return keeps an edit, and Escape puts back what was there.
    /// </summary>
    [GObject.Subclass<CustomWidget>]
    public partial class EditableTextBlock : CustomWidget
    {
        private const string kDefaultNoTextSetMessage = "No text set";
        private const string kEditHelp = "Press Return to edit the text";
        private const string kStyleClass = "ajut-editable";
        private const int kInsetAcross = (int)MobileLook.EditableTextBlock.ContentHorizontalInset;
        private const int kInsetDown = (int)MobileLook.EditableTextBlock.ContentVerticalInset;

        private readonly Gtk.Label m_label = Gtk.Label.New(null);
        private readonly Gtk.Text m_field = Gtk.Text.New();

        private EditableTextState m_state = new EditableTextState();
        private FieldLeaveWatch m_fieldLeaveWatch;
        private Pango.FontDescription m_font;
        private bool m_isReadOnly;
        private bool m_isClosing;
        private bool m_isTextWrapping;
        private bool m_isEditFromPointer;
        private bool m_isShowingText;
        private bool m_isComposing;
        private bool m_shouldFocusOnceShown;
        private WeakReference<object> m_itemSource;
        private string m_itemProperty;
        private string m_noTextSetMessage = kDefaultNoTextSetMessage;
        private eEditTextInstigator m_editTextInstigatorAction = eEditTextInstigator.DoubleClick;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes one with no text, edited by a double click</summary>
        public static EditableTextBlock New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // 1. The label
            m_label.AddCssClass(kStyleClass);
            m_label.SetXalign(0.0f);
            m_label.SetParent(this);

            // 2. The field, which has no frame of its own and sits in the well this draws
            m_field.AddCssClass(kStyleClass);
            m_field.SetVisible(false);
            m_field.OnChanged += WeakRelay.For<EditableTextBlock, Gtk.Editable>(this, OnFieldChanged);
            m_field.OnPreeditChanged += WeakRelay.For<EditableTextBlock, Gtk.Text, Gtk.Text.PreeditChangedSignalArgs>(this, OnFieldComposing);

            m_fieldLeaveWatch = new FieldLeaveWatch(m_field, this.OnFieldLeft);

            // Ahead of the text. Return is watched for here because, with GirCore 0.8.1, a handler on Gtk.Text's own activate signal has GTK
            //  report a misuse (g_value_type_compatible) at each Return.
            Gtk.EventControllerKey fieldKeys = Gtk.EventControllerKey.New();
            fieldKeys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            fieldKeys.OnKeyPressed += WeakRelay.For<EditableTextBlock, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnFieldKeyPressed);
            m_field.AddController(fieldKeys);
            m_field.SetParent(this);

            // 3. What starts an edit
            Gtk.GestureClick click = Gtk.GestureClick.New();
            click.OnPressed += WeakRelay.For<EditableTextBlock, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPressed);
            this.AddController(click);

            Gtk.EventControllerMotion motion = Gtk.EventControllerMotion.New();
            motion.OnEnter += WeakRelay.For<EditableTextBlock, Gtk.EventControllerMotion, Gtk.EventControllerMotion.EnterSignalArgs>(this, OnPointerEntered);
            motion.OnLeave += WeakRelay.For<EditableTextBlock, Gtk.EventControllerMotion>(this, OnPointerLeft);
            this.AddController(motion);

            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.OnKeyPressed += WeakRelay.For<EditableTextBlock, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnKeyPressed);
            this.AddController(keys);

            // 4. What ends one, and what shows it is focused. A group, since the field inside is read on its own while editing.
            this.AccessibleRole = Gtk.AccessibleRole.Group;
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
            this.OnMap += this.OnOwnMap;
            this.OnUnrealize += this.OnOwnUnrealize;

            this.ApplyWrapping();
            this.RefreshLabel();
            this.RefreshWaysIn();
        }

        // ===========[ Events ]================================================
        /// <summary>Raised whenever <see cref="Text"/> changes: on every keystroke while editing, on a cancel, and from code</summary>
        public event EventHandler<EventArgs<string>> TextChanged;

        /// <summary>Raised when an edit starts or ends</summary>
        public event EventHandler IsEditingChanged;

        private static void OnFieldChanged (EditableTextBlock self, Gtk.Editable field)
        {
            if (self.m_state.IsEditing && !self.m_isShowingText)
            {
                self.m_state.Text = self.m_field.GetText();
                self.RaiseTextChanged();
            }
        }

        // An input method shows what it is composing in the field before any of it is the text
        private static void OnFieldComposing (EditableTextBlock self, Gtk.Text field, Gtk.Text.PreeditChangedSignalArgs e) => self.m_isComposing = !String.IsNullOrEmpty(e.Preedit);

        private void OnFieldLeft () => this.CloseEdit(this.LostFocusEditClose);

        // Return and Escape are the input method's own while it is composing, to take or drop what it has
        private static bool OnFieldKeyPressed (EditableTextBlock self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            if (self.m_isComposing)
            {
                return false;
            }

            if (IsReturn(e.Keyval))
            {
                self.CloseEdit(eEditTextCloseAction.Apply);
                return true;
            }

            if (e.Keyval == Gdk.Constants.KEY_Escape)
            {
                self.CloseEdit(eEditTextCloseAction.Cancel);
                return true;
            }

            return false;
        }

        // The field's own clicks come through here too, on their way up. A single click is left to go on, so a row this is in is still
        //  selected by it.
        private static void OnPressed (EditableTextBlock self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            const int kDoubleClick = 2;

            if (self.m_state.IsEditing || !self.CanStartEditFromUser())
            {
                return;
            }

            if ((e.NPress == kDoubleClick) && (self.m_editTextInstigatorAction == eEditTextInstigator.DoubleClick))
            {
                click.SetState(Gtk.EventSequenceState.Claimed);
                self.BeginEdit(isFromPointer: false);
                return;
            }

            // A click focuses the control, so Return can start an edit from the keyboard
            self.GrabFocus();
        }

        // The pointer starts an edit without taking the keyboard from wherever it is: the field shows, and a click into it is what focuses it
        private static void OnPointerEntered (EditableTextBlock self, Gtk.EventControllerMotion motion, Gtk.EventControllerMotion.EnterSignalArgs e)
        {
            if ((self.m_editTextInstigatorAction == eEditTextInstigator.MouseOver) && self.CanStartEditFromUser())
            {
                self.BeginEdit(isFromPointer: true);
            }
        }

        private static void OnPointerLeft (EditableTextBlock self, Gtk.EventControllerMotion motion)
        {
            if (self.m_isEditFromPointer && !self.IsFieldFocused())
            {
                self.CloseEdit(eEditTextCloseAction.Apply);
            }
        }

        private static bool OnKeyPressed (EditableTextBlock self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            if (!IsReturn(e.Keyval) || self.m_state.IsEditing || !self.CanStartEditFromUser())
            {
                return false;
            }

            self.BeginEdit(isFromPointer: false);
            return true;
        }

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            if (!this.IsSensitive())
            {
                this.CloseEdit(this.LostFocusEditClose);
            }

            this.QueueDraw();
        }

        // An edit started before the control showed takes the keyboard once it does
        private void OnOwnMap (Gtk.Widget sender, EventArgs e)
        {
            if (m_shouldFocusOnceShown)
            {
                m_shouldFocusOnceShown = false;
                this.FocusField();
            }
        }

        // The keyboard is let go of, rather than taken back from the field as when an edit ends in place: a window that has it on a
        //  control on its way out holds the control for good
        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e)
        {
            if (this.IsFieldFocused())
            {
                this.GetRoot().SetFocus(null);
            }

            this.CloseEdit(this.LostFocusEditClose);
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The text. While editing it follows every keystroke, as WPF's does. Set from code while not editing, it is a new item's text, and
        /// an edit canceled before is not offered again. Set while editing, it shows in the field, and a cancel still puts back the text from
        /// before the edit.
        /// </summary>
        public string Text
        {
            get => m_state.Text;
            set
            {
                this.ForgetCanceledEdit();
                if (m_state.Text == value)
                {
                    return;
                }

                m_state.Text = value;
                if (m_state.IsEditing)
                {
                    this.ShowFieldText(value);
                }

                this.RefreshLabel();
                this.RaiseTextChanged();
            }
        }

        /// <summary>
        /// Whether the text is being edited. Setting it starts an edit (with the field focused, once it shows) or keeps
        /// the one going; clearing it keeps the edit. Starting is refused while <see cref="IsReadOnly"/> or disabled.
        /// </summary>
        public bool IsEditing
        {
            get => m_state.IsEditing;
            set
            {
                if (value)
                {
                    this.BeginEdit(isFromPointer: false);
                }
                else
                {
                    this.CloseEdit(eEditTextCloseAction.Apply);
                }
            }
        }

        /// <summary>Whether <see cref="Text"/> is null or empty</summary>
        public bool IsEmpty => m_state.IsEmpty;

        /// <summary>The text as it was when the current edit started, which a cancel puts back</summary>
        public string PreviousText => m_state.PreviousText;

        /// <summary>The text of the last canceled edit, which the next edit starts from; null once an edit is kept, or <see cref="Text"/> is set</summary>
        public string EditText => m_state.EditText;

        /// <summary>Whether the current edit started with no text</summary>
        public bool StartedEditingEmpty => m_state.StartedEditingEmpty;

        /// <summary>
        /// Whether editing is refused. The text can still be selected and copied. Turning it on during an edit ends the
        /// edit as losing focus would.
        /// </summary>
        public bool IsReadOnly
        {
            get => m_isReadOnly;
            set
            {
                m_isReadOnly = value;
                if (value)
                {
                    this.CloseEdit(this.LostFocusEditClose);
                }

                this.RefreshWaysIn();
            }
        }

        /// <summary>What the label shows with no text, faded and italic. "No text set" by default, as on WPF.</summary>
        public string NoTextSetMessage
        {
            get => m_noTextSetMessage;
            set
            {
                m_noTextSetMessage = value ?? String.Empty;
                this.RefreshLabel();
                this.RefreshPlaceholder();
            }
        }

        /// <summary>
        /// What starts an edit: a double click by default, the pointer coming over the text, or only code. The property is
        /// spelled as AppKit's and the phones' are; WPF's is EditTextInstagatorAction.
        /// </summary>
        public eEditTextInstigator EditTextInstigatorAction
        {
            get => m_editTextInstigatorAction;
            set
            {
                m_editTextInstigatorAction = value;
                this.RefreshWaysIn();
            }
        }

        /// <summary>Where the caret goes as an edit starts. All the text is selected by default.</summary>
        public eEditTextInitializationBehavior EditTextInitializationBehavior { get; set; } = eEditTextInitializationBehavior.SelectAll;

        /// <summary>
        /// Whether an edit that ends any way but Return or Escape is kept or canceled: Tab or a click moving the focus on,
        /// the control no longer showing or leaving its window, or it being disabled or made read only. Kept by default.
        /// </summary>
        public eEditTextCloseAction LostFocusEditClose { get; set; } = eEditTextCloseAction.Apply;

        /// <summary>
        /// Whether the label wraps its text onto more lines, as WPF's TextBlockTextWrapping does. Off by default: one line,
        /// cut short with an ellipsis, as WPF's TextBlockTextTrimming would.
        /// </summary>
        public bool IsTextWrapping
        {
            get => m_isTextWrapping;
            set
            {
                m_isTextWrapping = value;
                this.ApplyWrapping();
            }
        }

        /// <summary>
        /// The font of the label and the field alike, or null, the default, for the font of the UI around the control. The empty message
        /// is its italic. Anything a description leaves out comes from the UI too.
        /// </summary>
        public Pango.FontDescription Font
        {
            get => m_font;
            set
            {
                m_font = value;
                SetTextAttributes(m_field.SetAttributes, this.DescribeFont());
                this.RefreshLabel();
                this.RefreshPlaceholder();
            }
        }

        internal Gtk.Label Label => m_label;
        internal Gtk.Text Field => m_field;

        // ===========[ Public Interface Methods ]==============================
        protected override Gtk.SizeRequestMode OnGetRequestMode () => m_isTextWrapping ? Gtk.SizeRequestMode.HeightForWidth : Gtk.SizeRequestMode.ConstantSize;

        // The label decides the size, during an edit too, so neither starting one nor typing moves anything around the control
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // GTK wants every child asked
            m_field.Measure(orientation, -1, out _, out _, out _, out _);

            bool isWidth = orientation == Gtk.Orientation.Horizontal;
            int labelForSize = (isWidth || (forSize < 0)) ? -1 : this.FitLabelWidth(forSize);
            m_label.Measure(orientation, labelForSize, out minimum, out natural, out _, out _);

            int around = 2 * (isWidth ? kInsetAcross : kInsetDown);
            minimum += around;
            natural += around;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            int contentWidth = this.FitLabelWidth(width);
            m_label.Measure(Gtk.Orientation.Vertical, contentWidth, out int labelMinimum, out _, out _, out _);
            int labelHeight = Math.Max(labelMinimum, height - (2 * kInsetDown));
            PlaceChild(m_label, kInsetAcross, (height - labelHeight) / 2.0, contentWidth, labelHeight);

            if (m_field.ShouldLayout())
            {
                m_field.Measure(Gtk.Orientation.Vertical, -1, out int fieldHeight, out _, out _, out _);
                PlaceChild(m_field, kInsetAcross, (height - fieldHeight) / 2.0, contentWidth, fieldHeight);
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kWellBorderThickness = 1.0;

            int width = this.GetWidth();
            int height = this.GetHeight();
            if (m_state.IsEditing)
            {
                snapshot.AppendRoundedSurface(
                    width,
                    height,
                    MobileLook.EditableTextBlock.FieldCornerRadius,
                    ThemedColors.Get(ThemedColorKeys.EditableTextBlock_FieldBackground),
                    ThemedColors.Get(ThemedColorKeys.EditableTextBlock_FieldBorder),
                    kWellBorderThickness
                );
            }

            this.SnapshotChild(m_label, snapshot);
            this.SnapshotChild(m_field, snapshot);
            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(width, height);
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// Says that the text shown is <paramref name="source"/>'s <paramref name="propertyName"/>. When that is another item than the last one,
        /// an edit going on goes back to this text, and not to the last item's.
        /// </summary>
        internal void NoteItem (object source, string propertyName)
        {
            bool isSameItem = (m_itemSource != null)
                && m_itemSource.TryGetTarget(out object lastSource)
                && ReferenceEquals(lastSource, source)
                && (m_itemProperty == propertyName);
            if (isSameItem)
            {
                return;
            }

            // Weak, or a control that is kept would keep the last item it showed
            m_itemSource = new WeakReference<object>(source);
            m_itemProperty = propertyName;
            if (m_state.IsEditing)
            {
                m_state = new EditableTextState { Text = m_state.Text };
                m_state.TryBeginEdit(isReadOnly: false);
                this.RefreshPlaceholder();
            }
        }

        /// <summary>Has the next edit start from <see cref="Text"/>, not from what was typed in the last canceled one. An edit going on stays.</summary>
        internal void ForgetCanceledEdit ()
        {
            if (!m_state.IsEditing && (m_state.EditText != null))
            {
                m_state = new EditableTextState { Text = m_state.Text };
            }
        }

        private static bool IsReturn (uint key) => key is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter or Gdk.Constants.KEY_ISO_Enter;

        private bool CanStartEditFromUser () => this.IsSensitive() && !m_isReadOnly && (m_editTextInstigatorAction != eEditTextInstigator.Manually);

        private bool IsFieldFocused () => FieldLeaveWatch.IsFocusOfItsWindow(m_field);

        private void BeginEdit (bool isFromPointer)
        {
            if (!this.IsSensitive() || !m_state.TryBeginEdit(m_isReadOnly))
            {
                return;
            }

            // The field shows the edit's text, which is a canceled edit's when there is one
            m_isEditFromPointer = isFromPointer;
            m_isComposing = false;
            string textBefore = m_state.PreviousText;
            this.ShowFieldText(m_state.Text);
            this.RefreshPlaceholder();
            this.ShowField(true);
            if (!isFromPointer)
            {
                this.FocusField();
            }

            if (m_state.Text != textBefore)
            {
                this.RaiseTextChanged();
            }

            this.IsEditingChanged?.Invoke(this, EventArgs.Empty);
        }

        // Ends an edit, if one is going on. Taking the keyboard from the field comes back here, so the end is guarded against running
        //  twice. An edit ending because the keyboard already went somewhere else leaves it where it went.
        private void CloseEdit (eEditTextCloseAction action)
        {
            if (m_isClosing || !m_state.IsEditing)
            {
                return;
            }

            m_isClosing = true;
            try
            {
                string textBefore = m_state.Text;
                m_state.Close(action);
                m_isEditFromPointer = false;
                m_shouldFocusOnceShown = false;
                this.RefreshWaysIn();

                // Back to the control, so Return starts another edit, or to nothing when the control won't take it or no longer shows. A
                //  widget hidden with the keyboard in it has GTK pick where the keyboard goes.
                if (this.IsFieldFocused() && !(this.GetMapped() && this.CanStartEditFromUser() && this.GrabFocus()))
                {
                    this.GetRoot().SetFocus(null);
                }

                this.RefreshLabel();
                this.ShowField(false);
                if (m_state.Text != textBefore)
                {
                    this.RaiseTextChanged();
                }

                this.IsEditingChanged?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                m_isClosing = false;
            }
        }

        // The label gives way without being hidden outright, since a hidden widget has no size and this one's is the control's. The pointer is
        //  often still where the click that started the edit was, and the next click there has to find the field.
        private void ShowField (bool isShown)
        {
            m_label.SetChildVisible(!isShown);
            m_field.SetVisible(isShown);
            this.RefreshWaysIn();
            this.AimPointerAgain();
            this.QueueDraw();
        }

        private void FocusField ()
        {
            if (!this.GetMapped())
            {
                m_shouldFocusOnceShown = true;
                return;
            }

            // Not GrabFocus, which selects all of it or not by a setting of the desktop's
            m_field.GrabFocusWithoutSelecting();
            m_field.SetPosition(-1);
            if (this.EditTextInitializationBehavior == eEditTextInitializationBehavior.SelectAll)
            {
                m_field.SelectRegion(0, -1);
            }
        }

        // New text loses the caret, so only a difference is written: a keystroke's own is already there, and a different one set while
        //  handling it still gets in
        private void ShowFieldText (string text)
        {
            text = text ?? String.Empty;
            if (m_field.GetText() == text)
            {
                return;
            }

            int caret = m_field.GetPosition();
            m_isShowingText = true;
            m_field.SetText(text);
            m_isShowingText = false;
            m_field.SetPosition(Math.Min(caret, (int)m_field.GetTextLength()));
        }

        private int FitLabelWidth (int width)
        {
            m_label.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out _, out _, out _);
            return Math.Max(minimum, width - (2 * kInsetAcross));
        }

        private void ApplyWrapping ()
        {
            m_label.SetWrap(m_isTextWrapping);
            m_label.SetSingleLineMode(!m_isTextWrapping);
            m_label.SetEllipsize(m_isTextWrapping ? Pango.EllipsizeMode.None : Pango.EllipsizeMode.End);
            this.QueueResize();
        }

        // What the mouse, the keyboard, and a screen reader find. A read only label can have its text selected, so it takes its own clicks.
        private void RefreshWaysIn ()
        {
            bool canStart = !m_isReadOnly && (m_editTextInstigatorAction != eEditTextInstigator.Manually);
            m_label.SetSelectable(m_isReadOnly);
            m_label.SetCanTarget(m_isReadOnly);
            this.SetFocusable(canStart && !m_state.IsEditing);
            this.SetAccessibleDescription(canStart ? kEditHelp : null);
        }

        private void RefreshLabel ()
        {
            bool isEmpty = m_state.IsEmpty;
            string shown = isEmpty ? m_noTextSetMessage : m_state.Text;
            m_label.SetText(shown);
            m_label.SetOpacity(isEmpty ? MobileLook.EditableTextBlock.EmptyMessageOpacity : 1.0);
            SetTextAttributes(m_label.SetAttributes, isEmpty ? this.DescribeItalicFont() : this.DescribeFont());
            this.SetAccessibleName(shown);
        }

        // The empty message behind an edit that started empty, as WPF shows it. GTK shows a placeholder on a label of its own inside the field,
        //  and gives no way to style it but the label itself.
        private void RefreshPlaceholder ()
        {
            bool isShown = m_state.IsEditing && m_state.StartedEditingEmpty;
            m_field.SetPlaceholderText(isShown ? m_noTextSetMessage : null);
            for (Gtk.Widget child = m_field.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (child is Gtk.Label placeholder)
                {
                    placeholder.SetOpacity(MobileLook.EditableTextBlock.EditingEmptyMessageOpacity);
                    SetTextAttributes(placeholder.SetAttributes, this.DescribeItalicFont());
                }
            }
        }

        // Pango's own text form of a list of attributes, each for the whole text: https://docs.gtk.org/Pango/method.AttrList.to_string.html
        private string DescribeFont () => (m_font == null) ? String.Empty : $"0 -1 font-desc \"{m_font.ToString()}\"";

        private string DescribeItalicFont ()
        {
            var parts = new List<string>();
            if (m_font != null)
            {
                parts.Add(this.DescribeFont());
            }

            parts.Add("0 -1 style italic");
            return String.Join(", ", parts);
        }

        private static void SetTextAttributes (Action<Pango.AttrList> apply, string attributes)
        {
            using (Pango.AttrList list = (attributes.Length == 0) ? Pango.AttrList.New() : Pango.AttrList.FromString(attributes))
            {
                apply(list);
            }
        }

        private void RaiseTextChanged () => this.TextChanged?.Invoke(this, new EventArgs<string>(m_state.Text));
    }
}
