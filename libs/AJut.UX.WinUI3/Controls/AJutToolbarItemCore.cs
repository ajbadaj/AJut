namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation;
    using Microsoft.UI.Xaml.Controls;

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
        private const string kIconAndLabelState = "IconAndLabel";
        private const string kIconOnlyState = "IconOnly";
        private const string kLabelOnlyState = "LabelOnly";
        private const string kIconSlotAndLabelState = "IconSlotAndLabel";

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
        /// Keeps the lengths just measured. A hidden item is off the tree, where a measure can come back empty, so a 0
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
        public void ShowLook (bool isSmall, object icon, string label)
        {
            string state = this.KeepsIconSlot ? kIconSlotAndLabelState : kLabelOnlyState;
            if (HasIcon(icon))
            {
                state = (isSmall || string.IsNullOrEmpty(label)) ? kIconOnlyState : kIconAndLabelState;
            }

            VisualStateManager.GoToState(m_item, state, false);
        }

        /// <summary>
        /// While the item is small with an icon, its label is its tooltip and its automation name, unless the app gave it
        /// either itself
        /// </summary>
        public void UpdateLabelStandIns (bool isSmall, object icon, string label)
        {
            // 1. The tooltip: the label while it is hidden, and nothing of ours otherwise
            object currentToolTip = ToolTipService.GetToolTip(m_item);
            if (currentToolTip == null || ReferenceEquals(currentToolTip, m_appliedToolTip))
            {
                bool isLabelHidden = isSmall && HasIcon(icon) && !string.IsNullOrEmpty(label);
                if (isLabelHidden)
                {
                    m_appliedToolTip = label;
                    ToolTipService.SetToolTip(m_item, label);
                }
                else if (currentToolTip != null)
                {
                    m_appliedToolTip = null;
                    m_item.ClearValue(ToolTipService.ToolTipProperty);
                }
            }

            // 2. The automation name: the label, since the template's content is hidden from automation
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
