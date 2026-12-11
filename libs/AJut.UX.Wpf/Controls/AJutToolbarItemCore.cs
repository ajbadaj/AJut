namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Automation;
    using System.Windows.Controls;
    using System.Windows.Media;

    /// <summary>
    /// What an <see cref="AJutToolbar"/> needs from each of its items, whatever stock control the item is built on
    /// </summary>
    internal interface IAJutToolbarItem
    {
        /// <summary>The part every item kind shares</summary>
        AJutToolbarItemCore ToolbarItemCore { get; }

        /// <summary>Higher stays on the bar longer; always 0 for a separator</summary>
        int Priority { get; }

        /// <summary>True for a separator, which has no small look</summary>
        bool IsSeparator { get; }

        /// <summary>Whether the item has an icon to show; a separator has none</summary>
        bool HasIcon { get; }

        /// <summary>Whether the bar has made the item small, set by the bar</summary>
        bool IsSmall { get; set; }

        /// <summary>Shows the look for a size without changing IsSmall, so the bar can measure the item at that size</summary>
        void ShowSizeForMeasure (bool isSmall);
    }

    /// <summary>
    /// The part of an AJutToolbar item every button kind shares: the bar it is on, its last measured lengths, which look
    /// it shows (icon and label, icon only, or label only), and the label standing in as its tooltip and automation name
    /// while it is small.
    /// </summary>
    internal sealed class AJutToolbarItemCore
    {
        /// <summary>The template part that holds the item's icon</summary>
        public const string kIconPart = "PART_Icon";

        /// <summary>The template part that spaces the label from the icon while both show</summary>
        public const string kIconLabelGapPart = "PART_IconLabelGap";

        /// <summary>The template part that shows the item's label</summary>
        public const string kLabelPart = "PART_Label";

        private readonly Control m_item;

        // The tooltip and automation name this core set, so a value the app set is told apart and left alone
        private object m_appliedToolTip;
        private string m_appliedAutomationName;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarItemCore (Control item)
        {
            m_item = item;
        }

        // ===========[ Properties ]===================================
        /// <summary>The bar the item is on, or null</summary>
        public AJutToolbar Toolbar { get; set; }

        /// <summary>The item's last measured length along the bar at full size</summary>
        public double FullLength { get; private set; }

        /// <summary>The item's last measured length along the bar when small</summary>
        public double SmallLength { get; private set; }

        /// <summary>The item's last measured width with its label, which decides a vertical bar's labels</summary>
        public double FullWidth { get; private set; }

        /// <summary>The item's last measured size across the bar with its label removed, which the bar is never thinner than</summary>
        public double SmallThickness { get; private set; }

        /// <summary>
        /// Whether the item keeps an icon-sized slot before its label when it has no icon of its own, set by the bar before
        /// it measures: a vertical bar with any icon on it has every item keep one, so all its labels start in one column
        /// </summary>
        public bool KeepsIconSlot { get; set; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Keeps the lengths just measured. A measure can come back empty for an item that is not ready to show, so a 0
        /// keeps the last length instead.
        /// </summary>
        public void RememberLengths (double fullLength, double smallLength, double fullWidth, double smallThickness)
        {
            if (smallThickness > 0.0)
            {
                this.SmallThickness = smallThickness;
            }

            if (fullWidth > 0.0)
            {
                this.FullWidth = fullWidth;
            }

            if (fullLength > 0.0)
            {
                this.FullLength = fullLength;
            }

            if (smallLength > 0.0)
            {
                this.SmallLength = smallLength;
            }
        }

        /// <summary>
        /// Shows the look for a size: small is icon only, and an item with no icon keeps its label either way, after an
        /// empty icon slot while it <see cref="KeepsIconSlot"/>
        /// </summary>
        /// <remarks>
        /// The look is set on the template's parts here rather than through visual states, which is how the WinUI3 bar does
        /// it. A WPF visual state is a storyboard, and a storyboard's values land on the next animation tick, not when it
        /// begins, while the bar measures each item at both sizes inside one measure pass and needs the look in place
        /// before each measure. Setting the parts directly takes effect at once. The parts are named in each item's
        /// template (AJutToolbar.xaml), which still holds everything about how they look.
        /// </remarks>
        public void ShowLook (bool isSmall, object icon, string label)
        {
            m_item.ApplyTemplate();
            bool showsIcon = HasIcon(icon);
            bool showsLabel = !showsIcon || (!isSmall && !string.IsNullOrEmpty(label));

            // An empty slot is the icon part Hidden, which keeps its room and draws nothing
            bool showsEmptySlot = !showsIcon && this.KeepsIconSlot;
            Visibility iconVisibility = showsIcon ? Visibility.Visible : (showsEmptySlot ? Visibility.Hidden : Visibility.Collapsed);
            SetPartVisibility(m_item, kIconPart, iconVisibility);
            SetPartShown(m_item, kIconLabelGapPart, (showsIcon || showsEmptySlot) && showsLabel);
            SetPartShown(m_item, kLabelPart, showsLabel);
        }

        /// <summary>
        /// Shows or collapses a named part of a toolbar item's template, and marks every element from the part up to the
        /// item for measuring, so the item's next measure sees the change.
        /// </summary>
        /// <remarks>
        /// WPF measures an element again only when that element is itself marked, or is offered a different size. A part
        /// that changes its Visibility marks its parent, but the elements above that are marked only once the layout pass
        /// reaches them, so a measure of the item taken straight after, as the bar takes one, returns the size from before.
        /// </remarks>
        public static void SetPartShown (Control item, string partName, bool isShown) => SetPartVisibility(item, partName, isShown ? Visibility.Visible : Visibility.Collapsed);

        /// <summary>
        /// Sets a named part of a toolbar item's template to a visibility, Hidden included, and marks it for measuring as
        /// <see cref="SetPartShown"/> does
        /// </summary>
        public static void SetPartVisibility (Control item, string partName, Visibility visibility)
        {
            if (item.Template?.FindName(partName, item) is not UIElement part)
            {
                return;
            }

            if (part.Visibility == visibility)
            {
                return;
            }

            part.Visibility = visibility;
            for (DependencyObject above = VisualTreeHelper.GetParent(part); above != null; above = VisualTreeHelper.GetParent(above))
            {
                (above as UIElement)?.InvalidateMeasure();
                if (ReferenceEquals(above, item))
                {
                    break;
                }
            }
        }

        /// <summary>
        /// While the item is small with an icon, its label is its tooltip and its automation name, unless the app gave it
        /// either itself
        /// </summary>
        public void UpdateLabelStandIns (bool isSmall, object icon, string label)
        {
            // 1. The tooltip: the label while it is hidden, and nothing of ours otherwise
            object currentToolTip = m_item.ToolTip;
            if (currentToolTip == null || ReferenceEquals(currentToolTip, m_appliedToolTip))
            {
                bool isLabelHidden = isSmall && HasIcon(icon) && !string.IsNullOrEmpty(label);
                if (isLabelHidden)
                {
                    m_appliedToolTip = label;
                    m_item.ToolTip = label;
                }
                else if (currentToolTip != null)
                {
                    m_appliedToolTip = null;
                    m_item.ClearValue(FrameworkElement.ToolTipProperty);
                }
            }

            // 2. The automation name: the label, since the template's icon is not text automation can read
            string currentName = AutomationProperties.GetName(m_item);
            if (string.IsNullOrEmpty(currentName) || ReferenceEquals(currentName, m_appliedAutomationName))
            {
                m_appliedAutomationName = label;
                if (string.IsNullOrEmpty(label))
                {
                    m_item.ClearValue(AutomationProperties.NameProperty);
                }
                else
                {
                    AutomationProperties.SetName(m_item, label);
                }
            }
        }

        /// <summary>Tells the bar the item's length or priority may have changed</summary>
        public void NotifyLayoutChanged () => this.Toolbar?.InvalidateMeasure();

        /// <summary>Whether an item's Icon shows anything: text that is empty shows nothing, so it is no icon</summary>
        public static bool HasIcon (object icon) => icon is string text ? text.Length > 0 : icon != null;
    }
}
