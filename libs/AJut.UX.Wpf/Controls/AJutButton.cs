namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Media;
    using System.Windows.Shapes;
    using DPUtils = AJut.UX.DPUtils<AJutButton>;

    /// <summary>
    /// AJut's button: every state's background, foreground and border are plain dependency properties you can set, bind
    /// or style, with an optional accent that derives the rest (<see cref="PropagatedAccentColor"/>), a see-through rest
    /// look (<see cref="IsGhost"/>), the symbol button look (<see cref="IsSymbolColored"/>) and an optional face that is a
    /// shape rather than a box (<see cref="CustomShape"/>). An untouched one looks like the themed button.
    /// </summary>
    /// <remarks>
    /// Where each state's brush comes from: a slot set by hand (a local value: markup, code or a binding) always wins;
    /// then, with an accent set, the palette derived from it; then the slot's style value, which is the theme default.
    /// A Style counts as a default, so an accent wins over a Style. The default style holds sane light literals and the
    /// AJut theme layers its brushes on top, and both switch their defaults for a custom shape's outline (the common
    /// border) and for the symbol look.
    ///
    /// The look state (normal, pointer over, pressed, disabled) is re-read from WPF's own IsEnabled, IsMouseOver and
    /// IsPressed on every change of one of them and on load, through <see cref="ManagedButtonLookState"/>, so it is always
    /// what they are now. It shares its dependency properties with <see cref="AJutToggleButton"/> through AddOwner.
    /// </remarks>
    [TemplatePart(Name = nameof(PART_ContentPresenter), Type = typeof(ContentPresenter))]
    [TemplatePart(Name = nameof(PART_Shape), Type = typeof(Shape))]
    public class AJutButton : Button
    {
        // The read only properties the core publishes to, gathered in the static constructor once they are registered
        private static readonly AJutButtonCore.Outputs g_outputs;

        private readonly AJutButtonCore m_core;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutButton), new FrameworkPropertyMetadata(typeof(AJutButton)));
            g_outputs = new AJutButtonCore.Outputs(
                EffectiveBackgroundPropertyKey,
                EffectiveForegroundPropertyKey,
                EffectiveBorderBrushPropertyKey,
                HasCustomShapePropertyKey,
                EffectiveCustomShapeOutlineThicknessPropertyKey
            );
        }

        public AJutButton ()
        {
            m_core = new AJutButtonCore(this, null, g_outputs);

            // Its own event, so the handler lives exactly as long as the button and needs no unsubscribe
            this.Loaded += this.OnLoaded;
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty CornerRadiusProperty = DPUtils.Register(_ => _.CornerRadius, new CornerRadius(3));
        /// <summary>The corners of the box. A custom shape has its own corners and ignores these.</summary>
        public CornerRadius CornerRadius
        {
            get => (CornerRadius)this.GetValue(CornerRadiusProperty);
            set => this.SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty IsGhostProperty = DPUtils.Register(_ => _.IsGhost);
        /// <summary>
        /// When true, the button draws no background and no border while it rests (normal or disabled, and not checked),
        /// and draws as usual once it is pointed at, pressed or checked: a button that reads as part of whatever is behind
        /// it. At rest its text is the theme's, or its own Foreground when it has an accent.
        /// </summary>
        public bool IsGhost
        {
            get => (bool)this.GetValue(IsGhostProperty);
            set => this.SetValue(IsGhostProperty, value);
        }

        public static readonly DependencyProperty IsSymbolColoredProperty = DPUtils.Register(_ => _.IsSymbolColored);
        /// <summary>
        /// When true, the theme defaults are the symbol button's: only the content shows at rest, the primary highlight
        /// fills it pointed at and pressed, and the dark highlight checked. It changes only defaults, so slots set by hand
        /// and an accent still win. Never switched on by itself.
        /// </summary>
        public bool IsSymbolColored
        {
            get => (bool)this.GetValue(IsSymbolColoredProperty);
            set => this.SetValue(IsSymbolColoredProperty, value);
        }

        public static readonly DependencyProperty PropagatedAccentColorProperty = DPUtils.Register(_ => _.PropagatedAccentColor);
        /// <summary>
        /// An optional accent. Left at its default (a color with no alpha) there is none. Set, every slot it drives that was
        /// not set by hand comes from the palette derived from it (<see cref="InteractiveSurfaceColors.BuildFromAccent"/>):
        /// every state of a button, and only the checked states of a toggle, since a toggle in full accent while unchecked
        /// could not be told from a checked one.
        /// </summary>
        public Color PropagatedAccentColor
        {
            get => (Color)this.GetValue(PropagatedAccentColorProperty);
            set => this.SetValue(PropagatedAccentColorProperty, value);
        }

        public static readonly DependencyProperty CustomShapeProperty = DPUtils.Register(_ => _.CustomShape);
        /// <summary>
        /// A shape for the button's face in place of its box: the background slots fill it, the border slots outline it,
        /// and the content is drawn over it. Hits land inside the shape only. In XAML the path mini-language converts to
        /// one. Left unsized, the button asks for the shape's natural size plus its outline, and at least its content.
        /// </summary>
        public Geometry CustomShape
        {
            get => (Geometry)this.GetValue(CustomShapeProperty);
            set => this.SetValue(CustomShapeProperty, value);
        }

        public static readonly DependencyProperty CustomShapeStretchProperty = DPUtils.Register(_ => _.CustomShapeStretch, Stretch.UniformToFill);
        /// <summary>How the custom shape is fitted to the button. Defaults to UniformToFill, as on every AJut stack.</summary>
        public Stretch CustomShapeStretch
        {
            get => (Stretch)this.GetValue(CustomShapeStretchProperty);
            set => this.SetValue(CustomShapeStretchProperty, value);
        }

        public static readonly DependencyProperty CustomShapeOutlineThicknessProperty = DPUtils.Register(_ => _.CustomShapeOutlineThickness, double.NaN);
        /// <summary>The width of the custom shape's outline. Left unset (NaN), it is the largest side of BorderThickness.</summary>
        public double CustomShapeOutlineThickness
        {
            get => (double)this.GetValue(CustomShapeOutlineThicknessProperty);
            set => this.SetValue(CustomShapeOutlineThicknessProperty, value);
        }

        public static readonly DependencyProperty NormalBackgroundProperty = DPUtils.Register(_ => _.NormalBackground);
        public Brush NormalBackground
        {
            get => (Brush)this.GetValue(NormalBackgroundProperty);
            set => this.SetValue(NormalBackgroundProperty, value);
        }

        public static readonly DependencyProperty NormalForegroundProperty = DPUtils.Register(_ => _.NormalForeground);
        public Brush NormalForeground
        {
            get => (Brush)this.GetValue(NormalForegroundProperty);
            set => this.SetValue(NormalForegroundProperty, value);
        }

        public static readonly DependencyProperty NormalBorderBrushProperty = DPUtils.Register(_ => _.NormalBorderBrush);
        public Brush NormalBorderBrush
        {
            get => (Brush)this.GetValue(NormalBorderBrushProperty);
            set => this.SetValue(NormalBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PointerOverBackgroundProperty = DPUtils.Register(_ => _.PointerOverBackground);
        public Brush PointerOverBackground
        {
            get => (Brush)this.GetValue(PointerOverBackgroundProperty);
            set => this.SetValue(PointerOverBackgroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverForegroundProperty = DPUtils.Register(_ => _.PointerOverForeground);
        public Brush PointerOverForeground
        {
            get => (Brush)this.GetValue(PointerOverForegroundProperty);
            set => this.SetValue(PointerOverForegroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverBorderBrushProperty = DPUtils.Register(_ => _.PointerOverBorderBrush);
        public Brush PointerOverBorderBrush
        {
            get => (Brush)this.GetValue(PointerOverBorderBrushProperty);
            set => this.SetValue(PointerOverBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PressedBackgroundProperty = DPUtils.Register(_ => _.PressedBackground);
        public Brush PressedBackground
        {
            get => (Brush)this.GetValue(PressedBackgroundProperty);
            set => this.SetValue(PressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty PressedForegroundProperty = DPUtils.Register(_ => _.PressedForeground);
        public Brush PressedForeground
        {
            get => (Brush)this.GetValue(PressedForegroundProperty);
            set => this.SetValue(PressedForegroundProperty, value);
        }

        public static readonly DependencyProperty PressedBorderBrushProperty = DPUtils.Register(_ => _.PressedBorderBrush);
        public Brush PressedBorderBrush
        {
            get => (Brush)this.GetValue(PressedBorderBrushProperty);
            set => this.SetValue(PressedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty DisabledBackgroundProperty = DPUtils.Register(_ => _.DisabledBackground);
        public Brush DisabledBackground
        {
            get => (Brush)this.GetValue(DisabledBackgroundProperty);
            set => this.SetValue(DisabledBackgroundProperty, value);
        }

        public static readonly DependencyProperty DisabledForegroundProperty = DPUtils.Register(_ => _.DisabledForeground);
        public Brush DisabledForeground
        {
            get => (Brush)this.GetValue(DisabledForegroundProperty);
            set => this.SetValue(DisabledForegroundProperty, value);
        }

        public static readonly DependencyProperty DisabledBorderBrushProperty = DPUtils.Register(_ => _.DisabledBorderBrush);
        public Brush DisabledBorderBrush
        {
            get => (Brush)this.GetValue(DisabledBorderBrushProperty);
            set => this.SetValue(DisabledBorderBrushProperty, value);
        }

        private static readonly DependencyPropertyKey EffectiveBackgroundPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveBackground);
        public static readonly DependencyProperty EffectiveBackgroundProperty = EffectiveBackgroundPropertyKey.DependencyProperty;
        /// <summary>The fill painted for the state the button is in now: the box's background, or the custom shape's fill</summary>
        public Brush EffectiveBackground
        {
            get => (Brush)this.GetValue(EffectiveBackgroundProperty);
            private set => this.SetValue(EffectiveBackgroundPropertyKey, value);
        }

        private static readonly DependencyPropertyKey EffectiveForegroundPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveForeground);
        public static readonly DependencyProperty EffectiveForegroundProperty = EffectiveForegroundPropertyKey.DependencyProperty;
        /// <summary>The content's text color for the state the button is in now</summary>
        public Brush EffectiveForeground
        {
            get => (Brush)this.GetValue(EffectiveForegroundProperty);
            private set => this.SetValue(EffectiveForegroundPropertyKey, value);
        }

        private static readonly DependencyPropertyKey EffectiveBorderBrushPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveBorderBrush);
        public static readonly DependencyProperty EffectiveBorderBrushProperty = EffectiveBorderBrushPropertyKey.DependencyProperty;
        /// <summary>The border painted for the state the button is in now: the box's border, or the custom shape's outline</summary>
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
        /// <summary>The width the custom shape's outline is drawn at: <see cref="CustomShapeOutlineThickness"/>, or the border width when it is unset</summary>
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

        /// <summary>Works out and publishes the brushes for the state the button paints. Call when something it reads changes.</summary>
        protected void RefreshActiveStateBrushes () => m_core.Paint(this.CurrentState, false);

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
