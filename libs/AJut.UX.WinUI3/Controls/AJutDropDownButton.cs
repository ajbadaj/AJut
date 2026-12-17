namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using Windows.UI;
    using DPUtils = AJut.UX.DPUtils<AJutDropDownButton>;

    /// <summary>
    /// A DropDownButton in the AJut button family: <see cref="AJutButton"/>'s per state brushes, accent, ghost and symbol
    /// look, with the stock drop down chevron, which takes the content's color in every state. It stays a stock
    /// DropDownButton, so its Flyout opens as usual. WinUI3 only; it has no custom shape.
    /// </summary>
    /// <remarks>
    /// Unset slots take the stock Button keys, which is what the stock DropDownButton takes.
    /// </remarks>
    [TemplatePart(Name = nameof(PART_Surface), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_ContentPresenter), Type = typeof(ContentPresenter))]
    public class AJutDropDownButton : DropDownButton, IPaintsThemeFromCode
    {
        private static AJutButtonSlots g_slots;
        private readonly AJutButtonCore m_core;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutDropDownButton ()
        {
            this.DefaultStyleKey = typeof(AJutDropDownButton);

            // DropDownButton is one of WinUI's lifted controls (it lives in Microsoft.UI.Xaml.Controls.dll, not the core
            //  Microsoft.ui.xaml.dll), and its constructor points DefaultStyleResourceUri at that library's own generic.xaml
            //  (SetDefaultStyleKeyWorker in https://github.com/microsoft/microsoft-ui-xaml/blob/main/controls/dev/dll/XamlControlsResources.cpp).
            //  A subclass inherits that uri, so its default style is looked up in WinUI's file, never found, and the button
            //  shows the stock template with none of the AJut parts. Clearing it gives the ordinary lookup every other AJut
            //  control gets, from this library's Themes/Generic.xaml. Only a subclass of a lifted control needs this; one of a
            //  core control (Button, ToggleButton, HyperlinkButton) never had a uri set.
            this.DefaultStyleResourceUri = null;
            m_core = new AJutButtonCore(this, Slots, this.CoerceLookState);
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty PropagatedAccentColorProperty = DPUtils.Register(_ => _.PropagatedAccentColor, (d, e) => d.m_core.OnAccentChanged());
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

        public static readonly DependencyProperty IsGhostProperty = DPUtils.Register(_ => _.IsGhost, (d, e) => d.m_core.Repaint());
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

        public static readonly DependencyProperty IsSymbolColoredProperty = DPUtils.Register(_ => _.IsSymbolColored, (d, e) => d.m_core.Repaint());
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

        // ===========[ Properties ]===================================
        protected Border PART_Surface { get; private set; }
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
            // The framework hooks its own parts in its OnApplyTemplate, so let it run first
            base.OnApplyTemplate();

            this.PART_Surface = this.GetTemplateChild(nameof(PART_Surface)) as Border;
            this.PART_ContentPresenter = this.GetTemplateChild(nameof(PART_ContentPresenter)) as ContentPresenter;
            m_core.AttachTemplate(this.PART_Surface, null, this.PART_ContentPresenter);
        }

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
