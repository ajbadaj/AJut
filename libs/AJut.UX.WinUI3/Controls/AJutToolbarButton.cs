namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using DPUtils = AJut.UX.DPUtils<AJutToolbarButton>;

    /// <summary>
    /// A button on an <see cref="AJutToolbar"/>: an <see cref="AJutButton"/>, ghosted and symbol colored by default, that
    /// shows its <see cref="Icon"/> and <see cref="Label"/>, or only its icon while the bar has made it small (the label
    /// then becomes its tooltip). When the bar hides it, its overflow menu lists it by its label.
    /// </summary>
    public class AJutToolbarButton : AJutButton, IAJutToolbarItem
    {
        private readonly AJutToolbarItemCore m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarButton ()
        {
            this.DefaultStyleKey = typeof(AJutToolbarButton);
            m_toolbarCore = new AJutToolbarItemCore(this);

            // Its own property, so the callback lives exactly as long as the button and needs no unregister
            this.RegisterPropertyChangedCallback(VisibilityProperty, this.OnVisibilityChanged);
        }

        private void OnVisibilityChanged (DependencyObject sender, DependencyProperty property) => m_toolbarCore.NotifyLayoutChanged();

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty IconProperty = DPUtils.Register(_ => _.Icon, (d, e) => d.OnLabelOrIconChanged());
        /// <summary>
        /// The icon, shown at full size and when small: an IconSource (a SymbolIconSource for the Segoe symbols), an
        /// ImageSource (an SvgImageSource for an SVG), a Geometry (drawn in the item's text color), a Uri (an SVG when it ends
        /// in .svg, otherwise a bitmap), or text (a symbol font glyph, an emoji or a word, each drawn in its own font, see
        /// IconText). Anything else is drawn by <see cref="IconTemplate"/>. The overflow menu shows every
        /// kind as well, a templated icon drawn by its IconTemplate.
        /// </summary>
        public object Icon
        {
            get => this.GetValue(IconProperty);
            set => this.SetValue(IconProperty, value);
        }

        public static readonly DependencyProperty IconTemplateProperty = DPUtils.Register(_ => _.IconTemplate, (d, e) => d.m_toolbarCore.NotifyLayoutChanged());
        /// <summary>Draws <see cref="Icon"/>, whatever it is, in place of the look its type gets</summary>
        public DataTemplate IconTemplate
        {
            get => (DataTemplate)this.GetValue(IconTemplateProperty);
            set => this.SetValue(IconTemplateProperty, value);
        }

        public static readonly DependencyProperty LabelProperty = DPUtils.Register(_ => _.Label, (d, e) => d.OnLabelOrIconChanged());
        /// <summary>The label, shown beside the icon at full size, and as the tooltip and overflow menu entry otherwise</summary>
        public string Label
        {
            get => (string)this.GetValue(LabelProperty);
            set => this.SetValue(LabelProperty, value);
        }

        public static readonly DependencyProperty PriorityProperty = DPUtils.Register(_ => _.Priority, (d, e) => d.m_toolbarCore.NotifyLayoutChanged());
        /// <summary>Higher stays on the bar longer: the lowest hides first, and among equals the one nearest the bar's end</summary>
        public int Priority
        {
            get => (int)this.GetValue(PriorityProperty);
            set => this.SetValue(PriorityProperty, value);
        }

        public static readonly DependencyProperty InitialsProperty = DPUtils.Register(_ => _.Initials, (d, e) => d.OnLabelOrIconChanged());
        /// <summary>
        /// The initials shown in place of the label once the bar makes this item small, when it has no icon and the bar's
        /// LabelOnlyShrinkEffect is Initials. Null, the default, takes the first letter of each word of the label.
        /// </summary>
        public string Initials
        {
            get => (string)this.GetValue(InitialsProperty);
            set => this.SetValue(InitialsProperty, value);
        }

        public static readonly DependencyProperty IsSmallProperty = DPUtils.Register(_ => _.IsSmall, (d, e) => d.ShowCurrentLook());
        /// <summary>
        /// Whether the bar has made this button small: icon only, or with no icon its label
        /// shrunk (see AJutToolbar.LabelOnlyShrinkEffect), with its label as the tooltip. Set by the bar.
        /// </summary>
        public bool IsSmall
        {
            get => (bool)this.GetValue(IsSmallProperty);
            internal set => this.SetValue(IsSmallProperty, value);
        }

        // ===========[ Properties ]===================================
        AJutToolbarItemCore IAJutToolbarItem.ToolbarItemCore => m_toolbarCore;
        bool IAJutToolbarItem.IsSeparator => false;
        bool IAJutToolbarItem.HasIcon => AJutToolbarItemCore.HasIcon(this.Icon);
        bool IAJutToolbarItem.IsSmall
        {
            get => this.IsSmall;
            set => this.IsSmall = value;
        }

        // ===========[ Public Interface Methods ]===================================
        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();
            m_toolbarCore.TakeTemplateParts(
                this.GetTemplateChild(AJutToolbarItemCore.kRootPart) as FrameworkElement,
                this.GetTemplateChild(AJutToolbarItemCore.kLabelPart) as TextBlock
            );
            this.ShowCurrentLook();
        }

        void IAJutToolbarItem.ShowLook (bool isSmall, bool isForMeasure) => m_toolbarCore.ShowLook(isSmall, isForMeasure, this.Icon, this.Label, this.Initials);

        void IAJutToolbarItem.MeasureShrunkLabel () => m_toolbarCore.MeasureShrunkLabel(this.Icon, this.Label);

        /// <summary>
        /// Clicks the button for its entry in the bar's overflow menu: Click and Command, as a press would. A disabled
        /// button clicks nothing.
        /// </summary>
        /// <remarks>
        /// ButtonBase raises Click only from inside the framework, so this goes through the button's own automation peer,
        /// whose Invoke raises Click once and runs Command. Invoke throws on a disabled button, a Command that cannot
        /// execute included, so IsEnabled is checked first. See debug fact winui3-raise-click-from-code.
        /// </remarks>
        /// <returns>Whether the click was raised</returns>
        internal bool ClickFromOverflowMenu ()
        {
            if (!this.IsEnabled)
            {
                return false;
            }

            if (FrameworkElementAutomationPeer.CreatePeerForElement(this) is not IInvokeProvider invoke)
            {
                return false;
            }

            invoke.Invoke();
            return true;
        }

        // ===========[ Helper Methods ]===================================
        private void OnLabelOrIconChanged ()
        {
            this.ShowCurrentLook();
            m_toolbarCore.NotifyLayoutChanged();
        }

        private void ShowCurrentLook ()
        {
            m_toolbarCore.ShowLook(this.IsSmall, false, this.Icon, this.Label, this.Initials);
            m_toolbarCore.UpdateLabelStandIns(this.IsSmall, this.Label);
        }
    }
}
