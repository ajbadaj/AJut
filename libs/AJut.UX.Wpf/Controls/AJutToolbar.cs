namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Windows;
    using System.Windows.Automation;
    using System.Windows.Automation.Peers;
    using System.Windows.Automation.Provider;
    using System.Windows.Controls;
    using System.Windows.Markup;
    using System.Windows.Media;
    using DPUtils = AJut.UX.DPUtils<AJutToolbar>;

    /// <summary>
    /// A bar of buttons, toggles and drop downs that gives way as it runs out of room. Items lose their labels (icon only,
    /// the label becoming the tooltip) as the bar's width runs short, as <see cref="HorizontalShrinkEffect"/> says, and what
    /// does not fit the bar's length hides, lowest <c>Priority</c> first. Hidden items are listed in
    /// <see cref="HiddenItems"/>, so an app can show them in its own menu, and in the bar's own overflow menu at its end,
    /// which <see cref="ShowOverflowButton"/> can turn off.
    /// </summary>
    /// <remarks>
    /// Items are <see cref="AJutToolbarButton"/>, <see cref="AJutToolbarRepeatButton"/>, <see cref="AJutToolbarToggleButton"/>,
    /// <see cref="AJutToolbarDropDownButton"/> and <see cref="AJutToolbarSeparator"/>, declared in <see cref="Items"/>;
    /// anything else is logged and skipped. An item the app collapses (Visibility) is neither on the bar nor in the menu. The
    /// bar spans its <see cref="Orientation"/>, and its lengths are along it. The layout is AJut.UX's <see cref="AJutToolbarRules"/>, the same on every stack.
    /// </remarks>
    [ContentProperty(nameof(Items))]
    [TemplatePart(Name = nameof(PART_ItemsPanel), Type = typeof(AJutToolbarItemsPanel))]
    [TemplatePart(Name = nameof(PART_OverflowButton), Type = typeof(PopupMenuButton))]
    public class AJutToolbar : Control
    {
        // The overflow button's resource that draws a menu entry's icon (AJutToolbar.xaml)
        private const string kOverflowEntryIconTemplateKey = "AJut_AJutToolbarOverflowEntryIconTemplate";

        // The items on this bar, in bar order: every one of Items that is a toolbar item
        private readonly List<FrameworkElement> m_attachedItems = new List<FrameworkElement>();
        private readonly List<FrameworkElement> m_hiddenItems = new List<FrameworkElement>();

        // What the last layout covered (the attached items the app has not collapsed), and what it decided for them
        private readonly List<FrameworkElement> m_laidOutItems = new List<FrameworkElement>();
        private AJutToolbarRules.Layout m_layout;

        // The overflow menu's entries for buttons and toggles, and its copies of hidden drop downs' menu items with the item
        //  each copies, while it is built
        private readonly Dictionary<MenuItem, FrameworkElement> m_overflowEntryItems = new Dictionary<MenuItem, FrameworkElement>();
        private readonly Dictionary<MenuItem, MenuItem> m_copiedMenuItems = new Dictionary<MenuItem, MenuItem>();
        private double m_overflowButtonLength;

        // The bar's minimum size as the last measure found it, and as MinWidth and MinHeight are coerced up to it
        private Size m_measuredMinimumSize;
        private Size m_heldMinimumSize;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutToolbar ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutToolbar), new FrameworkPropertyMetadata(typeof(AJutToolbar)));
            FocusableProperty.OverrideMetadata(typeof(AJutToolbar), new FrameworkPropertyMetadata(false));
            MinWidthProperty.OverrideMetadata(typeof(AJutToolbar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure, null, CoerceMinWidth));
            MinHeightProperty.OverrideMetadata(typeof(AJutToolbar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure, null, CoerceMinHeight));
        }

        public AJutToolbar ()
        {
            this.HiddenItems = m_hiddenItems.AsReadOnly();
            this.Items = new ObservableCollection<FrameworkElement>();

            // Its own collection, so the handler lives exactly as long as the bar and needs no unsubscribe
            this.Items.CollectionChanged += this.Items_OnCollectionChanged;
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when <see cref="HiddenItems"/> changes</summary>
        public event EventHandler HiddenItemsChanged;

        private void Items_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.SyncAttachedItems();

        // The overflow button's menu opens while it is checked, so its entries are built as it checks. Checked bubbles, so
        //  only the button's own counts.
        private void OverflowButton_OnChecked (object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, sender))
            {
                this.FillOverflowMenu();
            }
        }

        // A menu item's Click bubbles up through the submenus holding it, so only the item that was clicked is picked
        private void OverflowEntry_OnClick (object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, sender) && m_overflowEntryItems.TryGetValue((MenuItem)sender, out FrameworkElement item))
            {
                this.PickOverflowItem(item);
            }
        }

        private void CopiedMenuItem_OnClick (object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, sender) && m_copiedMenuItems.TryGetValue((MenuItem)sender, out MenuItem original))
            {
                PickDropDownMenuItem(original);
            }
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty OrientationProperty = DPUtils.Register(_ => _.Orientation, Orientation.Horizontal, (d, e) => d.OnOrientationChanged());
        /// <summary>Which way the bar spans; its lengths are along it. In a vertical bar each label sits beside its icon.</summary>
        public Orientation Orientation
        {
            get => (Orientation)this.GetValue(OrientationProperty);
            set => this.SetValue(OrientationProperty, value);
        }

        public static readonly DependencyProperty HorizontalShrinkEffectProperty = DPUtils.Register(_ => _.HorizontalShrinkEffect, eToolbarShrinkEffect.RemoveLabelsOnOverflow, (d, e) => d.InvalidateMeasure());
        /// <summary>
        /// How items give way across the bar's width: by removing their labels (icon only). A label sits beside its icon
        /// in either orientation, so removing it only saves width: a horizontal bar removes labels as its length runs
        /// short, and a vertical bar as its width does, all together; a vertical bar short of height only hides. Defaults
        /// to RemoveLabelsOnOverflow.
        /// </summary>
        public eToolbarShrinkEffect HorizontalShrinkEffect
        {
            get => (eToolbarShrinkEffect)this.GetValue(HorizontalShrinkEffectProperty);
            set => this.SetValue(HorizontalShrinkEffectProperty, value);
        }

        public static readonly DependencyProperty FixedShrinkWidthProperty = DPUtils.Register(_ => _.FixedShrinkWidth, double.NaN, (d, e) => d.InvalidateMeasure());
        /// <summary>
        /// For <see cref="eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth"/>: the bar's width below which every item's label
        /// goes, in either orientation. Unset (NaN), that setting acts as RemoveLabelsOnOverflow.
        /// </summary>
        public double FixedShrinkWidth
        {
            get => (double)this.GetValue(FixedShrinkWidthProperty);
            set => this.SetValue(FixedShrinkWidthProperty, value);
        }

        public static readonly DependencyProperty ShowOverflowButtonProperty = DPUtils.Register(_ => _.ShowOverflowButton, true, (d, e) => d.InvalidateMeasure());
        /// <summary>
        /// Whether the bar shows its own overflow button, listing the hidden items, while any are hidden. Off, an app shows
        /// <see cref="HiddenItems"/> itself.
        /// </summary>
        public bool ShowOverflowButton
        {
            get => (bool)this.GetValue(ShowOverflowButtonProperty);
            set => this.SetValue(ShowOverflowButtonProperty, value);
        }

        public static readonly DependencyProperty CornerRadiusProperty = DPUtils.Register(_ => _.CornerRadius);
        /// <summary>The corners of the bar's border</summary>
        public CornerRadius CornerRadius
        {
            get => (CornerRadius)this.GetValue(CornerRadiusProperty);
            set => this.SetValue(CornerRadiusProperty, value);
        }

        // ===========[ Properties ]===================================
        /// <summary>The bar's items, in bar order</summary>
        public ObservableCollection<FrameworkElement> Items { get; }

        /// <summary>The items the bar has hidden, in bar order; <see cref="HiddenItemsChanged"/> says when it changes</summary>
        public IReadOnlyList<FrameworkElement> HiddenItems { get; }

        /// <summary>The bar's overflow button, at its end; null until the bar's template is applied</summary>
        public PopupMenuButton OverflowButton => this.PART_OverflowButton;

        /// <summary>The bar's attached items, on the bar or hidden: it is their logical parent, as a panel is its children's</summary>
        protected override IEnumerator LogicalChildren => m_attachedItems.GetEnumerator();

        private AJutToolbarItemsPanel PART_ItemsPanel { get; set; }
        private PopupMenuButton PART_OverflowButton { get; set; }

        // ===========[ Public Interface Methods ]===================================
        public override void OnApplyTemplate ()
        {
            if (this.PART_OverflowButton != null)
            {
                this.PART_OverflowButton.Checked -= this.OverflowButton_OnChecked;
            }

            this.PART_ItemsPanel?.Children.Clear();

            base.OnApplyTemplate();
            this.PART_ItemsPanel = this.GetTemplateChild(nameof(PART_ItemsPanel)) as AJutToolbarItemsPanel;
            this.PART_OverflowButton = this.GetTemplateChild(nameof(PART_OverflowButton)) as PopupMenuButton;

            if (this.PART_OverflowButton != null)
            {
                this.PART_OverflowButton.Checked -= this.OverflowButton_OnChecked;
                this.PART_OverflowButton.Checked += this.OverflowButton_OnChecked;
                this.ShowOverflowButtonPart(false);
            }

            // Every item starts on the bar, so each is templated and measured there once before the first layout decides
            if (this.PART_ItemsPanel != null)
            {
                foreach (FrameworkElement item in m_attachedItems)
                {
                    this.PART_ItemsPanel.Children.Add(item);
                }
            }
        }

        protected override Size MeasureOverride (Size availableSize)
        {
            if (this.PART_ItemsPanel == null)
            {
                return base.MeasureOverride(availableSize);
            }

            // 1. The room the items get: what the bar is offered, less its own border and padding. Its length is along its
            //  orientation; its width also decides a vertical bar's labels.
            Thickness border = this.BorderThickness;
            Thickness padding = this.Padding;
            double barWidth = availableSize.Width - (border.Left + border.Right + padding.Left + padding.Right);
            double barHeight = availableSize.Height - (border.Top + border.Bottom + padding.Top + padding.Bottom);
            double barLength = this.Orientation == Orientation.Horizontal ? barWidth : barHeight;

            // 2. The items laid out, and whether they keep icon slots, which their measures include. An item the app
            //  collapsed takes no part.
            List<FrameworkElement> laidOut = m_attachedItems.Where(item => item.Visibility != Visibility.Collapsed).ToList();
            this.KeepIconSlots(laidOut);

            // 3. Each item's length full and small, the widest with its label, and the thickest across the bar with its label
            //  removed
            var measures = new List<AJutToolbarItemMeasure>(laidOut.Count);
            double widestFullItemWidth = 0.0;
            double thickestSmallItem = 0.0;
            foreach (FrameworkElement item in laidOut)
            {
                measures.Add(this.MeasureItem(item));
                AJutToolbarItemCore core = ((IAJutToolbarItem)item).ToolbarItemCore;
                widestFullItemWidth = Math.Max(widestFullItemWidth, core.FullWidth);
                thickestSmallItem = Math.Max(thickestSmallItem, core.SmallThickness);
            }

            // 4. The overflow button's length, paid only once something hides
            double overflowButtonLength = this.ShowOverflowButton ? this.MeasureOverflowButton() : 0.0;

            this.LayOut(laidOut, measures, barLength, overflowButtonLength, barWidth, widestFullItemWidth);
            Size desired = base.MeasureOverride(availableSize);

            // 5. The bar's minimum, border and padding included: across, its icons (a horizontal bar as tall as its tallest
            //  item, a vertical one as wide as its widest item with its label removed); along, its overflow button, so the
            //  button still fits once everything hides. A panel sized to the bar stops there rather than cutting its icons,
            //  and a smaller size the app sets loses to it, as Width loses to MinWidth: ArrangeOverride says why it is
            //  held there.
            double horizontalInsets = border.Left + border.Right + padding.Left + padding.Right;
            double verticalInsets = border.Top + border.Bottom + padding.Top + padding.Bottom;
            m_measuredMinimumSize = this.Orientation == Orientation.Horizontal
                ? new Size(overflowButtonLength + horizontalInsets, thickestSmallItem + verticalInsets)
                : new Size(thickestSmallItem + horizontalInsets, overflowButtonLength + verticalInsets);
            return new Size(
                Math.Max(desired.Width, m_measuredMinimumSize.Width),
                Math.Max(desired.Height, m_measuredMinimumSize.Height)
            );
        }

        /// <summary>
        /// Holds the bar at its minimum size, as the measure found it, by coercing MinWidth and MinHeight up to it
        /// </summary>
        /// <remarks>
        /// A Width the app sets caps the bar's measure before MeasureOverride's answer is used (FrameworkElement.MeasureCore
        /// clamps it between the min and max it read on the way in), so returning a larger size from MeasureOverride is not
        /// enough to beat it. MinWidth beats Width, so the minimum goes onto MinWidth and MinHeight, by coercion: what the app
        /// sets on them stays their base value, and still counts when it is the larger. The minimum is only known once the
        /// items are measured, and a measure invalidated while it is in progress is dropped (UIElement.InvalidateMeasure skips
        /// an element mid-measure), so it is held here, after the measure: the change invalidates the measure, and the layout
        /// pass measures the bar again before it finishes, at the size it then keeps.
        /// </remarks>
        protected override Size ArrangeOverride (Size finalSize)
        {
            if (m_measuredMinimumSize != m_heldMinimumSize)
            {
                m_heldMinimumSize = m_measuredMinimumSize;
                this.CoerceValue(MinWidthProperty);
                this.CoerceValue(MinHeightProperty);
            }

            return base.ArrangeOverride(finalSize);
        }

        /// <summary>
        /// Has every item of a vertical bar keep an icon-sized slot before its label while any of them has an icon, so all
        /// the labels start in one column, and an item with no icon shows the slot empty, full or small. A horizontal bar,
        /// or one with no icons, keeps no slots. Items the bar has hidden count too, so the slots stay put while items
        /// hide and return.
        /// </summary>
        /// <param name="items">The items the bar lays out, each one an <see cref="IAJutToolbarItem"/></param>
        internal void KeepIconSlots (IReadOnlyList<FrameworkElement> items)
        {
            bool keepsIconSlots = (this.Orientation == Orientation.Vertical)
                && items.Any(item => ((IAJutToolbarItem)item).HasIcon);
            foreach (FrameworkElement item in items)
            {
                ((IAJutToolbarItem)item).ToolbarItemCore.KeepsIconSlot = keepsIconSlots;
            }
        }

        /// <summary>
        /// Lays the items out along a bar of barLength from their measures, per <see cref="AJutToolbarRules"/>: sets each
        /// one's IsSmall, takes hidden items off the bar and puts returning ones back in bar order, shows the overflow button
        /// while anything is hidden, and updates <see cref="HiddenItems"/>, raising <see cref="HiddenItemsChanged"/> when it
        /// changed.
        /// </summary>
        /// <param name="items">The items to lay out, in bar order, each one an <see cref="IAJutToolbarItem"/></param>
        /// <param name="measures">Each item's lengths and priority, in the same order</param>
        /// <param name="barWidth">A vertical bar's width, which decides its labels; a horizontal bar's is its length</param>
        /// <param name="widestFullItemWidth">For a vertical bar, the width of its widest item with its label</param>
        internal void LayOut (IReadOnlyList<FrameworkElement> items, IReadOnlyList<AJutToolbarItemMeasure> measures, double barLength, double overflowButtonLength, double barWidth = double.PositiveInfinity, double widestFullItemWidth = 0.0)
        {
            AJutToolbarRules.Layout layout = this.Orientation == Orientation.Horizontal
                ? AJutToolbarRules.ComputeHorizontal(
                    measures,
                    barLength,
                    overflowButtonLength,
                    this.HorizontalShrinkEffect,
                    this.FixedShrinkWidth
                )
                : AJutToolbarRules.ComputeVertical(
                    measures,
                    barLength,
                    overflowButtonLength,
                    barWidth,
                    widestFullItemWidth,
                    this.HorizontalShrinkEffect,
                    this.FixedShrinkWidth
                );
            m_layout = layout;
            m_laidOutItems.Clear();
            m_laidOutItems.AddRange(items);

            // 1. Each item's size, and what leaves the bar
            var offBar = new HashSet<FrameworkElement>();
            for (int index = 0; index < items.Count; ++index)
            {
                ((IAJutToolbarItem)items[index]).IsSmall = layout.IsSmall[index];
                if (!layout.IsShown[index])
                {
                    offBar.Add(items[index]);
                }
            }

            if (this.PART_ItemsPanel != null)
            {
                this.SyncItemsPanel(offBar);
            }

            // 2. The overflow button shows only while something is hidden
            this.ShowOverflowButtonPart(this.ShowOverflowButton && layout.HasHiddenItems);

            // 3. Report what is hidden, when it changed. An open overflow menu lists what was hidden, so it closes.
            List<FrameworkElement> hidden = layout.HiddenItemIndices.Select(index => items[index]).ToList();
            if (!hidden.SequenceEqual(m_hiddenItems))
            {
                m_hiddenItems.Clear();
                m_hiddenItems.AddRange(hidden);
                if (this.PART_OverflowButton?.IsChecked == true)
                {
                    this.PART_OverflowButton.SetCurrentValue(PopupMenuButton.IsCheckedProperty, false);
                }

                this.HiddenItemsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Builds the overflow menu's entries for the last layout's hidden items, in bar order: a button or a repeat button
        /// as an item, a toggle as a checkable item showing its state, a drop down as a submenu of copies of its own items
        /// (picking a copy picks the item it copies), and separators as dividers between groups. Each entry shows its item's
        /// label, icon and enabled state.
        /// </summary>
        internal List<Control> BuildOverflowMenu ()
        {
            var entries = new List<Control>();
            if (m_layout == null)
            {
                return entries;
            }

            // The menu is built from code because its entries are whatever is hidden at the moment it opens
            foreach (int index in m_layout.OverflowMenuIndices)
            {
                switch (m_laidOutItems[index])
                {
                    case AJutToolbarSeparator:
                        entries.Add(new Separator());
                        break;

                    case AJutToolbarButton button:
                        entries.Add(this.TrackOverflowEntry(
                            new MenuItem { Header = button.Label, Icon = this.BuildMenuIcon(button.Icon, button.IconTemplate), IsEnabled = button.IsEnabled },
                            button
                        ));
                        break;

                    case AJutToolbarRepeatButton repeatButton:
                        entries.Add(this.TrackOverflowEntry(
                            new MenuItem { Header = repeatButton.Label, Icon = this.BuildMenuIcon(repeatButton.Icon, repeatButton.IconTemplate), IsEnabled = repeatButton.IsEnabled },
                            repeatButton
                        ));
                        break;

                    case AJutToolbarToggleButton toggle:
                        entries.Add(this.TrackOverflowEntry(
                            new MenuItem { Header = toggle.Label, Icon = this.BuildMenuIcon(toggle.Icon, toggle.IconTemplate), IsCheckable = true, IsChecked = toggle.IsChecked == true, IsEnabled = toggle.IsEnabled },
                            toggle
                        ));
                        break;

                    case AJutToolbarDropDownButton dropDown:
                        var submenu = new MenuItem { Header = dropDown.Label, Icon = this.BuildMenuIcon(dropDown.Icon, dropDown.IconTemplate), IsEnabled = dropDown.IsEnabled };
                        this.AddMenuItemCopies(submenu.Items, dropDown.MenuItems);
                        entries.Add(submenu);
                        break;
                }
            }

            return entries;
        }

        /// <summary>
        /// Does what picking a hidden item's overflow entry does: clicks a button or a repeat button once, and toggles a
        /// toggle, each raising Click and running its Command. A disabled item takes nothing.
        /// </summary>
        internal void PickOverflowItem (FrameworkElement item)
        {
            switch (item)
            {
                case AJutToolbarButton button:
                    button.ClickFromOverflowMenu();
                    break;

                // A menu entry cannot be held, so a repeat button picked from the menu clicks once
                case AJutToolbarRepeatButton repeatButton:
                    repeatButton.ClickFromOverflowMenu();
                    break;

                case AJutToolbarToggleButton toggle:
                    toggle.ToggleFromOverflowMenu();
                    break;
            }
        }

        // ===========[ Helper Methods ]===================================
        // MinWidth and MinHeight are never under the minimum the bar holds (ArrangeOverride), and a larger one the app sets wins
        private static object CoerceMinWidth (DependencyObject d, object baseValue) => Math.Max((double)baseValue, ((AJutToolbar)d).m_heldMinimumSize.Width);

        private static object CoerceMinHeight (DependencyObject d, object baseValue) => Math.Max((double)baseValue, ((AJutToolbar)d).m_heldMinimumSize.Height);

        // Matches the attached items to Items: new toolbar items join (on the bar, so they are templated before the next
        //  layout measures them), removed ones leave, and anything that is not a toolbar item is logged and skipped. Each
        //  attached item is the bar's logical child for as long as it is attached, on the bar or hidden (see
        //  AJutToolbarItemsPanel for why the bar and not its panel).
        private void SyncAttachedItems ()
        {
            foreach (FrameworkElement item in m_attachedItems.Where(attached => !this.Items.Contains(attached)).ToList())
            {
                ((IAJutToolbarItem)item).ToolbarItemCore.Toolbar = null;
                this.PART_ItemsPanel?.Children.Remove(item);
                this.RemoveLogicalChild(item);
            }

            var wasAttached = new HashSet<FrameworkElement>(m_attachedItems);
            m_attachedItems.Clear();
            foreach (FrameworkElement item in this.Items)
            {
                if (item is not IAJutToolbarItem toolbarItem)
                {
                    Logger.LogError($"AJutToolbar skips a {item?.GetType().Name ?? "null"} in its Items: its items are AJutToolbarButton, AJutToolbarRepeatButton, AJutToolbarToggleButton, AJutToolbarDropDownButton and AJutToolbarSeparator");
                    continue;
                }

                if (m_attachedItems.Contains(item))
                {
                    continue;
                }

                m_attachedItems.Add(item);
                if (!wasAttached.Contains(item))
                {
                    this.AddLogicalChild(item);
                }

                toolbarItem.ToolbarItemCore.Toolbar = this;
                (item as AJutToolbarSeparator)?.SetBarOrientation(this.Orientation);
                if (this.PART_ItemsPanel != null && !this.PART_ItemsPanel.Children.Contains(item))
                {
                    this.PART_ItemsPanel.Children.Add(item);
                }
            }

            this.InvalidateMeasure();
        }

        private void OnOrientationChanged ()
        {
            foreach (AJutToolbarSeparator separator in m_attachedItems.OfType<AJutToolbarSeparator>())
            {
                separator.SetBarOrientation(this.Orientation);
            }

            this.InvalidateMeasure();
        }

        private double Along (Size size) => this.Orientation == Orientation.Horizontal ? size.Width : size.Height;

        private double Across (Size size) => this.Orientation == Orientation.Horizontal ? size.Height : size.Width;

        // An item is measured with nothing limiting it at each size, by showing that size's look for the measure and then
        //  its own again. Changing the look under a measure is safe here because each item ends the pass measured clean,
        //  the way a virtualizing panel changes its children while it measures.
        //
        // Only an item on the bar is measured. A hidden item is off the panel, and WPF suspends layout on an element taken
        //  out of its parent (Visual.RemoveVisualChild marks the subtree layout suspended until it is added somewhere again),
        //  so its Measure does nothing and its DesiredSize stays whatever it last measured on the bar: here, the small look,
        //  since that is measured last. Taken as its full length, that let a hidden full size item (under
        //  RemoveLabelsBelowFixedWidth, where hidden items keep their labels) look short enough to fit, come back, draw past
        //  the bar's end at its real length, and hide again on the next pass: items flashed in and out as the bar resized.
        //  So a hidden item keeps the lengths from its last time on the bar, both taken there. If its label or icon changes
        //  while it is hidden, those lengths are stale until it is back, and the pass after it returns corrects them.
        private AJutToolbarItemMeasure MeasureItem (FrameworkElement item)
        {
            var unlimited = new Size(double.PositiveInfinity, double.PositiveInfinity);
            var toolbarItem = (IAJutToolbarItem)item;
            AJutToolbarItemCore core = toolbarItem.ToolbarItemCore;
            if (VisualTreeHelper.GetParent(item) == null)
            {
                return new AJutToolbarItemMeasure(
                    core.FullLength,
                    toolbarItem.IsSeparator ? core.FullLength : core.SmallLength,
                    toolbarItem.Priority,
                    toolbarItem.IsSeparator
                );
            }

            if (toolbarItem.IsSeparator)
            {
                item.Measure(unlimited);
                double length = this.Along(item.DesiredSize);
                core.RememberLengths(length, length, item.DesiredSize.Width, 0.0);
                return new AJutToolbarItemMeasure(core.FullLength, core.FullLength, 0, true);
            }

            toolbarItem.ShowSizeForMeasure(false);
            item.Measure(unlimited);
            double fullLength = this.Along(item.DesiredSize);
            double fullWidth = item.DesiredSize.Width;

            toolbarItem.ShowSizeForMeasure(true);
            item.Measure(unlimited);
            double smallLength = this.Along(item.DesiredSize);
            double smallThickness = this.Across(item.DesiredSize);

            toolbarItem.ShowSizeForMeasure(toolbarItem.IsSmall);
            core.RememberLengths(fullLength, smallLength, fullWidth, smallThickness);
            return new AJutToolbarItemMeasure(core.FullLength, core.SmallLength, toolbarItem.Priority, false);
        }

        // Measured shown, since a collapsed button measures to nothing; LayOut then shows or hides it
        private double MeasureOverflowButton ()
        {
            if (this.PART_OverflowButton == null)
            {
                return 0.0;
            }

            this.ShowOverflowButtonPart(true);
            this.PART_OverflowButton.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double length = this.Along(this.PART_OverflowButton.DesiredSize);
            if (length > 0.0)
            {
                m_overflowButtonLength = length;
            }

            return m_overflowButtonLength;
        }

        // Shown or hidden from here rather than through a visual state, for the reason the items set their looks directly
        //  (AJutToolbarItemCore.ShowLook): the bar measures the button shown and then decides, inside one measure pass,
        //  and a WPF visual state's storyboard would land only on the next animation tick
        private void ShowOverflowButtonPart (bool isShown)
        {
            this.PART_OverflowButton?.SetCurrentValue(VisibilityProperty, isShown ? Visibility.Visible : Visibility.Collapsed);
        }

        // Takes what left the bar off the panel and puts what returns back in bar order, touching only the items whose
        //  place changed, since each removal unloads an item
        private void SyncItemsPanel (HashSet<FrameworkElement> offBar)
        {
            UIElementCollection children = this.PART_ItemsPanel.Children;
            for (int index = children.Count - 1; index >= 0; --index)
            {
                if (children[index] is FrameworkElement child && (offBar.Contains(child) || !m_attachedItems.Contains(child)))
                {
                    children.RemoveAt(index);
                }
            }

            int position = 0;
            foreach (FrameworkElement item in m_attachedItems)
            {
                if (offBar.Contains(item))
                {
                    continue;
                }

                if (position < children.Count && ReferenceEquals(children[position], item))
                {
                    ++position;
                    continue;
                }

                int existing = children.IndexOf(item);
                if (existing >= 0)
                {
                    children.RemoveAt(existing);
                }

                children.Insert(position, item);
                ++position;
            }
        }

        // Built fresh each time it opens, so every entry's label, check and enabled state is current
        private void FillOverflowMenu ()
        {
            foreach (MenuItem entry in m_overflowEntryItems.Keys)
            {
                entry.Click -= this.OverflowEntry_OnClick;
            }

            foreach (MenuItem copy in m_copiedMenuItems.Keys)
            {
                copy.Click -= this.CopiedMenuItem_OnClick;
            }

            m_overflowEntryItems.Clear();
            m_copiedMenuItems.Clear();
            this.PART_OverflowButton.MenuItems.Clear();
            foreach (Control entry in this.BuildOverflowMenu())
            {
                this.PART_OverflowButton.MenuItems.Add(entry);
            }
        }

        private MenuItem TrackOverflowEntry (MenuItem entry, FrameworkElement item)
        {
            m_overflowEntryItems[entry] = item;
            entry.Click -= this.OverflowEntry_OnClick;
            entry.Click += this.OverflowEntry_OnClick;
            return entry;
        }

        // The menu entry's icon, drawn the way the item draws it, by the overflow button's entry icon template
        //  (AJutToolbar.xaml), from the item's Icon and IconTemplate. A Geometry, an image and a template can each back
        //  any number of elements, so every kind shows. An element given as the icon is the one exception: an element sits
        //  in one place at a time, and the item already shows it.
        private object BuildMenuIcon (object icon, DataTemplate iconTemplate)
        {
            if (icon == null || icon is Visual || (icon is string text && text.Length == 0))
            {
                return null;
            }

            return new ContentPresenter
            {
                Content = new MenuIconSource(icon, iconTemplate),
                ContentTemplate = this.PART_OverflowButton?.TryFindResource(kOverflowEntryIconTemplateKey) as DataTemplate,
            };
        }

        // A hidden drop down's submenu holds copies of its items, never the items themselves: a menu item sits in one menu
        //  at a time, and the drop down's own menu still holds them. Copies are made fresh each time the menu opens, and
        //  picking one picks the item it copies, so the drop down's items never leave its own menu.
        private void AddMenuItemCopies (ItemCollection target, IEnumerable<Control> originals)
        {
            foreach (Control original in originals)
            {
                switch (original)
                {
                    case Separator:
                        target.Add(new Separator());
                        break;

                    case MenuItem originalItem when originalItem.HasItems:
                        var submenuCopy = new MenuItem { Header = CopyMenuHeader(originalItem), Icon = CopyMenuIcon(originalItem.Icon), IsEnabled = originalItem.IsEnabled };
                        this.AddMenuItemCopies(submenuCopy.Items, originalItem.Items.OfType<Control>());
                        target.Add(submenuCopy);
                        break;

                    case MenuItem originalItem:
                        var copy = new MenuItem
                        {
                            Header = CopyMenuHeader(originalItem),
                            Icon = CopyMenuIcon(originalItem.Icon),
                            IsCheckable = originalItem.IsCheckable,
                            IsChecked = originalItem.IsChecked,
                            IsEnabled = originalItem.IsEnabled,
                        };
                        m_copiedMenuItems[copy] = originalItem;
                        copy.Click -= this.CopiedMenuItem_OnClick;
                        copy.Click += this.CopiedMenuItem_OnClick;
                        target.Add(copy);
                        break;
                }
            }
        }

        // A menu item raises Click only from inside the framework, so a pick goes through the original's own automation
        //  peer: Invoke on a MenuItem runs its click, which flips a checkable item, raises Click and runs its Command, with
        //  the item off the visual tree, as it is while its drop down's own menu is closed. Invoke throws on a disabled item,
        //  so a disabled one is skipped.
        private static void PickDropDownMenuItem (MenuItem original)
        {
            if (!original.IsEnabled)
            {
                return;
            }

            if (UIElementAutomationPeer.CreatePeerForElement(original) is IInvokeProvider invoke)
            {
                invoke.Invoke();
            }
        }

        // A header that is an element sits in one place at a time, so a copy shows the original's automation name instead
        private static object CopyMenuHeader (MenuItem original) => original.Header is Visual ? AutomationProperties.GetName(original) : original.Header;

        // An icon element also sits in one place at a time, so a copy gets its own, made from what the original shows. An
        //  icon that is not an element can be shared as it is.
        private static object CopyMenuIcon (object icon)
        {
            return icon switch
            {
                null => null,
                Image image => new Image { Source = image.Source, Stretch = image.Stretch, Width = image.Width, Height = image.Height },
                Visual => null,
                _ => icon,
            };
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>What an overflow entry's icon template draws: the item's Icon, through its IconTemplate if it has one</summary>
        private sealed record MenuIconSource (object Icon, DataTemplate IconTemplate);
    }
}
