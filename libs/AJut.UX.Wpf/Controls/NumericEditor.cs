namespace AJut.UX.Controls
{
    using System;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Data;
    using System.Windows.Input;
    using System.Windows.Media;
    using System.Windows.Threading;
    using AJut;
    using AJut.TypeManagement;
    using DPUtils = DPUtils<NumericEditor>;

    [TemplatePart(Name = nameof(PART_TextArea), Type = typeof(TextBox))]
    public class NumericEditor : Control, IUserEditNotifier, INumericEditorSettings
    {
        // ===========[ INumericEditorSettings ]===================================
        int INumericEditorSettings.DecimalPlacesAllowed => this.DecimalPlacesAllowed;
        object INumericEditorSettings.Minimum => this.Minimum;
        object INumericEditorSettings.Maximum => this.Maximum;
        eOutOfBoundsResponse INumericEditorSettings.OutOfBoundsResponse => this.OutOfBoundsResponse;
        private TextBox PART_TextArea;
        private bool m_blockValueChangeReentrancy;
        private object m_textEditPreviousData = null;
        private bool m_isApplyingLimit;
        private DispatcherOperation m_pendingCapWrite;

        // The text the current Value arrived as (a XAML literal), or null when it arrived as a number. Every Value set,
        //  an edit or a nudge included, passes through OnCoerceValue, which keeps this current. An enforced type set
        //  after the text parses this text again, see OnEnforceNumericTypeChanged.
        private string m_valueText;

        // ===========================[ Construction ]============================================
        public NumericEditor ()
        {
            this.DisplayValue = new NumericEditorViewModel(this, 0f);
            this.CommandBindings.Add(new CommandBinding(NudgeIncreaseCommand, _OnNudgeIncreaseExecuted, _OnCanNudgeLarger));
            this.CommandBindings.Add(new CommandBinding(NudgeDecreaseCommand, _OnNudgeDecreaseExecuted, _OnCanNudgeSmaller));

            void _OnCanNudgeLarger (object sender, CanExecuteRoutedEventArgs e)
            {
                if (this.IsReadOnly)
                {
                    e.CanExecute = false;
                    return;
                }

                if (!this.DisplayValue?.IsAtMaximum ?? false)
                {
                    e.CanExecute = true;
                }
            }

            void _OnCanNudgeSmaller (object sender, CanExecuteRoutedEventArgs e)
            {
                if (this.IsReadOnly)
                {
                    e.CanExecute = false;
                    return;
                }

                if (!this.DisplayValue?.IsAtMinimum ?? false)
                {
                    e.CanExecute = true;
                }
            }

            void _OnNudgeIncreaseExecuted (object sender, RoutedEventArgs e)
            {
                this.NudgeIncrease(notifyOfUserEdit: true);
            }

            void _OnNudgeDecreaseExecuted (object sender, RoutedEventArgs e)
            {
                this.NudgeDecrease(notifyOfUserEdit: true);
            }
        }

        static NumericEditor ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(NumericEditor), new FrameworkPropertyMetadata(typeof(NumericEditor)));
        }

        public override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            if (this.PART_TextArea != null)
            {
                this.PART_TextArea.GotFocus -= _TextAreaGotFocus;
                this.PART_TextArea.LostFocus -= _TextAreaLostFocus;
                this.PART_TextArea.PreviewKeyDown -= _PreviewOnTextAreaKeyDown;
                this.PART_TextArea = null;
            }

            this.PART_TextArea = (TextBox)this.GetTemplateChild(nameof(PART_TextArea));
            this.PART_TextArea.PreviewKeyDown += _PreviewOnTextAreaKeyDown;
            this.PART_TextArea.GotFocus += _TextAreaGotFocus;
            this.PART_TextArea.LostFocus += _TextAreaLostFocus;

            void _PreviewOnTextAreaKeyDown (object _s, KeyEventArgs _e)
            {
                if (this.IsReadOnly)
                {
                    return;
                }

                if (_e.Key == Key.Return)
                {
                    if (this.PerformTextUpdate())
                    {
                        _e.Handled = true;
                    }
                }
                if (_e.Key == Key.Up)
                {
                    this.NudgeIncrease(notifyOfUserEdit: m_textEditPreviousData == null);
                    _e.Handled = true;
                }
                if (_e.Key == Key.Down)
                {
                    this.NudgeDecrease(notifyOfUserEdit: m_textEditPreviousData == null);
                    _e.Handled = true;
                }
            }

            void _TextAreaGotFocus (object sender, RoutedEventArgs e)
            {
                m_textEditPreviousData = this.Value;
            }

            void _TextAreaLostFocus (object _, RoutedEventArgs _e)
            {
                if (this.PerformTextUpdate())
                {
                    _e.Handled = true;
                }
            }
        }

        // ===========================[ Events ]============================================
        /// <summary>
        /// An event that signifies a user edit has completed - this is slightly different than bound or otherwise modified <see cref="Value"/> changes in that this
        /// event signifies: an edit initiation, a single or even several changes, and a completion have all occurred - not just a change. Changes made outside user edit
        /// similarly do not notify via this event.
        /// </summary>
        public event EventHandler<UserEditAppliedEventArgs> UserEditComplete;

        // ===========================[ Commands ]================================================
        public static RoutedCommand NudgeIncreaseCommand = new RoutedCommand(nameof(NudgeIncrease), typeof(NumericEditor));
        public static RoutedCommand NudgeDecreaseCommand = new RoutedCommand(nameof(NudgeDecrease), typeof(NumericEditor));

        // ===========================[ Dependency Properties ]===================================
        public static readonly DependencyProperty ValueProperty = DPUtils.RegisterFP(_ => _.Value, 0.0f, (d, e) => d.OnValueSet(e.NewValue), (d, e) => d.OnCoerceValue(e), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault);
        public object Value
        {
            get => (object)this.GetValue(ValueProperty);
            set => this.SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty IsReadOnlyProperty = DPUtils.Register(_ => _.IsReadOnly);
        public bool IsReadOnly
        {
            get => (bool)this.GetValue(IsReadOnlyProperty);
            set => this.SetValue(IsReadOnlyProperty, value);
        }

        public static readonly DependencyProperty OutOfBoundsResponseProperty = DPUtils.Register(_ => _.OutOfBoundsResponse, eOutOfBoundsResponse.ErrorAndToolTip, (d, e) => d.DisplayValue?.RefreshErrorDisplay());
        public eOutOfBoundsResponse OutOfBoundsResponse
        {
            get => (eOutOfBoundsResponse)this.GetValue(OutOfBoundsResponseProperty);
            set => this.SetValue(OutOfBoundsResponseProperty, value);
        }

        private static readonly DependencyPropertyKey DisplayValuePropertyKey = DPUtils.RegisterReadOnly(_ => _.DisplayValue, (d, e) => d.OnDisplayValueSet(e.OldValue, e.NewValue));
        public static readonly DependencyProperty DisplayValueProperty = DisplayValuePropertyKey.DependencyProperty;
        public NumericEditorViewModel DisplayValue
        {
            get => (NumericEditorViewModel)this.GetValue(DisplayValueProperty);
            protected set => this.SetValue(DisplayValuePropertyKey, value);
        }

        public static readonly DependencyProperty EnforceNumericTypeProperty = DPUtils.Register(_ => _.EnforceNumericType, (d, e) => d.OnEnforceNumericTypeChanged());
        public Type EnforceNumericType
        {
            get => (Type)this.GetValue(EnforceNumericTypeProperty);
            set => this.SetValue(EnforceNumericTypeProperty, value);
        }

        public static readonly DependencyProperty DecimalPlacesAllowedProperty = DPUtils.Register(_ => _.DecimalPlacesAllowed, -1, (d,e)=>d.DisplayValue?.TryCapTextToMaxDecimalPlaces());
        public int DecimalPlacesAllowed
        {
            get => (int)this.GetValue(DecimalPlacesAllowedProperty);
            set => this.SetValue(DecimalPlacesAllowedProperty, value);
        }

        public static readonly DependencyProperty MinimumProperty = DPUtils.RegisterFP(_ => _.Minimum, null, (d, e) => d.OnCapChanged(), (d, v) => d.OnCoerceBoundaryNumeric(v));
        public object Minimum
        {
            get => this.GetValue(MinimumProperty);
            set => this.SetValue(MinimumProperty, value);
        }

        public static readonly DependencyProperty MaximumProperty = DPUtils.RegisterFP(_ => _.Maximum, null, (d, e) => d.OnCapChanged(), (d,v)=> d.OnCoerceBoundaryNumeric(v));
        public object Maximum
        {
            get => this.GetValue(MaximumProperty);
            set => this.SetValue(MaximumProperty, value);
        }

        private object OnCoerceBoundaryNumeric (object valueAsObj)
        {
            // This is actually handled better elsewhere, ignore
            if (valueAsObj == null)
            {
                return null;
            }

            // If we haven't determined this yet, there's not a ton we can do - keep it as is for now and cast it after
            if (this.DisplayValue.ValueType == null)
            {
                return valueAsObj;
            }

            Type providedValueType = valueAsObj.GetType();

            // Are we parsing a string?
            if (providedValueType == typeof(string))
            {
                if (NumericConversion.TryParseString((string)valueAsObj, this.DisplayValue.ValueType, out object castedValue))
                {
                    return castedValue;
                }
            }

            // Are we parsing a numeric?
            if (NumericConversion.IsSupportedNumericType(providedValueType))
            {
                return NumericConversion.PerformSafeNumericCastToTarget(valueAsObj, providedValueType, out bool _, out bool _);
            }

            // Do fallback
            return null;
        }

        public static readonly DependencyProperty BigNudgeProperty = DPUtils.Register(_ => _.BigNudge, 5.0);
        public double BigNudge
        {
            get => (double)this.GetValue(BigNudgeProperty);
            set => this.SetValue(BigNudgeProperty, value);
        }

        public static readonly DependencyProperty NudgeProperty = DPUtils.Register(_ => _.Nudge, 1.0);
        public double Nudge
        {
            get => (double)this.GetValue(NudgeProperty);
            set => this.SetValue(NudgeProperty, value);
        }

        public static readonly DependencyProperty SmallNudgeProperty = DPUtils.Register(_ => _.SmallNudge, 0.5);
        public double SmallNudge
        {
            get => (double)this.GetValue(SmallNudgeProperty);
            set => this.SetValue(SmallNudgeProperty, value);
        }

        public static readonly DependencyProperty LabelContentProperty = DPUtils.Register(_ => _.LabelContent);
        public object LabelContent
        {
            get => (object)this.GetValue(LabelContentProperty);
            set => this.SetValue(LabelContentProperty, value);
        }

        public static readonly DependencyProperty LabelContentTemplateProperty = DPUtils.Register(_ => _.LabelContentTemplate);
        public DataTemplate LabelContentTemplate
        {
            get => (DataTemplate)this.GetValue(LabelContentTemplateProperty);
            set => this.SetValue(LabelContentTemplateProperty, value);
        }

        public static readonly DependencyProperty LabelForegroundProperty = DPUtils.Register(_ => _.LabelForeground);
        public Brush LabelForeground
        {
            get => (Brush)this.GetValue(LabelForegroundProperty);
            set => this.SetValue(LabelForegroundProperty, value);
        }

        public static readonly DependencyProperty LabelPaddingProperty = DPUtils.Register(_ => _.LabelPadding, new Thickness(0.0));
        public Thickness LabelPadding
        {
            get => (Thickness)this.GetValue(LabelPaddingProperty);
            set => this.SetValue(LabelPaddingProperty, value);
        }

        public static readonly DependencyProperty TextBoxPaddingProperty = DPUtils.Register(_ => _.TextBoxPadding, new Thickness(0.0));
        /// <summary>
        /// The padding inside the text box, around the number, as WinUI3's TextBoxPadding. Padding is the band of the
        /// editor's own background around the text box.
        /// </summary>
        public Thickness TextBoxPadding
        {
            get => (Thickness)this.GetValue(TextBoxPaddingProperty);
            set => this.SetValue(TextBoxPaddingProperty, value);
        }

        public static readonly DependencyProperty LabelButtonDockProperty = DPUtils.Register(_ => _.LabelButtonDock, Dock.Right);
        public Dock LabelButtonDock
        {
            get => (Dock)this.GetValue(LabelButtonDockProperty);
            set => this.SetValue(LabelButtonDockProperty, value);
        }

        public static readonly DependencyProperty NumberTextAlignmentProperty = DPUtils.Register(_ => _.NumberTextAlignment);
        public TextAlignment NumberTextAlignment
        {
            get => (TextAlignment)this.GetValue(NumberTextAlignmentProperty);
            set => this.SetValue(NumberTextAlignmentProperty, value);
        }

        public static readonly DependencyProperty IncreaseHoverHighlightProperty = DPUtils.Register(_ => _.IncreaseHoverHighlight, Brushes.Blue);
        public Brush IncreaseHoverHighlight
        {
            get => (Brush)this.GetValue(IncreaseHoverHighlightProperty);
            set => this.SetValue(IncreaseHoverHighlightProperty, value);
        }

        public static readonly DependencyProperty IncreasePressedHighlightProperty = DPUtils.Register(_ => _.IncreasePressedHighlight);
        public Brush IncreasePressedHighlight
        {
            get => (Brush)this.GetValue(IncreasePressedHighlightProperty);
            set => this.SetValue(IncreasePressedHighlightProperty, value);
        }

        public static readonly DependencyProperty DecreaseHoverHighlightProperty = DPUtils.Register(_ => _.DecreaseHoverHighlight);
        public Brush DecreaseHoverHighlight
        {
            get => (Brush)this.GetValue(DecreaseHoverHighlightProperty);
            set => this.SetValue(DecreaseHoverHighlightProperty, value);
        }

        public static readonly DependencyProperty DecreasePressedHighlightProperty = DPUtils.Register(_ => _.DecreasePressedHighlight);
        public Brush DecreasePressedHighlight
        {
            get => (Brush)this.GetValue(DecreasePressedHighlightProperty);
            set => this.SetValue(DecreasePressedHighlightProperty, value);
        }

        public static readonly DependencyProperty InsetShadowBrushProperty = DPUtils.Register(_ => _.InsetShadowBrush);
        /// <summary>
        /// The text area's inset edge along its top and left, the side in shadow
        /// </summary>
        public Brush InsetShadowBrush
        {
            get => (Brush)this.GetValue(InsetShadowBrushProperty);
            set => this.SetValue(InsetShadowBrushProperty, value);
        }

        [Obsolete("The text area's inset is its shadow edge alone now, as PathSelectionControl's is. InsetHighlightBrush has no effect and is removed in the next major version.")]
        public static readonly DependencyProperty InsetHighlightBrushProperty = DPUtils.Register(_ => _.InsetHighlightBrush);
        /// <summary>No longer has an effect: the text area's inset is its shadow edge alone, along its top and left</summary>
        [Obsolete("The text area's inset is its shadow edge alone now, as PathSelectionControl's is. InsetHighlightBrush has no effect and is removed in the next major version.")]
        public Brush InsetHighlightBrush
        {
            get => (Brush)this.GetValue(InsetHighlightBrushProperty);
            set => this.SetValue(InsetHighlightBrushProperty, value);
        }

        public static readonly DependencyProperty ErrorBrushProperty = DPUtils.Register(_ => _.ErrorBrush);
        public Brush ErrorBrush
        {
            get => (Brush)this.GetValue(ErrorBrushProperty);
            set => this.SetValue(ErrorBrushProperty, value);
        }

        // ===========================[ Interface Methods ]===================================
        /// <summary>
        /// Get the value in casted storage
        /// </summary>
        public T GetValue<T> () => (T)Convert.ChangeType(this.Value, typeof(T));

        /// <summary>
        /// Increase the value the nudge ammount
        /// </summary>
        /// <param name="includeKeyboardMods">Include the nudge modifiations for big nudge &amp; small nudge</param>
        /// <param name="notifyOfUserEdit">Notify that this nudge was a user edit (default = false)</param>
        public void NudgeIncrease (bool includeKeyboardMods = true, bool notifyOfUserEdit = false)
        {
            if (includeKeyboardMods && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                this.NudgeBy(this.BigNudge, notifyOfUserEdit);
            }
            else if (includeKeyboardMods && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                this.NudgeBy(this.SmallNudge, notifyOfUserEdit);
            }
            else
            {
                this.NudgeBy(this.Nudge, notifyOfUserEdit);
            }
        }

        /// <summary>
        /// Decrease the value the nudge ammount
        /// </summary>
        /// <param name="includeKeyboardMods">Include the nudge modifiations for big nudge &amp; small nudge</param>
        /// <param name="notifyOfUserEdit">Notify that this nudge was a user edit (default = false)</param>
        public void NudgeDecrease (bool includeKeyboardMods = true, bool notifyOfUserEdit = false)
        {
            if (includeKeyboardMods && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                this.NudgeBy(-this.BigNudge, notifyOfUserEdit);
            }
            else if (includeKeyboardMods && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                this.NudgeBy(-this.SmallNudge, notifyOfUserEdit);
            }
            else
            {
                this.NudgeBy(-this.Nudge, notifyOfUserEdit);
            }
        }

        /// <summary>
        /// Nudge by a passed in value
        /// </summary>
        /// <param name="value">The value to nudge by. The view model fits it to the target type, an integer's whole steps included</param>
        private void NudgeBy (double value, bool notifyOfUserEdit)
        {
            object oldValue = this.Value;

            // Preserve the caret location
            int caretOffset = this.DisplayValue.Text.Length - this.PART_TextArea.CaretIndex;
            int selectionLength = this.PART_TextArea.SelectionLength;
            bool isAllSelected = selectionLength == this.DisplayValue.Text.Length;

            // If the value is negative, make it positive so we can support unsigned values
            //  and instead set the positive nudge flag to false
            bool positive = true;
            if (value < 0)
            {
                value = -value;
                positive = false;
            }

            // Perform the nudge. It steps from the value, not the text, so text that was refused or out of bounds is replaced.
            this.DisplayValue.Nudge(positive, value);

            // Preserve the caret location
            caretOffset = MathUtilities.Cap.Within(0, this.PART_TextArea.Text.Length - 1, this.DisplayValue.Text.Length - caretOffset);
            selectionLength = Math.Min(selectionLength, this.DisplayValue.Text.Length - caretOffset);
            if (selectionLength > 0)
            {
                if (isAllSelected)
                {
                    this.PART_TextArea.SelectAll();
                }
                else
                {
                    this.PART_TextArea.Select(caretOffset, selectionLength);
                }
            }
            else
            {
                this.PART_TextArea.CaretIndex = MathUtilities.Cap.Within(0, this.PART_TextArea.Text.Length - 1, caretOffset);
            }

            if (notifyOfUserEdit)
            {
                this.UserEditComplete?.Invoke(this, new UserEditAppliedEventArgs(oldValue, this.Value));
            }
        }

        /// <summary>
        /// Ends an edit, as Return and focus leaving the text box do: commits the text (see
        /// <see cref="NumericEditorViewModel.CommitEdit"/>), and raises <see cref="UserEditComplete"/> if the edit changed the value.
        /// </summary>
        /// <returns>Whether the edit changed the value</returns>
        public bool PerformTextUpdate ()
        {
            var binding = BindingOperations.GetBindingExpression(this.PART_TextArea, TextBox.TextProperty);
            if (binding != null)
            {
                binding.UpdateSource();
            }

            // The commit can cut the value, so it comes before the comparison: the edit is reported with the value it ended on.
            //  A text box given new text puts its caret at the start, so when the commit rewrites the text the caret is put
            //  back. Only then, since setting the caret also drops the selection.
            string textBeforeCommit = this.PART_TextArea.Text;
            int caretIndex = this.PART_TextArea.CaretIndex;
            this.DisplayValue.CommitEdit();
            if (this.PART_TextArea.Text != textBeforeCommit)
            {
                this.PART_TextArea.CaretIndex = Math.Min(caretIndex, this.PART_TextArea.Text.Length);
            }

            object oldValue = m_textEditPreviousData;
            m_textEditPreviousData = this.Value;
            if (!Equals(this.Value, oldValue))
            {
                this.UserEditComplete?.Invoke(this, new UserEditAppliedEventArgs(oldValue, this.Value));
                return true;
            }

            return false;
        }

        // ===========================[ Event Handlers ]===================================
        private void OnCapChanged ()
        {
            if (m_blockValueChangeReentrancy)
            {
                return;
            }

            // Bindings deliver Value and its bounds in no set order, so a Value can arrive and be shown capped to the bound of
            //  the object shown before it. Value still holds its own number then, so it is read again under the new bound.
            if ((this.DisplayValue != null) && !Equals(this.Value, this.DisplayValue.SourceValue))
            {
                this.OnValueChanged(this.Value);
            }

            m_isApplyingLimit = true;
            try
            {
                this.DisplayValue?.ReevaluateCap();
            }
            finally
            {
                m_isApplyingLimit = false;
            }
        }

        // Applies when a limit changes the value while Value is bound. Going from one object to the next, WPF hands the bindings the new object one after
        //  another, so the limit can be the next object's while Value still holds the last one's number, and is still bound to that one. Written
        //  now, the cut number would land in the object that was shown before. So it shows at once, and is written once the bindings have all been
        //  through: they run in the change itself, or at DataBind priority, and Loaded comes after both and before any input. A Value that arrives
        //  before then calls the write off, since it is not the number that was cut, and one that arrives under its limit only shows cut. With no
        //  binding there is nowhere for the number to land but here, and it is written at once.
        private void WriteCapOnceBindingsSettle ()
        {
            m_pendingCapWrite?.Abort();
            m_pendingCapWrite = this.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(this.WritePendingCap));
        }

        private void WritePendingCap ()
        {
            m_pendingCapWrite = null;
            if (!Equals(this.Value, this.DisplayValue.SourceValue))
            {
                this.WriteValue(this.DisplayValue.SourceValue);
            }
        }

        private void WriteValue (object value)
        {
            m_blockValueChangeReentrancy = true;
            try
            {
                this.SetCurrentValue(ValueProperty, value);
            }
            finally
            {
                m_blockValueChangeReentrancy = false;
            }
        }

        private void OnValueSet (object newValue)
        {
            m_pendingCapWrite?.Abort();
            m_pendingCapWrite = null;
            this.OnValueChanged(newValue);
        }

        private void OnValueChanged (object newValue)
        {
            if (m_blockValueChangeReentrancy)
            {
                return;
            }

            try
            {
                m_blockValueChangeReentrancy = true;

                this.DisplayValue = new NumericEditorViewModel(this, newValue, this.EnforceNumericType);
                if (newValue is string)
                {
                    this.Value = this.DisplayValue.SourceValue;
                }
            }
            finally
            {
                m_blockValueChangeReentrancy = false;
            }
        }

        // The view model is rebuilt from the value already there rather than told the new type. A value set before the type
        //  (XAML sets attributes in the order they're written) then takes it, and a type cleared to null goes back to being
        //  detected from the value, where telling the view model a null type would leave it forced to nothing.
        //
        // A value that arrived as text is parsed again from that text. Text with no enforced type parses as a float, and
        //  converting that float to a wider type keeps its rounding (2.71828f is 2.718280076980591 as a double). Text that
        //  doesn't parse as the new type ("2.5" for an int) converts the number it became instead, as any other value does.
        private void OnEnforceNumericTypeChanged ()
        {
            if (m_blockValueChangeReentrancy)
            {
                return;
            }

            try
            {
                m_blockValueChangeReentrancy = true;

                object previousValue = this.DisplayValue.SourceValue;
                object newSourceValue = previousValue;
                if ((m_valueText != null)
                    && (this.EnforceNumericType != null)
                    && NumericConversion.TryParseString(m_valueText, this.EnforceNumericType, out object reparsedValue))
                {
                    newSourceValue = reparsedValue;
                }

                this.DisplayValue = new NumericEditorViewModel(this, newSourceValue, this.EnforceNumericType);
                if (!Equals(previousValue, this.DisplayValue.SourceValue))
                {
                    this.SetCurrentValue(ValueProperty, this.DisplayValue.SourceValue);
                }
            }
            finally
            {
                m_blockValueChangeReentrancy = false;
            }
        }

        private object OnCoerceValue (object baseValue)
        {
            m_valueText = baseValue as string;
            if (baseValue is string strCasted)
            {
                if (this.DisplayValue.TryParseString(strCasted, out object castedValue))
                {
                    return castedValue;
                }

                return 0.0f;
            }

            return baseValue;
        }

        private void OnDisplayValueSet (NumericEditorViewModel oldValue, NumericEditorViewModel newValue)
        {
            if (oldValue != null)
            {
                oldValue.ValueChanged -= _DisplayValue_OnValueChanged;
            }
            if (newValue != null)
            {
                newValue.ValueChanged -= _DisplayValue_OnValueChanged;
                newValue.ValueChanged += _DisplayValue_OnValueChanged;
            }

            void _DisplayValue_OnValueChanged (object _sender, EventArgs<object> _e)
            {
                if (m_isApplyingLimit && BindingOperations.IsDataBound(this, ValueProperty))
                {
                    this.WriteCapOnceBindingsSettle();
                }
                else
                {
                    this.WriteValue(_e.Value);
                }
            }
        }

        protected override void OnGotFocus (RoutedEventArgs e)
        {
            this.PART_TextArea?.SelectAll();
            this.PART_TextArea?.Focus();
        }
    }

}
