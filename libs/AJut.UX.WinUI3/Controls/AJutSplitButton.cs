namespace AJut.UX.Controls
{
    using System.Linq;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.UI;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media;
    using Windows.UI;
    using DPUtils = AJut.UX.DPUtils<AJutSplitButton>;

    /// <summary>
    /// A SplitButton in the AJut button family: <see cref="AJutButton"/>'s per state brushes, accent, ghost and symbol
    /// look, painted on each half for that half's own state. It stays a stock SplitButton, so the primary half runs Click
    /// and Command and the secondary half opens its Flyout as usual. WinUI3 only; it has no custom shape.
    /// </summary>
    /// <remarks>
    /// A SplitButton is not a ButtonBase: it has no IsPressed or IsPointerOver of its own, and it names one visual state for
    /// the whole control (PrimaryPointerOver, SecondaryPressed, FlyoutOpen and the rest). So rather than a look state of
    /// its own, each half takes the state the framework's split state gives it
    /// (<see cref="ManagedButtonRules.TryParseSplitButtonVisualState"/>), and paints from the same slots and the same
    /// resolution every AJut button uses (<see cref="AJutButtonCore.ResolveBrushes"/>). The template declares the
    /// CommonStates states empty so CurrentStateChanged fires, and nothing it paints is TemplateBound.
    /// </remarks>
    [TemplatePart(Name = nameof(PART_Root), Type = typeof(Grid))]
    [TemplatePart(Name = nameof(PART_PrimarySurface), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_SecondarySurface), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_Divider), Type = typeof(Border))]
    [TemplatePart(Name = kPrimaryButtonPart, Type = typeof(Button))]
    [TemplatePart(Name = kSecondaryButtonPart, Type = typeof(Button))]
    [TemplateVisualState(Name = "Normal", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "Disabled", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "FlyoutOpen", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "TouchPressed", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "PrimaryPointerOver", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "PrimaryPressed", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "SecondaryPointerOver", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "SecondaryPressed", GroupName = "CommonStates")]
    public class AJutSplitButton : SplitButton, IPaintsThemeFromCode
    {
        private const string kCommonStatesGroup = "CommonStates";

        // The stock SplitButton finds its two halves by these names, so they keep them rather than taking PART_ names
        private const string kPrimaryButtonPart = "PrimaryButton";
        private const string kSecondaryButtonPart = "SecondaryButton";

        private static AJutButtonSlots g_slots;
        private readonly AJutButtonCore m_core;
        private VisualStateGroup m_commonStates;
        private ManagedButtonRules.SplitHalves m_halves = new ManagedButtonRules.SplitHalves(eManagedButtonState.Normal, eManagedButtonState.Normal, false);
        private SolidColorBrush m_transparent;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutSplitButton ()
        {
            this.DefaultStyleKey = typeof(AJutSplitButton);

            // SplitButton is a lifted control, like DropDownButton: see AJutDropDownButton's constructor for why
            this.DefaultStyleResourceUri = null;

            // The core repaints the halves itself when the theme, the high contrast setting or the Foreground changes
            m_core = new AJutButtonCore(this, Slots, repaintOwner: this.RepaintHalves);
        }

        // ===========[ Events ]===================================
        private void OnCommonStateChanged (object sender, VisualStateChangedEventArgs e)
        {
            if (!ManagedButtonRules.TryParseSplitButtonVisualState(e.NewState?.Name, out m_halves))
            {
                m_halves = new ManagedButtonRules.SplitHalves(eManagedButtonState.Normal, eManagedButtonState.Normal, false);
            }

            this.RepaintHalves();
        }

        private void OnAccentChanged ()
        {
            m_core.OnAccentChanged();
            this.RepaintHalves();
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty PropagatedAccentColorProperty = DPUtils.Register(_ => _.PropagatedAccentColor, (d, e) => d.OnAccentChanged());
        /// <summary>
        /// An optional accent. Left at its default, a color with no alpha, there is none, and every slot not set by hand takes
        /// its theme default. Set, every slot it drives and that is not set by hand comes from the palette derived from it
        /// (<see cref="InteractiveSurfaceColors.BuildFromAccent"/>): every state of the button.
        /// </summary>
        public Color PropagatedAccentColor
        {
            get => (Color)this.GetValue(PropagatedAccentColorProperty);
            set => this.SetValue(PropagatedAccentColorProperty, value);
        }

        public static readonly DependencyProperty IsGhostProperty = DPUtils.Register(_ => _.IsGhost, (d, e) => d.RepaintHalves());
        /// <summary>
        /// When true, the button draws no background and no border while it rests (normal or disabled), and draws
        /// as usual once it is pointed at or pressed: it reads as part of whatever is behind it until it is used. At rest its text is
        /// the theme text, or its own Foreground when an accent is set, since the accent's text was picked to read on the accent.
        /// </summary>
        public bool IsGhost
        {
            get => (bool)this.GetValue(IsGhostProperty);
            set => this.SetValue(IsGhostProperty, value);
        }

        public static readonly DependencyProperty IsSymbolColoredProperty = DPUtils.Register(_ => _.IsSymbolColored, (d, e) => d.RepaintHalves());
        /// <summary>
        /// When true, every slot not set by hand and not driven by the accent takes the symbol look instead of the stock button
        /// look: only the content shows at rest, and the primary highlight fills it under the pointer and pressed.
        /// For glyph and icon buttons. Never switched on by itself.
        /// </summary>
        public bool IsSymbolColored
        {
            get => (bool)this.GetValue(IsSymbolColoredProperty);
            set => this.SetValue(IsSymbolColoredProperty, value);
        }

        // The per state slots. Where each one's brush comes from is AJutButtonCore's to say: set by hand wins, then the
        //  accent, then a Style's value, then the theme key for the look.
        public static readonly DependencyProperty NormalBackgroundProperty = DPUtils.Register(_ => _.NormalBackground, (d, e) => d.RepaintHalves());
        public Brush NormalBackground
        {
            get => (Brush)this.GetValue(NormalBackgroundProperty);
            set => this.SetValue(NormalBackgroundProperty, value);
        }

        public static readonly DependencyProperty NormalForegroundProperty = DPUtils.Register(_ => _.NormalForeground, (d, e) => d.RepaintHalves());
        public Brush NormalForeground
        {
            get => (Brush)this.GetValue(NormalForegroundProperty);
            set => this.SetValue(NormalForegroundProperty, value);
        }

        public static readonly DependencyProperty NormalBorderBrushProperty = DPUtils.Register(_ => _.NormalBorderBrush, (d, e) => d.RepaintHalves());
        public Brush NormalBorderBrush
        {
            get => (Brush)this.GetValue(NormalBorderBrushProperty);
            set => this.SetValue(NormalBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PointerOverBackgroundProperty = DPUtils.Register(_ => _.PointerOverBackground, (d, e) => d.RepaintHalves());
        public Brush PointerOverBackground
        {
            get => (Brush)this.GetValue(PointerOverBackgroundProperty);
            set => this.SetValue(PointerOverBackgroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverForegroundProperty = DPUtils.Register(_ => _.PointerOverForeground, (d, e) => d.RepaintHalves());
        public Brush PointerOverForeground
        {
            get => (Brush)this.GetValue(PointerOverForegroundProperty);
            set => this.SetValue(PointerOverForegroundProperty, value);
        }

        public static readonly DependencyProperty PointerOverBorderBrushProperty = DPUtils.Register(_ => _.PointerOverBorderBrush, (d, e) => d.RepaintHalves());
        public Brush PointerOverBorderBrush
        {
            get => (Brush)this.GetValue(PointerOverBorderBrushProperty);
            set => this.SetValue(PointerOverBorderBrushProperty, value);
        }

        public static readonly DependencyProperty PressedBackgroundProperty = DPUtils.Register(_ => _.PressedBackground, (d, e) => d.RepaintHalves());
        public Brush PressedBackground
        {
            get => (Brush)this.GetValue(PressedBackgroundProperty);
            set => this.SetValue(PressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty PressedForegroundProperty = DPUtils.Register(_ => _.PressedForeground, (d, e) => d.RepaintHalves());
        public Brush PressedForeground
        {
            get => (Brush)this.GetValue(PressedForegroundProperty);
            set => this.SetValue(PressedForegroundProperty, value);
        }

        public static readonly DependencyProperty PressedBorderBrushProperty = DPUtils.Register(_ => _.PressedBorderBrush, (d, e) => d.RepaintHalves());
        public Brush PressedBorderBrush
        {
            get => (Brush)this.GetValue(PressedBorderBrushProperty);
            set => this.SetValue(PressedBorderBrushProperty, value);
        }

        public static readonly DependencyProperty DisabledBackgroundProperty = DPUtils.Register(_ => _.DisabledBackground, (d, e) => d.RepaintHalves());
        public Brush DisabledBackground
        {
            get => (Brush)this.GetValue(DisabledBackgroundProperty);
            set => this.SetValue(DisabledBackgroundProperty, value);
        }

        public static readonly DependencyProperty DisabledForegroundProperty = DPUtils.Register(_ => _.DisabledForeground, (d, e) => d.RepaintHalves());
        public Brush DisabledForeground
        {
            get => (Brush)this.GetValue(DisabledForegroundProperty);
            set => this.SetValue(DisabledForegroundProperty, value);
        }

        public static readonly DependencyProperty DisabledBorderBrushProperty = DPUtils.Register(_ => _.DisabledBorderBrush, (d, e) => d.RepaintHalves());
        public Brush DisabledBorderBrush
        {
            get => (Brush)this.GetValue(DisabledBorderBrushProperty);
            set => this.SetValue(DisabledBorderBrushProperty, value);
        }

        // ===========[ Properties ]===================================
        protected Grid PART_Root { get; private set; }
        protected Border PART_PrimarySurface { get; private set; }
        protected Border PART_SecondarySurface { get; private set; }
        protected Border PART_Divider { get; private set; }
        protected Button PART_PrimaryButton { get; private set; }
        protected Button PART_SecondaryButton { get; private set; }

        private static AJutButtonSlots Slots => g_slots ??= new AJutButtonSlots(
            new[]
            {
                NormalBackgroundProperty, NormalForegroundProperty, NormalBorderBrushProperty,
                PointerOverBackgroundProperty, PointerOverForegroundProperty, PointerOverBorderBrushProperty,
                PressedBackgroundProperty, PressedForegroundProperty, PressedBorderBrushProperty,
                DisabledBackgroundProperty, DisabledForegroundProperty, DisabledBorderBrushProperty,
            },
            PropagatedAccentColorProperty,
            IsGhostProperty,
            IsSymbolColoredProperty,
            null,
            null,
            null
        );

        // ===========[ Public Interface Methods ]===================================
        protected override void OnApplyTemplate ()
        {
            // SplitButton hooks its two halves and drives its opening GoToState in its own OnApplyTemplate, so let it run first
            base.OnApplyTemplate();

            if (m_commonStates != null)
            {
                m_commonStates.CurrentStateChanged -= this.OnCommonStateChanged;
            }

            this.PART_Root = this.GetTemplateChild(nameof(PART_Root)) as Grid;
            this.PART_PrimarySurface = this.GetTemplateChild(nameof(PART_PrimarySurface)) as Border;
            this.PART_SecondarySurface = this.GetTemplateChild(nameof(PART_SecondarySurface)) as Border;
            this.PART_Divider = this.GetTemplateChild(nameof(PART_Divider)) as Border;
            this.PART_PrimaryButton = this.GetTemplateChild(kPrimaryButtonPart) as Button;
            this.PART_SecondaryButton = this.GetTemplateChild(kSecondaryButtonPart) as Button;

            m_commonStates = this.PART_Root == null
                ? null
                : VisualStateManager.GetVisualStateGroups(this.PART_Root).FirstOrDefault(group => group.Name == kCommonStatesGroup);

            if (m_commonStates != null)
            {
                m_commonStates.CurrentStateChanged -= this.OnCommonStateChanged;
                m_commonStates.CurrentStateChanged += this.OnCommonStateChanged;
            }

            if (!ManagedButtonRules.TryParseSplitButtonVisualState(m_commonStates?.CurrentState?.Name, out m_halves))
            {
                eManagedButtonState rest = this.IsEnabled ? eManagedButtonState.Normal : eManagedButtonState.Disabled;
                m_halves = new ManagedButtonRules.SplitHalves(rest, rest, false);
            }

            this.RepaintHalves();
        }

        // ===========[ IPaintsThemeFromCode Implementations ]===================================
        void IPaintsThemeFromCode.OnActualThemeChanged () => m_core.OnThemeChanged();

        // ===========[ Helper Methods ]===================================
        /// <summary>Re-resolves and re-paints both halves for their current states</summary>
        private void RepaintHalves ()
        {
            if ((this.PART_PrimarySurface == null) || (this.PART_SecondarySurface == null))
            {
                return;
            }

            bool primaryDrawn = ManagedButtonRules.DrawsSurface(m_halves.Primary, false, this.IsGhost);
            bool secondaryDrawn = ManagedButtonRules.DrawsSurface(m_halves.Secondary, false, this.IsGhost);
            ManagedSurfaceBrushes primary = m_core.ResolveBrushes(m_halves.Primary, false);
            ManagedSurfaceBrushes secondary = m_core.ResolveBrushes(m_halves.Secondary, false);

            this.PART_PrimarySurface.Background = primary.Background;
            this.PART_PrimarySurface.BorderBrush = primary.Border;
            this.PART_SecondarySurface.Background = secondary.Background;
            this.PART_SecondarySurface.BorderBrush = secondary.Border;

            if (this.PART_Divider != null)
            {
                // The divider is the border between the halves, so it takes the border of a half that is drawn
                this.PART_Divider.Background = primaryDrawn
                    ? primary.Border
                    : (secondaryDrawn ? secondary.Border : this.GetTransparent());
            }

            if (this.PART_PrimaryButton != null)
            {
                this.PART_PrimaryButton.Foreground = primary.Foreground;
            }

            if (this.PART_SecondaryButton != null)
            {
                this.PART_SecondaryButton.Foreground = secondary.Foreground;
            }
        }

        // Transparent, never null: a null background stops a half taking the pointer over its padding
        private SolidColorBrush GetTransparent () => m_transparent ??= new SolidColorBrush(Colors.Transparent);
    }
}
