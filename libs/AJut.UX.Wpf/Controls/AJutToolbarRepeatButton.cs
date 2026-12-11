namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;
    using DPUtils = AJut.UX.DPUtils<AJutToolbarRepeatButton>;

    /// <summary>
    /// A repeat button on an <see cref="AJutToolbar"/>: an <see cref="AJutRepeatButton"/>, which clicks on the press and
    /// again and again while it is held, ghosted and symbol colored by default. It shows its <see cref="Icon"/> and
    /// <see cref="Label"/>, or only its icon while the bar has made it small (the label then becomes its tooltip), the way
    /// <see cref="AJutToolbarButton"/> does. When the bar hides it, its overflow menu lists it by its label, and picking that
    /// entry clicks it once, since a menu entry cannot be held.
    /// </summary>
    [TemplatePart(Name = AJutToolbarItemCore.kRootPart, Type = typeof(FrameworkElement))]
    [TemplatePart(Name = AJutToolbarItemCore.kIconPart, Type = typeof(UIElement))]
    [TemplatePart(Name = AJutToolbarItemCore.kIconLabelGapPart, Type = typeof(UIElement))]
    [TemplatePart(Name = AJutToolbarItemCore.kLabelPart, Type = typeof(TextBlock))]
    public class AJutToolbarRepeatButton : AJutRepeatButton, IAJutToolbarItem
    {
        private readonly AJutToolbarItemCore m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutToolbarRepeatButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutToolbarRepeatButton), new FrameworkPropertyMetadata(typeof(AJutToolbarRepeatButton)));
        }

        public AJutToolbarRepeatButton ()
        {
            m_toolbarCore = new AJutToolbarItemCore(this);
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty IconProperty = DPUtils.Register(_ => _.Icon, (d, e) => d.OnLabelOrIconChanged());
        /// <summary>
        /// The icon, shown at full size and when small: an ImageSource, an SvgSource, a Geometry (drawn in the item's text
        /// color), a Uri (an SVG when it ends in .svg, otherwise a bitmap), or text (a symbol font glyph, an emoji or a word,
        /// each drawn in its own font, see IconText). Anything else is drawn by <see cref="IconTemplate"/>. The overflow
        /// menu shows each of these too.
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

        private static readonly DependencyPropertyKey IsSmallPropertyKey = DPUtils.RegisterReadOnly(_ => _.IsSmall, (d, e) => d.ShowCurrentLook());
        public static readonly DependencyProperty IsSmallProperty = IsSmallPropertyKey.DependencyProperty;
        /// <summary>
        /// Whether the bar has made this button small: icon only, or with no icon its label
        /// shrunk (see AJutToolbar.LabelOnlyShrinkEffect), with its label as the tooltip. Set by the bar.
        /// </summary>
        public bool IsSmall
        {
            get => (bool)this.GetValue(IsSmallProperty);
            private set => this.SetValue(IsSmallPropertyKey, value);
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
        public override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();
            this.ShowCurrentLook();
        }

        void IAJutToolbarItem.ShowLook (bool isSmall, bool isForMeasure) => m_toolbarCore.ShowLook(isSmall, isForMeasure, this.Icon, this.Label, this.Initials);

        void IAJutToolbarItem.MeasureShrunkLabel () => m_toolbarCore.MeasureShrunkLabel(this.Icon, this.Label);

        /// <summary>
        /// Clicks the button once for its entry in the bar's overflow menu: Click and Command, as a press would, with no
        /// repeats to follow. A disabled button clicks nothing.
        /// </summary>
        /// <returns>Whether the click was raised</returns>
        internal bool ClickFromOverflowMenu ()
        {
            // A Command that cannot execute disables the button too
            if (!this.IsEnabled)
            {
                return false;
            }

            this.OnClick();
            return true;
        }

        protected override void OnPropertyChanged (DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == VisibilityProperty)
            {
                m_toolbarCore.NotifyLayoutChanged();
            }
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
