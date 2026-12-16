namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Shapes;
    using Windows.Foundation;
    using Windows.UI;
    using DPUtils = AJut.UX.DPUtils<AJutToggleButton>;

    /// <summary>
    /// A ToggleButton in the AJut button family: <see cref="AJutButton"/>'s per state brushes, accent, ghost, symbol look
    /// and custom shape, with a second, checked set of slots. It stays a stock ToggleButton, so checking, three state,
    /// keyboard and automation are the framework's.
    /// </summary>
    /// <remarks>
    /// Checked is not a look state of its own: the toggle looks up its slots by its look state and IsChecked, and
    /// indeterminate draws as unchecked, as the stock toggle does. Unset, the unchecked slots take the stock ToggleButton
    /// keys and the checked slots the stock checked toggle keys. The accent drives only the checked set.
    /// </remarks>
    [TemplatePart(Name = nameof(PART_Surface), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_Shape), Type = typeof(Path))]
    [TemplatePart(Name = nameof(PART_ContentPresenter), Type = typeof(ContentPresenter))]
    public class AJutToggleButton : Microsoft.UI.Xaml.Controls.Primitives.ToggleButton, IPaintsThemeFromCode
    {
        private static AJutButtonSlots g_slots;
        private readonly AJutButtonCore m_core;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToggleButton ()
        {
            this.DefaultStyleKey = typeof(AJutToggleButton);
            m_core = new AJutButtonCore(this, Slots, this.CoerceLookState);
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty PropagatedAccentColorProperty = DPUtils.Register(_ => _.PropagatedAccentColor, (d, e) => d.m_core.OnAccentChanged());
        /// <summary>
        /// An optional accent. Left at its default, a color with no alpha, there is none, and every slot not set by hand takes
        /// its theme default. Set, every slot it drives and that is not set by hand comes from the palette derived from it
        /// (<see cref="InteractiveSurfaceColors.BuildFromAccent"/>): only the checked set, since a toggle in full accent while unchecked could not be told from a checked one.
        /// </summary>
        public Color PropagatedAccentColor
        {
            get => (Color)this.GetValue(PropagatedAccentColorProperty);
            set => this.SetValue(PropagatedAccentColorProperty, value);
        }

        public static readonly DependencyProperty IsGhostProperty = DPUtils.Register(_ => _.IsGhost, (d, e) => d.m_core.Repaint());
        /// <summary>
        /// When true, the button draws no background and no border while it rests (normal or disabled, and unchecked), and draws
        /// as usual once it is pointed at, pressed or checked: it reads as part of whatever is behind it until it is used. At rest its text is
        /// the theme text, or its own Foreground when an accent is set, since the accent's text was picked to read on the accent.
        /// </summary>
        public bool IsGhost
        {
            get => (bool)this.GetValue(IsGhostProperty);
            set => this.SetValue(IsGhostProperty, value);
        }

        public static readonly DependencyProperty IsSymbolColoredProperty = DPUtils.Register(_ => _.IsSymbolColored, (d, e) => d.m_core.Repaint());
        /// <summary>
        /// When true, every slot not set by hand and not driven by the accent takes the symbol look instead of the stock button
        /// look: only the content shows at rest, and the primary highlight fills it under the pointer and pressed, and the dark highlight checked.
        /// For glyph and icon buttons. Never switched on by itself.
        /// </summary>
        public bool IsSymbolColored
        {
            get => (bool)this.GetValue(IsSymbolColoredProperty);
            set => this.SetValue(IsSymbolColoredProperty, value);
        }

        public static readonly DependencyProperty CustomShapeProperty = DPUtils.Register(_ => _.CustomShape, (d, e) => d.m_core.OnCustomShapeChanged());
        /// <summary>
        /// An optional shape the button draws instead of its box: filled with the background, outlined with the border
        /// along the shape, with the content over it. In XAML the path mini-language string converts to one. Hits land
        /// inside the shape only. Unsized, the button measures to the shape's natural size plus its outline, and at least
        /// its content's.
        /// </summary>
        public Geometry CustomShape
        {
            get => (Geometry)this.GetValue(CustomShapeProperty);
            set => this.SetValue(CustomShapeProperty, value);
        }

        public static readonly DependencyProperty CustomShapeStretchProperty = DPUtils.Register(_ => _.CustomShapeStretch, Stretch.UniformToFill, (d, e) => d.m_core.OnCustomShapeLayoutChanged());
        /// <summary>
        /// How the custom shape is fitted to the button. Defaults to UniformToFill.
        /// </summary>
        public Stretch CustomShapeStretch
        {
            get => (Stretch)this.GetValue(CustomShapeStretchProperty);
            set => this.SetValue(CustomShapeStretchProperty, value);
        }

        public static readonly DependencyProperty CustomShapeOutlineThicknessProperty = DPUtils.Register(_ => _.CustomShapeOutlineThickness, double.NaN, (d, e) => d.m_core.OnCustomShapeLayoutChanged());
        /// <summary>
        /// The width of the outline stroked along the custom shape. Left unset (NaN, the default), it takes the largest
        /// side of BorderThickness, so a shape is outlined as thick as the box would be bordered.
        /// </summary>
        public double CustomShapeOutlineThickness
        {
            get => (double)this.GetValue(CustomShapeOutlineThicknessProperty);
            set => this.SetValue(CustomShapeOutlineThicknessProperty, value);
        }

        // The per state slots. Where each one's brush comes from is AJutButtonCore's to say: set by hand wins, then the
        //  accent, then a Style's value, then the theme key for the look.
        public static readonly DependencyProperty NormalBackgroundProperty = DPUtils.Register(_ => _.NormalBackground, (d, e) => d.m_core.Repaint());
        public Brush NormalBackground
        {
            get => (Brush)this.GetValue(NormalBackgroundProperty);
            set => this.SetValue(NormalBackgroundProperty, value);
        }

        public static readonly DependencyProperty NormalForegroundProperty = DPUtils.Register(_ => _.NormalForeground, (d, e) => d.m_core.Repaint());
        public Brush NormalForeground
        {
            get => (Brush)this.GetValue(NormalForegroundProperty);
            set => this.SetValue(NormalForegroundProperty, value);
        }

        public static readonly DependencyProperty NormalBorderBrushProperty = DPUtils.Register(_ => _.NormalBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush NormalBorderBrush
        {
            get => (Brush)this.GetValue(NormalBorderBrushProperty);
            set => this.SetValue(NormalBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PointerOverBackgroundProperty = DPUtils.Register(_ => _.PointerOverBackground, (d, e) => d.m_core.Repaint());
        public Brush PointerOverBackground
        {
            get => (Brush)this.GetValue(PointerOverBackgroundProperty);
            set => this.SetValue(PointerOverBackgroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverForegroundProperty = DPUtils.Register(_ => _.PointerOverForeground, (d, e) => d.m_core.Repaint());
        public Brush PointerOverForeground
        {
            get => (Brush)this.GetValue(PointerOverForegroundProperty);
            set => this.SetValue(PointerOverForegroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverBorderBrushProperty = DPUtils.Register(_ => _.PointerOverBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush PointerOverBorderBrush
        {
            get => (Brush)this.GetValue(PointerOverBorderBrushProperty);
            set => this.SetValue(PointerOverBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PressedBackgroundProperty = DPUtils.Register(_ => _.PressedBackground, (d, e) => d.m_core.Repaint());
        public Brush PressedBackground
        {
            get => (Brush)this.GetValue(PressedBackgroundProperty);
            set => this.SetValue(PressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty PressedForegroundProperty = DPUtils.Register(_ => _.PressedForeground, (d, e) => d.m_core.Repaint());
        public Brush PressedForeground
        {
            get => (Brush)this.GetValue(PressedForegroundProperty);
            set => this.SetValue(PressedForegroundProperty, value);
        }

        public static readonly DependencyProperty PressedBorderBrushProperty = DPUtils.Register(_ => _.PressedBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush PressedBorderBrush
        {
            get => (Brush)this.GetValue(PressedBorderBrushProperty);
            set => this.SetValue(PressedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty DisabledBackgroundProperty = DPUtils.Register(_ => _.DisabledBackground, (d, e) => d.m_core.Repaint());
        public Brush DisabledBackground
        {
            get => (Brush)this.GetValue(DisabledBackgroundProperty);
            set => this.SetValue(DisabledBackgroundProperty, value);
        }

        public static readonly DependencyProperty DisabledForegroundProperty = DPUtils.Register(_ => _.DisabledForeground, (d, e) => d.m_core.Repaint());
        public Brush DisabledForeground
        {
            get => (Brush)this.GetValue(DisabledForegroundProperty);
            set => this.SetValue(DisabledForegroundProperty, value);
        }

        public static readonly DependencyProperty DisabledBorderBrushProperty = DPUtils.Register(_ => _.DisabledBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush DisabledBorderBrush
        {
            get => (Brush)this.GetValue(DisabledBorderBrushProperty);
            set => this.SetValue(DisabledBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedBackgroundProperty = DPUtils.Register(_ => _.CheckedBackground, (d, e) => d.m_core.Repaint());
        public Brush CheckedBackground
        {
            get => (Brush)this.GetValue(CheckedBackgroundProperty);
            set => this.SetValue(CheckedBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedForegroundProperty = DPUtils.Register(_ => _.CheckedForeground, (d, e) => d.m_core.Repaint());
        public Brush CheckedForeground
        {
            get => (Brush)this.GetValue(CheckedForegroundProperty);
            set => this.SetValue(CheckedForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedBorderBrushProperty = DPUtils.Register(_ => _.CheckedBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush CheckedBorderBrush
        {
            get => (Brush)this.GetValue(CheckedBorderBrushProperty);
            set => this.SetValue(CheckedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedPointerOverBackgroundProperty = DPUtils.Register(_ => _.CheckedPointerOverBackground, (d, e) => d.m_core.Repaint());
        public Brush CheckedPointerOverBackground
        {
            get => (Brush)this.GetValue(CheckedPointerOverBackgroundProperty);
            set => this.SetValue(CheckedPointerOverBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPointerOverForegroundProperty = DPUtils.Register(_ => _.CheckedPointerOverForeground, (d, e) => d.m_core.Repaint());
        public Brush CheckedPointerOverForeground
        {
            get => (Brush)this.GetValue(CheckedPointerOverForegroundProperty);
            set => this.SetValue(CheckedPointerOverForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPointerOverBorderBrushProperty = DPUtils.Register(_ => _.CheckedPointerOverBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush CheckedPointerOverBorderBrush
        {
            get => (Brush)this.GetValue(CheckedPointerOverBorderBrushProperty);
            set => this.SetValue(CheckedPointerOverBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedPressedBackgroundProperty = DPUtils.Register(_ => _.CheckedPressedBackground, (d, e) => d.m_core.Repaint());
        public Brush CheckedPressedBackground
        {
            get => (Brush)this.GetValue(CheckedPressedBackgroundProperty);
            set => this.SetValue(CheckedPressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPressedForegroundProperty = DPUtils.Register(_ => _.CheckedPressedForeground, (d, e) => d.m_core.Repaint());
        public Brush CheckedPressedForeground
        {
            get => (Brush)this.GetValue(CheckedPressedForegroundProperty);
            set => this.SetValue(CheckedPressedForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedPressedBorderBrushProperty = DPUtils.Register(_ => _.CheckedPressedBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush CheckedPressedBorderBrush
        {
            get => (Brush)this.GetValue(CheckedPressedBorderBrushProperty);
            set => this.SetValue(CheckedPressedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty CheckedDisabledBackgroundProperty = DPUtils.Register(_ => _.CheckedDisabledBackground, (d, e) => d.m_core.Repaint());
        public Brush CheckedDisabledBackground
        {
            get => (Brush)this.GetValue(CheckedDisabledBackgroundProperty);
            set => this.SetValue(CheckedDisabledBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedDisabledForegroundProperty = DPUtils.Register(_ => _.CheckedDisabledForeground, (d, e) => d.m_core.Repaint());
        public Brush CheckedDisabledForeground
        {
            get => (Brush)this.GetValue(CheckedDisabledForegroundProperty);
            set => this.SetValue(CheckedDisabledForegroundProperty, value);
        }

        public static readonly DependencyProperty CheckedDisabledBorderBrushProperty = DPUtils.Register(_ => _.CheckedDisabledBorderBrush, (d, e) => d.m_core.Repaint());
        public Brush CheckedDisabledBorderBrush
        {
            get => (Brush)this.GetValue(CheckedDisabledBorderBrushProperty);
            set => this.SetValue(CheckedDisabledBorderBrushProperty, value);
        }

        // ===========[ Properties ]===================================
        protected Border PART_Surface { get; private set; }
        protected Path PART_Shape { get; private set; }
        protected ContentPresenter PART_ContentPresenter { get; private set; }

        /// <summary>The core that resolves and paints this button's look</summary>
        internal AJutButtonCore Core => m_core;

        private static AJutButtonSlots Slots => g_slots ??= new AJutButtonSlots(
            new[]
            {
                NormalBackgroundProperty, NormalForegroundProperty, NormalBorderBrushProperty,
                PointerOverBackgroundProperty, PointerOverForegroundProperty, PointerOverBorderBrushProperty,
                PressedBackgroundProperty, PressedForegroundProperty, PressedBorderBrushProperty,
                DisabledBackgroundProperty, DisabledForegroundProperty, DisabledBorderBrushProperty,
                CheckedBackgroundProperty, CheckedForegroundProperty, CheckedBorderBrushProperty,
                CheckedPointerOverBackgroundProperty, CheckedPointerOverForegroundProperty, CheckedPointerOverBorderBrushProperty,
                CheckedPressedBackgroundProperty, CheckedPressedForegroundProperty, CheckedPressedBorderBrushProperty,
                CheckedDisabledBackgroundProperty, CheckedDisabledForegroundProperty, CheckedDisabledBorderBrushProperty,
            },
            PropagatedAccentColorProperty,
            IsGhostProperty,
            IsSymbolColoredProperty,
            CustomShapeProperty,
            CustomShapeStretchProperty,
            CustomShapeOutlineThicknessProperty
        );

        // ===========[ Public Interface Methods ]===================================
        protected override void OnApplyTemplate ()
        {
            // The framework hooks its own parts in its OnApplyTemplate, so let it run first
            base.OnApplyTemplate();

            this.PART_Surface = this.GetTemplateChild(nameof(PART_Surface)) as Border;
            this.PART_Shape = this.GetTemplateChild(nameof(PART_Shape)) as Path;
            this.PART_ContentPresenter = this.GetTemplateChild(nameof(PART_ContentPresenter)) as ContentPresenter;
            m_core.AttachTemplate(this.PART_Surface, this.PART_Shape, this.PART_ContentPresenter);
        }

        protected override Size MeasureOverride (Size availableSize) => m_core.MeasureCustomShape(availableSize, base.MeasureOverride(availableSize));

        /// <summary>
        /// The look state the button paints, given the one its IsEnabled, IsPointerOver and IsPressed settled in. A
        /// subclass can hold the button in one look (a theme preview showing pointer over beside the others, say) by
        /// answering it here, and calls <see cref="RefreshLook"/> when its answer changes. Clicking and checking are
        /// unaffected.
        /// </summary>
        protected virtual eManagedButtonState CoerceLookState (eManagedButtonState settled) => settled;

        /// <summary>Repaints the button's look, for a subclass whose <see cref="CoerceLookState"/> answer changed</summary>
        protected void RefreshLook () => m_core.Repaint();

        protected override void OnPointerEntered (PointerRoutedEventArgs e)
        {
            base.OnPointerEntered(e);
            m_core.RefreshFacts();
        }

        protected override void OnPointerExited (PointerRoutedEventArgs e)
        {
            base.OnPointerExited(e);
            m_core.RefreshFacts();
        }

        protected override void OnPointerPressed (PointerRoutedEventArgs e)
        {
            base.OnPointerPressed(e);
            m_core.RefreshFacts();
        }

        protected override void OnPointerReleased (PointerRoutedEventArgs e)
        {
            base.OnPointerReleased(e);
            m_core.RefreshFacts();
        }

        protected override void OnPointerCaptureLost (PointerRoutedEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            m_core.RefreshFacts();
        }

        protected override void OnPointerCanceled (PointerRoutedEventArgs e)
        {
            base.OnPointerCanceled(e);
            m_core.RefreshFacts();
        }

        // ===========[ IPaintsThemeFromCode Implementations ]===================================
        void IPaintsThemeFromCode.OnActualThemeChanged () => m_core.OnThemeChanged();
    }
}
