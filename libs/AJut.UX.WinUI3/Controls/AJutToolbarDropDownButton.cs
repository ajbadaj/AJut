namespace AJut.UX.Controls
{
    using System.Collections.Generic;
    using System.Collections.Specialized;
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

        // The menu items given this drop down's DataContext, and the one they were last given (see ShareDataContextWithMenuItems)
        private List<MenuFlyoutItemBase> m_itemsSharingDataContext = new List<MenuFlyoutItemBase>();
        private object m_sharedDataContext;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarDropDownButton ()
        {
            this.DefaultStyleKey = typeof(AJutToolbarDropDownButton);
            m_toolbarCore = new AJutToolbarItemCore(this);

            // Its own properties and collection, so these live exactly as long as the drop down and need no unregister
            this.RegisterPropertyChangedCallback(VisibilityProperty, this.OnVisibilityChanged);
            this.DataContextChanged += this.OnDataContextChanged;
            this.MenuItems.CollectionChanged += this.OnMenuItemsChanged;
        }

        private void OnDataContextChanged (FrameworkElement sender, DataContextChangedEventArgs e) => this.KeepSharingDataContext();

        private void OnMenuItemsChanged (object sender, NotifyCollectionChangedEventArgs e) => this.KeepSharingDataContext();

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
        /// Whether the bar has made this drop down small: icon and chevron, or with no icon its label shrunk and the chevron
        /// (see AJutToolbar.LabelOnlyShrinkEffect), with its label as the tooltip. Set by the bar.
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
        /// Gives each of the drop down's menu items its DataContext, submenus included, so what they bind through it (a
        /// Command, a Text, a Visibility) is there for the bar's overflow menu to copy and pick
        /// </summary>
        /// <remarks>
        /// A menu item sits in no tree until its menu first opens, and only then inherits the DataContext of the button that
        /// opened it. While the drop down is hidden its own menu cannot open, so its items' bindings would have nothing to
        /// find. Each is given the value it would inherit, and from then on the drop down passes on every change to it. That
        /// is by hand because WinUI3 does not tell a binding to another element's DataContext when an inherited one changes,
        /// only the DataContextChanged event. An item the app gave a DataContext of its own keeps it.
        /// </remarks>
        internal void ShareDataContextWithMenuItems ()
        {
            object previous = m_sharedDataContext;
            List<MenuFlyoutItemBase> previousItems = m_itemsSharingDataContext;
            m_sharedDataContext = this.DataContext;
            m_itemsSharingDataContext = new List<MenuFlyoutItemBase>();
            this.ShareDataContextWith(this.MenuItems, previousItems, previous);

            // An item that has left the drop down goes back to inheriting
            foreach (MenuFlyoutItemBase item in previousItems)
            {
                if (!m_itemsSharingDataContext.Contains(item) && Equals(item.ReadLocalValue(DataContextProperty), previous))
                {
                    item.ClearValue(DataContextProperty);
                }
            }
        }

        // ===========[ Helper Methods ]===================================
        private void ShareDataContextWith (IEnumerable<MenuFlyoutItemBase> items, List<MenuFlyoutItemBase> previousItems, object previous)
        {
            foreach (MenuFlyoutItemBase item in items)
            {
                object current = item.ReadLocalValue(DataContextProperty);
                if (current == DependencyProperty.UnsetValue || (previousItems.Contains(item) && Equals(current, previous)))
                {
                    item.DataContext = m_sharedDataContext;
                    m_itemsSharingDataContext.Add(item);
                }

                if (item is MenuFlyoutSubItem submenu)
                {
                    this.ShareDataContextWith(submenu.Items, previousItems, previous);
                }
            }
        }

        private void KeepSharingDataContext ()
        {
            if (m_itemsSharingDataContext.Count > 0)
            {
                this.ShareDataContextWithMenuItems();
            }
        }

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
