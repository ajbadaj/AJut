namespace AJut.UX.Controls
{
    using System;
    using System.Windows;
    using System.Windows.Automation;
    using System.Windows.Controls;
    using System.Windows.Data;
    using System.Windows.Media;
    using AJut.UX.Theming;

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

        /// <summary>
        /// Shows the look for a size without changing IsSmall. For a measure, a label-only item's shrunk label takes only
        /// the least room it may have, so the bar learns the item's smallest size.
        /// </summary>
        void ShowLook (bool isSmall, bool isForMeasure);

        /// <summary>Measures what a label-only item's shrunk label sits in, which the item's look uses (see AJutToolbarItemCore.MeasureShrunkLabel)</summary>
        void MeasureShrunkLabel ();
    }

    /// <summary>
    /// The part of an AJutToolbar item every button kind shares: the bar it is on, its last measured lengths, which look
    /// it shows (icon and label, icon only, label only, or a label-only item's shrunk label), and the label standing in as
    /// its tooltip and automation name while it is small.
    /// </summary>
    internal sealed class AJutToolbarItemCore
    {
        /// <summary>The template part every other part sits in, which holds the item's least size</summary>
        public const string kRootPart = "PART_Root";

        /// <summary>The template part that holds the item's icon</summary>
        public const string kIconPart = "PART_Icon";

        /// <summary>The template part that spaces the label from the icon while both show</summary>
        public const string kIconLabelGapPart = "PART_IconLabelGap";

        /// <summary>The template part that shows the item's label, its text set by this core</summary>
        public const string kLabelPart = "PART_Label";

        private readonly Control m_item;

        // The tooltip and automation name this core set, so a value the app set is told apart and left alone
        private object m_appliedToolTip;
        private string m_appliedAutomationName;

        // A label-only item's shrunk look, as last measured: the item's width with no text, and the least text it keeps
        private double m_shrunkChromeWidth;
        private double m_shrunkFloorWidth;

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

        /// <summary>The item's last measured size across the bar in its smallest look, which the bar is never thinner than</summary>
        public double SmallThickness { get; private set; }

        /// <summary>
        /// Whether the item keeps an icon-sized slot before its label when it has no icon of its own, set by the bar before
        /// it measures: a vertical bar with any icon on it has every item keep one, so all its labels start in one column
        /// </summary>
        public bool KeepsIconSlot { get; set; }

        /// <summary>The least the item is across and along the bar, set by the bar before it measures</summary>
        public double MinItemSize { get; set; } = MobileLook.AJutToolbar.DesktopMinItemSize;

        /// <summary>How the item's label shrinks when it has no icon and the bar makes it small, set by the bar before it measures</summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect { get; set; } = eToolbarLabelOnlyShrinkEffect.Initials;

        /// <summary>
        /// A vertical bar's width inside its border and padding, which a shrunk label trims to; NaN on a horizontal bar,
        /// where a shrunk label has only the item's own small width. Set by the bar before it measures.
        /// </summary>
        public double VerticalBarWidth { get; set; } = double.NaN;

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
        /// The text the item shows: its label, or once a label-only item is small under Initials, its initials (its own,
        /// or the first letter of each word of its label)
        /// </summary>
        public string ShownText (bool isSmall, object icon, string label, string initials)
        {
            return (IsShrunk(isSmall, icon, label) && this.LabelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Initials)
                ? initials ?? AJutToolbarRules.InitialsOf(label)
                : label;
        }

        /// <summary>
        /// Shows the look for a size: small is icon only, and an item with no icon keeps its label, after an empty icon
        /// slot while it <see cref="KeepsIconSlot"/>. Small, a label-only item shrinks its label into the icon column
        /// instead, as <see cref="LabelOnlyShrinkEffect"/> says. Every item is at least <see cref="MinItemSize"/> across
        /// and along.
        /// </summary>
        /// <remarks>
        /// The look is set on the template's parts here rather than through visual states, which is how the WinUI3 bar does
        /// it. A WPF visual state is a storyboard, and a storyboard's values land on the next animation tick, not when it
        /// begins, while the bar measures each item at both sizes inside one measure pass and needs the look in place
        /// before each measure. Setting the parts directly takes effect at once. The parts are named in each item's
        /// template (AJutToolbar.xaml), which still holds everything about how they look.
        /// </remarks>
        public void ShowLook (bool isSmall, bool isForMeasure, object icon, string label, string initials)
        {
            m_item.ApplyTemplate();
            if (IsShrunk(isSmall, icon, label))
            {
                bool isTrimmed = this.LabelOnlyShrinkEffect != eToolbarLabelOnlyShrinkEffect.Initials;
                this.ShowShrunkLabel(
                    this.ShownText(isSmall, icon, label, initials),
                    isTrimmed ? this.ShrunkLabelRoom(isForMeasure) : double.PositiveInfinity,
                    this.MinItemSize
                );
                return;
            }

            bool showsIcon = HasIcon(icon);
            bool showsLabel = !showsIcon || (!isSmall && !string.IsNullOrEmpty(label));

            // An empty slot is the icon part Hidden, which keeps its room and draws nothing
            bool showsEmptySlot = !showsIcon && this.KeepsIconSlot;
            Visibility iconVisibility = showsIcon ? Visibility.Visible : (showsEmptySlot ? Visibility.Hidden : Visibility.Collapsed);
            SetPartVisibility(m_item, kIconPart, iconVisibility);
            SetPartShown(m_item, kIconLabelGapPart, (showsIcon || showsEmptySlot) && showsLabel);
            SetPartShown(m_item, kLabelPart, showsLabel);
            this.SetLabel(label, double.PositiveInfinity, TextTrimming.None);
            this.SetRootMinimum(this.MinItemSize);
        }

        /// <summary>
        /// Measures what a label-only item's shrunk label sits in, for its look to use: the item's width with no text, and
        /// the least of its label it keeps under Ellipsis (its first letter and an ellipsis). Nothing for any other item.
        /// </summary>
        /// <remarks>
        /// A shrunk label is cut to its room by its MaxWidth, since nothing else limits it: the item's content runs in a
        /// horizontal StackPanel, which measures its children with all the width they want. The room is what is left of
        /// the item's small width, or of a vertical bar's width, once its padding, border and any chevron are taken, so
        /// those are measured here as the item with no text at all.
        /// </remarks>
        public void MeasureShrunkLabel (object icon, string label)
        {
            if (!IsShrunk(true, icon, label))
            {
                return;
            }

            // The bar's first measure can come before the item is templated, and the parts are found in its template
            m_item.ApplyTemplate();
            if (m_item.Template == null)
            {
                return;
            }

            var unlimited = new Size(double.PositiveInfinity, double.PositiveInfinity);
            this.ShowShrunkLabel(string.Empty, double.PositiveInfinity, 0.0);
            m_item.Measure(unlimited);
            double chromeWidth = m_item.DesiredSize.Width;

            this.ShowShrunkLabel(AJutToolbarRules.ShortestEllipsisOf(label), double.PositiveInfinity, 0.0);
            m_item.Measure(unlimited);
            double floorWidth = m_item.DesiredSize.Width - chromeWidth;

            // An item measured off the tree comes back empty, and keeps what it last measured
            if (chromeWidth > 0.0)
            {
                m_shrunkChromeWidth = chromeWidth;
                m_shrunkFloorWidth = Math.Max(0.0, floorWidth);
            }
        }

        /// <summary>
        /// Shows or collapses a named part of a toolbar item's template, and marks every element from the part up to the
        /// item for measuring, so the item's next measure sees the change (see <see cref="InvalidateUpToItem"/>)
        /// </summary>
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
            InvalidateUpToItem(item, part);
        }

        /// <summary>
        /// While the item is small with its label hidden (an icon in its place) or shrunk (a label-only item), its label is
        /// its tooltip; its label is always its automation name. Either is left alone when the app gave its own: a value, or
        /// a binding, even while the binding has nothing to give, since setting the label over a binding removes it.
        /// </summary>
        public void UpdateLabelStandIns (bool isSmall, string label)
        {
            // 1. The tooltip: the label while it is hidden or shrunk, and nothing of ours otherwise
            object currentToolTip = m_item.ToolTip;
            if (!IsBound(m_item, FrameworkElement.ToolTipProperty)
                && (currentToolTip == null || ReferenceEquals(currentToolTip, m_appliedToolTip)))
            {
                bool isLabelHidden = isSmall && !string.IsNullOrEmpty(label);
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
            if (!IsBound(m_item, AutomationProperties.NameProperty)
                && (string.IsNullOrEmpty(currentName) || ReferenceEquals(currentName, m_appliedAutomationName)))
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

        // ===========[ Helper Methods ]===================================
        private static bool IsBound (Control item, DependencyProperty property) => BindingOperations.GetBindingExpressionBase(item, property) != null;

        // A label with no icon, made small: it shrinks its label rather than losing it
        private static bool IsShrunk (bool isSmall, object icon, string label) => isSmall && !HasIcon(icon) && !string.IsNullOrEmpty(label);

        // The room a shrunk label is trimmed to: what is left inside the item once its chrome is taken, but never less than
        //  the least it keeps. The item is its MinItemSize wide when small on a horizontal bar, and as wide as a vertical
        //  bar, except when measured: then it takes only the least, so the bar learns its smallest size.
        private double ShrunkLabelRoom (bool isForMeasure)
        {
            double itemWidth = (isForMeasure || double.IsNaN(this.VerticalBarWidth))
                ? this.MinItemSize
                : Math.Max(this.MinItemSize, this.VerticalBarWidth);
            double floorWidth = this.LabelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Ellipsis ? m_shrunkFloorWidth : 0.0;
            return Math.Max(floorWidth, itemWidth - m_shrunkChromeWidth);
        }

        // The shrunk look: no icon and no slot, since the label has moved into the icon column, and the text cut off at its
        //  room, with an ellipsis under Ellipsis
        private void ShowShrunkLabel (string text, double labelRoom, double minItemSize)
        {
            SetPartVisibility(m_item, kIconPart, Visibility.Collapsed);
            SetPartShown(m_item, kIconLabelGapPart, false);
            SetPartShown(m_item, kLabelPart, true);
            TextTrimming trimming = this.LabelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Ellipsis ? TextTrimming.CharacterEllipsis : TextTrimming.None;
            this.SetLabel(text, labelRoom, trimming);
            this.SetRootMinimum(minItemSize);
        }

        private void SetLabel (string text, double maxWidth, TextTrimming trimming)
        {
            if (m_item.Template?.FindName(kLabelPart, m_item) is not TextBlock labelPart)
            {
                return;
            }

            text ??= string.Empty;
            if (labelPart.Text == text && labelPart.MaxWidth == maxWidth && labelPart.TextTrimming == trimming)
            {
                return;
            }

            labelPart.Text = text;
            labelPart.MaxWidth = maxWidth;
            labelPart.TextTrimming = trimming;
            InvalidateUpToItem(m_item, labelPart);
        }

        private void SetRootMinimum (double minItemSize)
        {
            if (m_item.Template?.FindName(kRootPart, m_item) is not FrameworkElement rootPart)
            {
                return;
            }

            if (rootPart.MinWidth == minItemSize && rootPart.MinHeight == minItemSize)
            {
                return;
            }

            rootPart.MinWidth = minItemSize;
            rootPart.MinHeight = minItemSize;
            InvalidateUpToItem(m_item, rootPart);
        }

        /// <summary>
        /// Marks every element from a changed part up to its item for measuring, so the item's next measure sees the change
        /// </summary>
        /// <remarks>
        /// WPF measures an element again only when that element is itself marked, or is offered a different size. A part
        /// that changes marks itself or its parent, but the elements above that are marked only once the layout pass
        /// reaches them, so a measure of the item taken straight after, as the bar takes one, returns the size from before.
        /// </remarks>
        private static void InvalidateUpToItem (Control item, UIElement part)
        {
            part.InvalidateMeasure();
            for (DependencyObject above = VisualTreeHelper.GetParent(part); above != null; above = VisualTreeHelper.GetParent(above))
            {
                (above as UIElement)?.InvalidateMeasure();
                if (ReferenceEquals(above, item))
                {
                    break;
                }
            }
        }
    }
}
