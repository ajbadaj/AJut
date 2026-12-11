namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using DPUtils = AJut.UX.DPUtils<AJutToolbarDropDownButton>;

    /// <summary>
    /// A drop down on an <see cref="AJutToolbar"/>: a <see cref="PopupMenuButton"/>, ghosted and symbol colored by default,
    /// that shows its <see cref="Icon"/>, <see cref="Label"/> and chevron, or only its icon and chevron while the bar has made
    /// it small (the label then becomes its tooltip). When the bar hides it, its overflow menu lists it as a submenu of its
    /// <see cref="PopupMenuButton.MenuItems"/>.
    /// </summary>
    public class AJutToolbarDropDownButton : PopupMenuButton, IAJutToolbarItem
    {
        private readonly AJutToolbarItemCore m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarDropDownButton ()
        {
            this.DefaultStyleKey = typeof(AJutToolbarDropDownButton);
            m_toolbarCore = new AJutToolbarItemCore(this);

            // Its own property, so the callback lives exactly as long as the drop down and needs no unregister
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
        /// <summary>The label, shown beside the icon at full size, and as the tooltip and overflow submenu otherwise</summary>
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

        public static readonly DependencyProperty IsSmallProperty = DPUtils.Register(_ => _.IsSmall, (d, e) => d.ShowCurrentLook());
        /// <summary>Whether the bar has made this drop down small: icon and chevron, with its label as the tooltip. Set by the bar.</summary>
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
            this.ShowCurrentLook();
        }

        void IAJutToolbarItem.ShowSizeForMeasure (bool isSmall) => m_toolbarCore.ShowLook(isSmall, this.Icon, this.Label);

        // ===========[ Helper Methods ]===================================
        private void OnLabelOrIconChanged ()
        {
            this.ShowCurrentLook();
            m_toolbarCore.NotifyLayoutChanged();
        }

        private void ShowCurrentLook ()
        {
            m_toolbarCore.ShowLook(this.IsSmall, this.Icon, this.Label);
            m_toolbarCore.UpdateLabelStandIns(this.IsSmall, this.Icon, this.Label);
        }
    }
}
