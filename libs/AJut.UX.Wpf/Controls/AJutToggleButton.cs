namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Controls.Primitives;
    using System.Windows.Media;
    using System.Windows.Shapes;
    using DPUtils = AJut.UX.DPUtils<AJutToggleButton>;

    /// <summary>
    /// AJut's toggle button: a stock ToggleButton (so checking and three state are its own, and anyone looking for a
    /// ToggleButton finds it) with everything <see cref="AJutButton"/> has, shared through AddOwner, and a second set of
    /// twelve slots for its checked look. It looks up its slots by its state and whether it is checked; indeterminate draws
    /// as unchecked. An accent drives only the checked set, and the checked outline of a custom shape keeps the unchecked
    /// one, since the fill already says it is checked.
    /// </summary>
    [TemplatePart(Name = nameof(PART_ContentPresenter), Type = typeof(ContentPresenter))]
    [TemplatePart(Name = nameof(PART_Shape), Type = typeof(Shape))]
    public class AJutToggleButton : ToggleButton
    {
        // The checked slots in ManagedButtonRules.SlotIndex order, filled in the static constructor, which runs once every
        //  dependency property below is registered
        private static readonly DependencyProperty[] g_checkedSlots;

        // The read only properties the core publishes to, gathered in the static constructor once they are registered
        private static readonly AJutButtonCore.Outputs g_outputs;

        private readonly AJutButtonCore m_core;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutToggleButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutToggleButton), new FrameworkPropertyMetadata(typeof(AJutToggleButton)));
            g_outputs = new AJutButtonCore.Outputs(
                EffectiveBackgroundPropertyKey,
                EffectiveForegroundPropertyKey,
                EffectiveBorderBrushPropertyKey,
                HasCustomShapePropertyKey,
                EffectiveCustomShapeOutlineThicknessPropertyKey
            );
            g_checkedSlots =
            [
                CheckedBackgroundProperty, CheckedForegroundProperty, CheckedBorderBrushProperty,
                CheckedPointerOverBackgroundProperty, CheckedPointerOverForegroundProperty, CheckedPointerOverBorderBrushProperty,
                CheckedPressedBackgroundProperty, CheckedPressedForegroundProperty, CheckedPressedBorderBrushProperty,
                CheckedDisabledBackgroundProperty, CheckedDisabledForegroundProperty, CheckedDisabledBorderBrushProperty,
            ];
        }

        public AJutToggleButton ()
        {
            m_core = new AJutButtonCore(this, g_checkedSlots, g_outputs);

            // Its own event, so the handler lives exactly as long as the button and needs no unsubscribe
            this.Loaded += this.OnLoaded;
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty CornerRadiusProperty = AJutButton.CornerRadiusProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>The corners of the box. A custom shape has its own corners and ignores these.</summary>
        public CornerRadius CornerRadius
        {
            get => (CornerRadius)this.GetValue(CornerRadiusProperty);
            set => this.SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty IsGhostProperty = AJutButton.IsGhostProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>When true, the button draws no background and no border while it rests (normal or disabled, and unchecked), and draws as usual once it is pointed at, pressed or checked (see <see cref="AJutButton.IsGhost"/>).</summary>
        public bool IsGhost
        {
            get => (bool)this.GetValue(IsGhostProperty);
            set => this.SetValue(IsGhostProperty, value);
        }

        public static readonly DependencyProperty IsSymbolColoredProperty = AJutButton.IsSymbolColoredProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>When true, the theme defaults are the symbol button's, checked included (see <see cref="AJutButton.IsSymbolColored"/>).</summary>
        public bool IsSymbolColored
        {
            get => (bool)this.GetValue(IsSymbolColoredProperty);
            set => this.SetValue(IsSymbolColoredProperty, value);
        }

        public static readonly DependencyProperty PropagatedAccentColorProperty = AJutButton.PropagatedAccentColorProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>An optional accent, which on a toggle drives only the checked states, since a toggle in full accent while unchecked could not be told from a checked one. Left at its default (no alpha) there is none.</summary>
        public Color PropagatedAccentColor
        {
            get => (Color)this.GetValue(PropagatedAccentColorProperty);
            set => this.SetValue(PropagatedAccentColorProperty, value);
        }

        public static readonly DependencyProperty CustomShapeProperty = AJutButton.CustomShapeProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>A shape for the button's face in place of its box (see <see cref="AJutButton.CustomShape"/>).</summary>
        public Geometry CustomShape
        {
            get => (Geometry)this.GetValue(CustomShapeProperty);
            set => this.SetValue(CustomShapeProperty, value);
        }

        public static readonly DependencyProperty CustomShapeStretchProperty = AJutButton.CustomShapeStretchProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>How the custom shape is fitted to the button. Defaults to UniformToFill.</summary>
        public Stretch CustomShapeStretch
        {
            get => (Stretch)this.GetValue(CustomShapeStretchProperty);
            set => this.SetValue(CustomShapeStretchProperty, value);
        }

        public static readonly DependencyProperty CustomShapeOutlineThicknessProperty = AJutButton.CustomShapeOutlineThicknessProperty.AddOwner(typeof(AJutToggleButton));
        /// <summary>The width of the custom shape's outline. Left unset (NaN), it is the largest side of BorderThickness.</summary>
        public double CustomShapeOutlineThickness
        {
            get => (double)this.GetValue(CustomShapeOutlineThicknessProperty);
            set => this.SetValue(CustomShapeOutlineThicknessProperty, value);
        }

        public static readonly DependencyProperty NormalBackgroundProperty = AJutButton.NormalBackgroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush NormalBackground
        {
            get => (Brush)this.GetValue(NormalBackgroundProperty);
            set => this.SetValue(NormalBackgroundProperty, value);
        }

        public static readonly DependencyProperty NormalForegroundProperty = AJutButton.NormalForegroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush NormalForeground
        {
            get => (Brush)this.GetValue(NormalForegroundProperty);
            set => this.SetValue(NormalForegroundProperty, value);
        }

        public static readonly DependencyProperty NormalBorderBrushProperty = AJutButton.NormalBorderBrushProperty.AddOwner(typeof(AJutToggleButton));
        public Brush NormalBorderBrush
        {
            get => (Brush)this.GetValue(NormalBorderBrushProperty);
            set => this.SetValue(NormalBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PointerOverBackgroundProperty = AJutButton.PointerOverBackgroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush PointerOverBackground
        {
            get => (Brush)this.GetValue(PointerOverBackgroundProperty);
            set => this.SetValue(PointerOverBackgroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverForegroundProperty = AJutButton.PointerOverForegroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush PointerOverForeground
        {
            get => (Brush)this.GetValue(PointerOverForegroundProperty);
            set => this.SetValue(PointerOverForegroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverBorderBrushProperty = AJutButton.PointerOverBorderBrushProperty.AddOwner(typeof(AJutToggleButton));
        public Brush PointerOverBorderBrush
        {
            get => (Brush)this.GetValue(PointerOverBorderBrushProperty);
            set => this.SetValue(PointerOverBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PressedBackgroundProperty = AJutButton.PressedBackgroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush PressedBackground
        {
            get => (Brush)this.GetValue(PressedBackgroundProperty);
            set => this.SetValue(PressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty PressedForegroundProperty = AJutButton.PressedForegroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush PressedForeground
        {
            get => (Brush)this.GetValue(PressedForegroundProperty);
            set => this.SetValue(PressedForegroundProperty, value);
        }

        public static readonly DependencyProperty PressedBorderBrushProperty = AJutButton.PressedBorderBrushProperty.AddOwner(typeof(AJutToggleButton));
        public Brush PressedBorderBrush
        {
            get => (Brush)this.GetValue(PressedBorderBrushProperty);
            set => this.SetValue(PressedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty DisabledBackgroundProperty = AJutButton.DisabledBackgroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush DisabledBackground
        {
            get => (Brush)this.GetValue(DisabledBackgroundProperty);
            set => this.SetValue(DisabledBackgroundProperty, value);
        }

        public static readonly DependencyProperty DisabledForegroundProperty = AJutButton.DisabledForegroundProperty.AddOwner(typeof(AJutToggleButton));
        public Brush DisabledForeground
        {
            get => (Brush)this.GetValue(DisabledForegroundProperty);
            set => this.SetValue(DisabledForegroundProperty, value);
        }

        public static readonly DependencyProperty DisabledBorderBrushProperty = AJutButton.DisabledBorderBrushProperty.AddOwner(typeof(AJutToggleButton));
        public Brush DisabledBorderBrush
        {
            get => (Brush)this.GetValue(DisabledBorderBrushProperty);
            set => this.SetValue(DisabledBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedBackgroundProperty = DPUtils.Register(_ => _.CheckedBackground);
        public Brush CheckedBackground
        {
            get => (Brush)this.GetValue(CheckedBackgroundProperty);
            set => this.SetValue(CheckedBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedForegroundProperty = DPUtils.Register(_ => _.CheckedForeground);
        public Brush CheckedForeground
        {
            get => (Brush)this.GetValue(CheckedForegroundProperty);
            set => this.SetValue(CheckedForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedBorderBrushProperty = DPUtils.Register(_ => _.CheckedBorderBrush);
        public Brush CheckedBorderBrush
        {
            get => (Brush)this.GetValue(CheckedBorderBrushProperty);
            set => this.SetValue(CheckedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedPointerOverBackgroundProperty = DPUtils.Register(_ => _.CheckedPointerOverBackground);
        public Brush CheckedPointerOverBackground
        {
            get => (Brush)this.GetValue(CheckedPointerOverBackgroundProperty);
            set => this.SetValue(CheckedPointerOverBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPointerOverForegroundProperty = DPUtils.Register(_ => _.CheckedPointerOverForeground);
        public Brush CheckedPointerOverForeground
        {
            get => (Brush)this.GetValue(CheckedPointerOverForegroundProperty);
            set => this.SetValue(CheckedPointerOverForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPointerOverBorderBrushProperty = DPUtils.Register(_ => _.CheckedPointerOverBorderBrush);
        public Brush CheckedPointerOverBorderBrush
        {
            get => (Brush)this.GetValue(CheckedPointerOverBorderBrushProperty);
            set => this.SetValue(CheckedPointerOverBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedPressedBackgroundProperty = DPUtils.Register(_ => _.CheckedPressedBackground);
        public Brush CheckedPressedBackground
        {
            get => (Brush)this.GetValue(CheckedPressedBackgroundProperty);
            set => this.SetValue(CheckedPressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPressedForegroundProperty = DPUtils.Register(_ => _.CheckedPressedForeground);
        public Brush CheckedPressedForeground
        {
            get => (Brush)this.GetValue(CheckedPressedForegroundProperty);
            set => this.SetValue(CheckedPressedForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPressedBorderBrushProperty = DPUtils.Register(_ => _.CheckedPressedBorderBrush);
        public Brush CheckedPressedBorderBrush
        {
            get => (Brush)this.GetValue(CheckedPressedBorderBrushProperty);
            set => this.SetValue(CheckedPressedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedDisabledBackgroundProperty = DPUtils.Register(_ => _.CheckedDisabledBackground);
        public Brush CheckedDisabledBackground
        {
            get => (Brush)this.GetValue(CheckedDisabledBackgroundProperty);
            set => this.SetValue(CheckedDisabledBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedDisabledForegroundProperty = DPUtils.Register(_ => _.CheckedDisabledForeground);
        public Brush CheckedDisabledForeground
        {
            get => (Brush)this.GetValue(CheckedDisabledForegroundProperty);
            set => this.SetValue(CheckedDisabledForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedDisabledBorderBrushProperty = DPUtils.Register(_ => _.CheckedDisabledBorderBrush);
        public Brush CheckedDisabledBorderBrush
        {
            get => (Brush)this.GetValue(CheckedDisabledBorderBrushProperty);
            set => this.SetValue(CheckedDisabledBorderBrushProperty, value);
        }

        private static readonly DependencyPropertyKey EffectiveBackgroundPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveBackground);
        public static readonly DependencyProperty EffectiveBackgroundProperty = EffectiveBackgroundPropertyKey.DependencyProperty;
        /// <summary>The fill painted for the state and check the button is in now</summary>
        public Brush EffectiveBackground
        {
            get => (Brush)this.GetValue(EffectiveBackgroundProperty);
            private set => this.SetValue(EffectiveBackgroundPropertyKey, value);
        }

        private static readonly DependencyPropertyKey EffectiveForegroundPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveForeground);
        public static readonly DependencyProperty EffectiveForegroundProperty = EffectiveForegroundPropertyKey.DependencyProperty;
        /// <summary>The content's text color for the state and check the button is in now</summary>
        public Brush EffectiveForeground
        {
            get => (Brush)this.GetValue(EffectiveForegroundProperty);
            private set => this.SetValue(EffectiveForegroundPropertyKey, value);
        }

        private static readonly DependencyPropertyKey EffectiveBorderBrushPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveBorderBrush);
        public static readonly DependencyProperty EffectiveBorderBrushProperty = EffectiveBorderBrushPropertyKey.DependencyProperty;
        /// <summary>The border, or the custom shape's outline, painted for the state and check the button is in now</summary>
        public Brush EffectiveBorderBrush
        {
            get => (Brush)this.GetValue(EffectiveBorderBrushProperty);
            private set => this.SetValue(EffectiveBorderBrushPropertyKey, value);
        }

        private static readonly DependencyPropertyKey HasCustomShapePropertyKey = DPUtils.RegisterReadOnly(_ => _.HasCustomShape);
        public static readonly DependencyProperty HasCustomShapeProperty = HasCustomShapePropertyKey.DependencyProperty;
        /// <summary>Whether a <see cref="CustomShape"/> is set, so the template draws it in place of the box</summary>
        public bool HasCustomShape
        {
            get => (bool)this.GetValue(HasCustomShapeProperty);
            private set => this.SetValue(HasCustomShapePropertyKey, value);
        }

        private static readonly DependencyPropertyKey EffectiveCustomShapeOutlineThicknessPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveCustomShapeOutlineThickness);
        public static readonly DependencyProperty EffectiveCustomShapeOutlineThicknessProperty = EffectiveCustomShapeOutlineThicknessPropertyKey.DependencyProperty;
        /// <summary>The width the custom shape's outline is drawn at</summary>
        public double EffectiveCustomShapeOutlineThickness
        {
            get => (double)this.GetValue(EffectiveCustomShapeOutlineThicknessProperty);
            private set => this.SetValue(EffectiveCustomShapeOutlineThicknessPropertyKey, value);
        }

        // ===========[ Properties ]===================================
        protected ContentPresenter PART_ContentPresenter { get; private set; }
        protected Shape PART_Shape { get; private set; }

        /// <summary>
        /// The state the button paints: what its facts give (disabled, then pressed, then pointer over, then normal). A
        /// subclass can override it to paint one state with no pointer, as a showroom's state sampler does, and calls
        /// <see cref="RefreshActiveStateBrushes"/> when its answer changes.
        /// </summary>
        protected virtual eManagedButtonState CurrentState => m_core.LookState;

        // ===========[ Public Interface Methods ]===================================
        public override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();
            this.PART_ContentPresenter = this.GetTemplateChild(nameof(PART_ContentPresenter)) as ContentPresenter;
            this.PART_Shape = this.GetTemplateChild(nameof(PART_Shape)) as Shape;
            this.RefreshActiveStateBrushes();
        }

        /// <summary>Works out and publishes the brushes for the state and check the button paints. Call when something it reads changes.</summary>
        protected void RefreshActiveStateBrushes () => m_core.Paint(this.CurrentState, this.IsChecked);

        protected override Size MeasureOverride (Size constraint)
        {
            return m_core.MeasureCustomShape(constraint, base.MeasureOverride(constraint), this.PART_ContentPresenter);
        }

        // ===========[ Events ]===================================
        protected override void OnPropertyChanged (DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);

            // FrameworkElement's constructor can apply an app's implicit style before this one runs, so a change can arrive
            //  before the core exists; the template and Loaded paint once it does
            if (m_core == null)
            {
                return;
            }

            if ((e.Property == IsMouseOverProperty) || (e.Property == IsPressedProperty) || (e.Property == IsEnabledProperty))
            {
                if (m_core.RefreshLookFacts())
                {
                    this.RefreshActiveStateBrushes();
                }

                return;
            }

            if (!AJutButtonCore.IsPaintInput(e.Property))
            {
                return;
            }

            if (e.Property == PropagatedAccentColorProperty)
            {
                m_core.OnAccentChanged();
            }

            if (AJutButtonCore.IsMeasureInput(e.Property))
            {
                this.InvalidateMeasure();
            }

            this.RefreshActiveStateBrushes();
        }

        protected override void OnMouseMove (MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (m_core.IsHeldOutsideCustomShape(e, this.PART_Shape))
            {
                this.IsPressed = false;
            }
        }

        private void OnLoaded (object sender, RoutedEventArgs e)
        {
            m_core.RefreshLookFacts();
            this.RefreshActiveStateBrushes();
        }
    }
}
