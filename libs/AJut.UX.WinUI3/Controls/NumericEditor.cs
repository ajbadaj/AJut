namespace AJut.UX.Controls
{
    using System;
    using Microsoft.UI.Input;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using Windows.System;
    using Windows.UI.Core;
    using DPUtils = AJut.UX.DPUtils<NumericEditor>;

    // ===========[ NumericEditor ]=============================================
    // WinUI3 numeric editor for PropertyGrid DataTemplates. Accepts and returns
    // Value as object (TwoWay-bindable to PropertyEditTarget.EditValue) and
    // preserves the source type (float, int, double, ...) across edits.
    //
    // Template parts:
    //   PART_Root            - outer Border (FocusStates VSM group drives BorderBrush)
    //   PART_IncreaseButton  - RepeatButton for incrementing Value (VSM CommonStates drives Background)
    //   PART_DecreaseButton  - RepeatButton for decrementing Value (VSM CommonStates drives Background)
    //   PART_TextBox         - TextBox for direct numeric text entry
    //   PART_DefaultLabel    - Viewbox showing "#" glyph when LabelContent is null
    //   PART_LabelArea       - ContentControl showing custom LabelContent
    //   PART_TextWell        - Border around the TextBox; TextBoxHeight sizes it, and it sets the editor's height
    //   PART_LabelHost       - Grid holding the label, kept as tall as PART_TextWell so the label never sets the height
    //
    // VSM groups:
    //   FocusStates (on PART_Root)           - Focused / Unfocused
    //   CommonStates (on each RepeatButton)  - Normal / PointerOver / Pressed
    //     (ButtonBase drives RepeatButton's CommonStates automatically)

    [TemplatePart(Name = nameof(PART_Root), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_IncreaseButton), Type = typeof(RepeatButton))]
    [TemplatePart(Name = nameof(PART_DecreaseButton), Type = typeof(RepeatButton))]
    [TemplatePart(Name = nameof(PART_TextBox), Type = typeof(TextBox))]
    [TemplatePart(Name = nameof(PART_DefaultLabel), Type = typeof(FrameworkElement))]
    [TemplatePart(Name = nameof(PART_LabelArea), Type = typeof(ContentControl))]
    [TemplatePart(Name = nameof(PART_TextWell), Type = typeof(FrameworkElement))]
    [TemplatePart(Name = nameof(PART_LabelHost), Type = typeof(FrameworkElement))]
    public class NumericEditor : Control, INumericEditorHost
    {
        // ===========[ Instance fields ]==========================================
        private Border PART_Root;
        private RepeatButton PART_IncreaseButton;
        private RepeatButton PART_DecreaseButton;
        private TextBox PART_TextBox;
        private FrameworkElement PART_DefaultLabel;
        private ContentControl PART_LabelArea;
        private FrameworkElement PART_TextWell;
        private FrameworkElement PART_LabelHost;

        // Owns the view model and the re-entrancy guard; this control only routes its events in and shows what it writes back
        private readonly NumericEditorController m_controller;

        // What the border shows: hover over focus over rest (UpdateBorderState)
        private bool m_isPointerOver;
        private bool m_hasFocus;

        // ===========[ Construction ]=============================================
        public NumericEditor ()
        {
            m_controller = new NumericEditorController(this);
            this.DefaultStyleKey = typeof(NumericEditor);
            this.GotFocus += this.OnGotFocus;
            this.LostFocus += this.OnLostFocus;

            // Its own event, so like the focus ones it holds nothing but this editor. IsEnabled follows a disabled parent
            // too, which is how a read-only PropertyGrid row reaches it.
            this.IsEnabledChanged += this.OnIsEnabledChanged;
            this.IsTabStop = false;
        }

        // ===========[ INumericEditorSettings ]===================================
        int INumericEditorSettings.DecimalPlacesAllowed => -1;

        object INumericEditorSettings.Minimum => NumericEditorController.ToMinimumBound(this.Minimum);

        object INumericEditorSettings.Maximum => NumericEditorController.ToMaximumBound(this.Maximum);

        eOutOfBoundsResponse INumericEditorSettings.OutOfBoundsResponse => this.OutOfBoundsResponse;

        // ===========[ INumericEditorHost ]=======================================
        void INumericEditorHost.ShowText (string text)
        {
            if (this.PART_TextBox != null)
            {
                this.PART_TextBox.Text = text;
            }
        }

        void INumericEditorHost.ShowValue (object value)
        {
            this.Value = value;
        }

        void INumericEditorHost.ShowError (string errorMessage)
        {
            this.ErrorMessage = errorMessage;
            VisualStateManager.GoToState(this, errorMessage != null ? "HasError" : "NoError", true);
        }

        // ===========[ Dependency Properties ]====================================

        // Value: object - TwoWay binding target for PropertyEditTarget.EditValue.
        public static readonly DependencyProperty ValueProperty = DPUtils.Register(_ => _.Value, (d, e) => d.OnValueChanged(e.NewValue));
        public object Value
        {
            get => this.GetValue(ValueProperty);
            set => this.SetValue(ValueProperty, value);
        }

        // EnforceNumericType: the type Value is kept in however it arrives. A XAML literal such as Value="42" arrives as text,
        //  which parses as a float without one. Null detects the type from each value.
        public static readonly DependencyProperty EnforceNumericTypeProperty = DPUtils.Register(_ => _.EnforceNumericType, (d, e) => d.m_controller.OnEnforcedTypeChanged(e.NewValue));
        public Type EnforceNumericType
        {
            get => (Type)this.GetValue(EnforceNumericTypeProperty);
            set => this.SetValue(EnforceNumericTypeProperty, value);
        }

        // Minimum / Maximum (±∞ sentinels = unconstrained).
        public static readonly DependencyProperty MinimumProperty = DPUtils.Register(_ => _.Minimum, double.NegativeInfinity, (d, e) => d.OnBoundChanged());
        public double Minimum
        {
            get => (double)this.GetValue(MinimumProperty);
            set => this.SetValue(MinimumProperty, value);
        }

        public static readonly DependencyProperty MaximumProperty = DPUtils.Register(_ => _.Maximum, double.PositiveInfinity, (d, e) => d.OnBoundChanged());
        public double Maximum
        {
            get => (double)this.GetValue(MaximumProperty);
            set => this.SetValue(MaximumProperty, value);
        }

        // The normal nudge (default) increment/decrement step for the RepeatButtons.
        //  > Hold CTRL to use BigNudge, hold SHIFT to use SmallNudge.
        public static readonly DependencyProperty NudgeProperty = DPUtils.Register(_ => _.Nudge, 1.0);
        public double Nudge
        {
            get => (double)this.GetValue(NudgeProperty);
            set => this.SetValue(NudgeProperty, value);
        }

        // BigNudge: large increment/decrement step applied when CTRL is held (default 5).
        public static readonly DependencyProperty BigNudgeProperty = DPUtils.Register(_ => _.BigNudge, 5.0);
        public double BigNudge
        {
            get => (double)this.GetValue(BigNudgeProperty);
            set => this.SetValue(BigNudgeProperty, value);
        }

        // SmallNudge: fine increment/decrement step applied when SHIFT is held (default 0.5).
        public static readonly DependencyProperty SmallNudgeProperty = DPUtils.Register(_ => _.SmallNudge, 0.5);
        public double SmallNudge
        {
            get => (double)this.GetValue(SmallNudgeProperty);
            set => this.SetValue(SmallNudgeProperty, value);
        }

        // LabelContent / LabelContentTemplate: custom label for the button area.
        // When both are null the default "#" glyph (PART_DefaultLabel) is shown.
        public static readonly DependencyProperty LabelContentProperty = DPUtils.Register(_ => _.LabelContent, (d, e) => d.UpdateLabelVisibility());
        public object LabelContent
        {
            get => this.GetValue(LabelContentProperty);
            set => this.SetValue(LabelContentProperty, value);
        }

        public static readonly DependencyProperty LabelContentTemplateProperty = DPUtils.Register(_ => _.LabelContentTemplate, (d, e) => d.UpdateLabelVisibility());
        public DataTemplate LabelContentTemplate
        {
            get => (DataTemplate)this.GetValue(LabelContentTemplateProperty);
            set => this.SetValue(LabelContentTemplateProperty, value);
        }

        public static readonly DependencyProperty TextBoxHeaderProperty = DPUtils.Register(_ => _.TextBoxHeader);
        public string TextBoxHeader
        {
            get => (string)this.GetValue(TextBoxHeaderProperty);
            set => this.SetValue(TextBoxHeaderProperty, value);
        }

        public static readonly DependencyProperty TextBoxHeightProperty = DPUtils.Register(_ => _.TextBoxHeight, double.NaN);
        /// <summary>
        /// The fixed height of the well the text box sits in (22 in the default style). NaN sizes it to the text instead:
        /// the editor's FontSize plus TextBoxPadding, so lowering either shrinks the editor. The text stays centered in a
        /// taller well, and a shorter one clips the padding first, evenly top and bottom.
        /// </summary>
        public double TextBoxHeight
        {
            get => (double)this.GetValue(TextBoxHeightProperty);
            set => this.SetValue(TextBoxHeightProperty, value);
        }

        public static readonly DependencyProperty TextBoxPaddingProperty = DPUtils.Register(_ => _.TextBoxPadding);
        public Thickness TextBoxPadding
        {
            get => (Thickness)this.GetValue(TextBoxPaddingProperty);
            set => this.SetValue(TextBoxPaddingProperty, value);
        }

        public static readonly DependencyProperty TextBoxBackgroundProperty = DPUtils.Register(_ => _.TextBoxBackground);
        public Brush TextBoxBackground
        {
            get => (Brush)this.GetValue(TextBoxBackgroundProperty);
            set => this.SetValue(TextBoxBackgroundProperty, value);
        }


        public static readonly DependencyProperty TextAlignmentProperty = DPUtils.Register(_ => _.TextAlignment, TextAlignment.Left);
        public TextAlignment TextAlignment
        {
            get => (TextAlignment)this.GetValue(TextAlignmentProperty);
            set => this.SetValue(TextAlignmentProperty, value);
        }

        // How the editor responds to text outside the min/max bounds (default: ErrorAndToolTip).
        public static readonly DependencyProperty OutOfBoundsResponseProperty = DPUtils.Register(_ => _.OutOfBoundsResponse, eOutOfBoundsResponse.ErrorAndToolTip, (d, e) => d.m_controller.RefreshErrorState());
        public eOutOfBoundsResponse OutOfBoundsResponse
        {
            get => (eOutOfBoundsResponse)this.GetValue(OutOfBoundsResponseProperty);
            set => this.SetValue(OutOfBoundsResponseProperty, value);
        }

        // ErrorMessage: drives the error tooltip; null when there is no displayed error.
        public static readonly DependencyProperty ErrorMessageProperty = DPUtils.Register(_ => _.ErrorMessage);
        public string ErrorMessage
        {
            get => (string)this.GetValue(ErrorMessageProperty);
            private set => this.SetValue(ErrorMessageProperty, value);
        }


        // ===========[ Template application ]=====================================
        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            // 1. Unwire old parts
            if (this.PART_IncreaseButton != null)
            {
                this.PART_IncreaseButton.Click -= this.IncreaseButton_OnClick;
            }

            if (this.PART_DecreaseButton != null)
            {
                this.PART_DecreaseButton.Click -= this.DecreaseButton_OnClick;
            }

            if (this.PART_TextBox != null)
            {
                this.PART_TextBox.TextChanged -= this.TextBox_OnTextChanged;
                this.PART_TextBox.KeyDown -= this.TextBox_OnKeyDown;
            }

            if (this.PART_TextWell != null)
            {
                this.PART_TextWell.SizeChanged -= this.TextWell_OnSizeChanged;
            }

            // 2. Acquire new parts
            this.PART_Root = this.GetTemplateChild(nameof(PART_Root)) as Border;
            this.PART_IncreaseButton = this.GetTemplateChild(nameof(PART_IncreaseButton)) as RepeatButton;
            this.PART_DecreaseButton = this.GetTemplateChild(nameof(PART_DecreaseButton)) as RepeatButton;
            this.PART_TextBox = this.GetTemplateChild(nameof(PART_TextBox)) as TextBox;
            this.PART_DefaultLabel = this.GetTemplateChild(nameof(PART_DefaultLabel)) as FrameworkElement;
            this.PART_LabelArea = this.GetTemplateChild(nameof(PART_LabelArea)) as ContentControl;
            this.PART_TextWell = this.GetTemplateChild(nameof(PART_TextWell)) as FrameworkElement;
            this.PART_LabelHost = this.GetTemplateChild(nameof(PART_LabelHost)) as FrameworkElement;

            // 3. Seed VSM - the border state and NoError are the initial states (no TemplateBinding on BorderBrush)
            this.UpdateBorderState(false);
            VisualStateManager.GoToState(this, "NoError", false);

            // 4. Wire new parts
            if (this.PART_IncreaseButton != null)
            {
                this.PART_IncreaseButton.Click += this.IncreaseButton_OnClick;
            }

            if (this.PART_DecreaseButton != null)
            {
                this.PART_DecreaseButton.Click += this.DecreaseButton_OnClick;
            }

            if (this.PART_TextBox != null)
            {
                this.PART_TextBox.TextChanged += this.TextBox_OnTextChanged;
                this.PART_TextBox.KeyDown += this.TextBox_OnKeyDown;
            }

            if (this.PART_TextWell != null)
            {
                this.PART_TextWell.SizeChanged += this.TextWell_OnSizeChanged;
            }

            // Push the current text and error state into the new parts (template-before-data case)
            m_controller.RefreshDisplay();
            this.UpdateLabelVisibility();
        }

        // ===========[ Events ]===================================================
        protected override void OnPointerEntered (PointerRoutedEventArgs e)
        {
            base.OnPointerEntered(e);
            m_isPointerOver = true;
            this.UpdateBorderState(true);
        }

        protected override void OnPointerExited (PointerRoutedEventArgs e)
        {
            base.OnPointerExited(e);
            m_isPointerOver = false;
            this.UpdateBorderState(true);
        }

        private void OnGotFocus (object sender, RoutedEventArgs e)
        {
            m_hasFocus = true;
            this.UpdateBorderState(true);

            // Forward focus to the inner TextBox when the NumericEditor itself receives
            // focus (e.g. programmatic Focus() call). When a child already has focus
            // (e.g. PART_TextBox via Tab), OriginalSource != this so we skip forwarding.
            if (ReferenceEquals(e.OriginalSource, this) && this.PART_TextBox != null)
            {
                this.PART_TextBox.Focus(FocusState.Programmatic);
                this.PART_TextBox.SelectAll();
            }
        }

        private void OnLostFocus (object sender, RoutedEventArgs e)
        {
            m_hasFocus = false;
            this.UpdateBorderState(true);
            this.CommitText();
        }

        private void OnIsEnabledChanged (object sender, DependencyPropertyChangedEventArgs e)
        {
            this.UpdateBorderState(true);
        }

        private void IncreaseButton_OnClick (object sender, RoutedEventArgs e) => this.DoNudge(positive: true);
        private void DecreaseButton_OnClick (object sender, RoutedEventArgs e) => this.DoNudge(positive: false);

        private void TextWell_OnSizeChanged (object sender, SizeChangedEventArgs e)
        {
            // The default label is a Viewbox, which grows to fill whatever width it has, so measured on its own it is taller
            //  than a compact text well and would set the editor's height. Holding its host to the well's height, margin
            //  included, makes it scale with the text instead. The well is centered rather than stretched, so its size is its
            //  own and this can't feed back into itself. WinUI gives no change notice on ActualHeight to bind to, so it is
            //  done here.
            if (this.PART_LabelHost != null)
            {
                Thickness margin = this.PART_TextWell.Margin;
                this.PART_LabelHost.Height = e.NewSize.Height + margin.Top + margin.Bottom;
            }
        }

        private void TextBox_OnKeyDown (object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Up)
            {
                this.DoNudge(positive: true);
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Down)
            {
                this.DoNudge(positive: false);
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Enter)
            {
                // Commit the edit - reconcile the displayed text with the capped value, then
                // mark handled so the Enter does not bubble further.
                this.CommitText();
                e.Handled = true;
            }
        }

        private void TextBox_OnTextChanged (object sender, TextChangedEventArgs e)
        {
            if (this.PART_TextBox != null)
            {
                m_controller.OnTextEdited(this.PART_TextBox.Text);
            }
        }

        // ===========[ Property change handlers ]=================================
        private void OnValueChanged (object newValue)
        {
            m_controller.OnValueChanged(newValue);
        }

        // Bindings deliver Value, Minimum and Maximum in no set order, so a Value can arrive and be shown capped to the bound of
        //  the object shown before it. Reading Value again caps it to its own. Before any Value there is nothing to cap.
        private void OnBoundChanged ()
        {
            if (m_controller.Value != null)
            {
                m_controller.OnValueChanged(this.Value);
            }
        }

        // ===========[ Helpers ]=================================================
        // The border is one state group, so the one state it shows comes from all of them: disabled wins, since it draws
        // no pointer or focus, then the pointer over it, as on WPF, then keyboard focus anywhere inside it, then rest
        private void UpdateBorderState (bool useTransitions)
        {
            string state = !this.IsEnabled
                ? "Disabled"
                : (m_isPointerOver ? "PointerOver" : (m_hasFocus ? "Focused" : "Unfocused"));
            VisualStateManager.GoToState(this, state, useTransitions);
        }

        /// <summary>Ends an edit, as Enter and focus leaving the text box do</summary>
        internal void CommitText ()
        {
            if (this.PART_TextBox != null)
            {
                m_controller.Commit();
            }
        }

        private void DoNudge (bool positive)
        {
            // CTRL means BigNudge, SHIFT means SmallNudge, otherwise the normal Nudge
            double amount = NumericEditorController.PickNudgeAmount(
                IsKeyDown(VirtualKey.Control),
                IsKeyDown(VirtualKey.Shift),
                this.Nudge,
                this.BigNudge,
                this.SmallNudge
            );

            m_controller.Nudge(positive, amount);
        }

        private static bool IsKeyDown (VirtualKey key)
        {
            return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
        }

        private void UpdateLabelVisibility ()
        {
            if (this.PART_DefaultLabel == null || this.PART_LabelArea == null)
            {
                return;
            }

            bool hasCustomLabel = (this.LabelContent != null) || (this.LabelContentTemplate != null);

            this.PART_DefaultLabel.Visibility = hasCustomLabel ? Visibility.Collapsed : Visibility.Visible;
            this.PART_LabelArea.Visibility = hasCustomLabel ? Visibility.Visible : Visibility.Collapsed;

            if (hasCustomLabel)
            {
                this.PART_LabelArea.Content = this.LabelContent;
                this.PART_LabelArea.ContentTemplate = this.LabelContentTemplate;
            }
        }
    }
}
