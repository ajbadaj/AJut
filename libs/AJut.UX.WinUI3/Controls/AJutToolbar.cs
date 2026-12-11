namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using AJut.UX.Converters;
    using AJut.UX.Helpers;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Markup;
    using Microsoft.UI.Xaml.Media;
    using Windows.Foundation;
    using APUtils = AJut.UX.APUtils<AJutToolbar>;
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
    [ContentProperty(Name = nameof(Items))]
    [TemplatePart(Name = nameof(PART_ItemsPanel), Type = typeof(StackPanel))]
    [TemplatePart(Name = nameof(PART_OverflowButton), Type = typeof(PopupMenuButton))]
    public class AJutToolbar : Control
    {
        private const string kHorizontalState = "Horizontal";
        private const string kVerticalState = "Vertical";
        private const string kOverflowShownState = "OverflowShown";
        private const string kOverflowHiddenState = "OverflowHidden";

        // The fonts text icons are drawn in, as the item templates draw them (AJutToolbar.xaml): emoji in the color emoji font,
        //  and plain text in the content font, since a FontIcon draws in the symbol font unless told otherwise
        private const string kEmojiFontFamily = "Segoe UI Emoji";
        private const string kTextFontFamily = "Segoe UI Variable, Segoe UI";

        // The overflow menu's narrower check column: the overflow button's resources holding it (AJutToolbar.xaml), and the
        //  stock resources a menu entry's template reads its check and icon columns from
        private const string kOverflowCheckColumnKey = "AJut_AJutToolbarOverflowCheckColumn";
        private const string kOverflowCheckAndIconColumnsKey = "AJut_AJutToolbarOverflowCheckAndIconColumns";
        private const string kOverflowToggleEntryStyleKey = "AJut_AJutToolbarOverflowToggleEntryStyle";
        private const string kStockCheckColumnKey = "MenuFlyoutItemPlaceholderThemeThickness";
        private const string kStockCheckAndIconColumnsKey = "MenuFlyoutItemDoublePlaceholderThemeThickness";

        // The overflow button's resources holding the entry styles for an item and a submenu showing a templated icon
        private const string kOverflowEntryStyleKey = "AJut_AJutToolbarOverflowEntryStyle";
        private const string kOverflowSubmenuEntryStyleKey = "AJut_AJutToolbarOverflowSubmenuEntryStyle";

        // The items on this bar, in bar order: every one of Items that is a toolbar item
        private readonly List<FrameworkElement> m_attachedItems = new List<FrameworkElement>();
        private readonly List<FrameworkElement> m_hiddenItems = new List<FrameworkElement>();

        // What the last layout covered (the attached items the app has not collapsed), and what it decided for them
        private readonly List<FrameworkElement> m_laidOutItems = new List<FrameworkElement>();
        private AJutToolbarRules.Layout m_layout;

        // The overflow menu's entries for buttons and toggles, and its copies of hidden drop downs' menu items with the item
        //  each copies, while it is built
        private readonly Dictionary<MenuFlyoutItemBase, FrameworkElement> m_overflowEntryItems = new Dictionary<MenuFlyoutItemBase, FrameworkElement>();
        private readonly Dictionary<MenuFlyoutItem, MenuFlyoutItem> m_copiedMenuItems = new Dictionary<MenuFlyoutItem, MenuFlyoutItem>();
        private double m_overflowButtonLength;

        // The bar's minimum size as the last measure found it and as it holds it (ArrangeOverride), the MinWidth and
        //  MinHeight the app set, which it holds over, and whether the bar is the one setting them
        private Size m_measuredMinimumSize;
        private Size m_heldMinimumSize;
        private double m_appMinWidth;
        private double m_appMinHeight;
        private bool m_isHoldingMinimumSize;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbar ()
        {
            this.DefaultStyleKey = typeof(AJutToolbar);
            this.HiddenItems = m_hiddenItems.AsReadOnly();
            this.Items = new ObservableCollection<FrameworkElement>();

            // Its own collection, so the handler lives exactly as long as the bar and needs no unsubscribe
            this.Items.CollectionChanged += this.Items_OnCollectionChanged;

            // Its own properties, so the callbacks live exactly as long as the bar and need no unregister
            this.RegisterPropertyChangedCallback(MinWidthProperty, this.OnMinSizeChanged);
            this.RegisterPropertyChangedCallback(MinHeightProperty, this.OnMinSizeChanged);
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when <see cref="HiddenItems"/> changes</summary>
        public event EventHandler HiddenItemsChanged;

        private void Items_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.SyncAttachedItems();

        // A MinWidth or MinHeight the app sets is kept, and the bar's own minimum held over it again
        private void OnMinSizeChanged (DependencyObject sender, DependencyProperty property)
        {
            if (m_isHoldingMinimumSize)
            {
                return;
            }

            if (property == MinWidthProperty)
            {
                m_appMinWidth = this.MinWidth;
            }
            else
            {
                m_appMinHeight = this.MinHeight;
            }

            this.HoldMinimumSize();
        }

        private void OverflowButton_OnFlyoutOpening (object sender, EventArgs e) => this.FillOverflowMenu();

        private void OverflowEntry_OnClick (object sender, RoutedEventArgs e)
        {
            if (m_overflowEntryItems.TryGetValue((MenuFlyoutItemBase)sender, out FrameworkElement item))
            {
                this.PickOverflowItem(item);
            }
        }

        private void CopiedMenuItem_OnClick (object sender, RoutedEventArgs e)
        {
            if (m_copiedMenuItems.TryGetValue((MenuFlyoutItem)sender, out MenuFlyoutItem original))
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

        public static readonly DependencyProperty OverflowEntryIconProperty = APUtils.Register(GetOverflowEntryIcon, SetOverflowEntryIcon);
        /// <summary>
        /// On an overflow menu entry the bar builds, an icon a menu entry's own Icon cannot hold: a templated icon, drawn
        /// by <see cref="OverflowEntryIconTemplateProperty"/>. The bar sets it, and its entry templates (AJutToolbar.xaml)
        /// draw it in the entry's icon slot.
        /// </summary>
        public static object GetOverflowEntryIcon (DependencyObject obj) => obj.GetValue(OverflowEntryIconProperty);
        public static void SetOverflowEntryIcon (DependencyObject obj, object value) => obj.SetValue(OverflowEntryIconProperty, value);

        public static readonly DependencyProperty OverflowEntryIconTemplateProperty = APUtils.Register(GetOverflowEntryIconTemplate, SetOverflowEntryIconTemplate);
        /// <summary>On an overflow menu entry the bar builds, the IconTemplate its <see cref="OverflowEntryIconProperty"/> is drawn with</summary>
        public static DataTemplate GetOverflowEntryIconTemplate (DependencyObject obj) => (DataTemplate)obj.GetValue(OverflowEntryIconTemplateProperty);
        public static void SetOverflowEntryIconTemplate (DependencyObject obj, DataTemplate value) => obj.SetValue(OverflowEntryIconTemplateProperty, value);

        // ===========[ Properties ]===================================
        /// <summary>The bar's items, in bar order</summary>
        public ObservableCollection<FrameworkElement> Items { get; }

        /// <summary>The items the bar has hidden, in bar order; <see cref="HiddenItemsChanged"/> says when it changes</summary>
        public IReadOnlyList<FrameworkElement> HiddenItems { get; }

        /// <summary>The bar's overflow button, at its end; null until the bar's template is applied</summary>
        public PopupMenuButton OverflowButton => this.PART_OverflowButton;

        private StackPanel PART_ItemsPanel { get; set; }
        private PopupMenuButton PART_OverflowButton { get; set; }

        // ===========[ Public Interface Methods ]===================================
        protected override void OnApplyTemplate ()
        {
            if (this.PART_OverflowButton != null)
            {
                this.PART_OverflowButton.FlyoutOpening -= this.OverflowButton_OnFlyoutOpening;
            }

            this.PART_ItemsPanel?.Children.Clear();

            base.OnApplyTemplate();
            this.PART_ItemsPanel = this.GetTemplateChild(nameof(PART_ItemsPanel)) as StackPanel;
            this.PART_OverflowButton = this.GetTemplateChild(nameof(PART_OverflowButton)) as PopupMenuButton;

            if (this.PART_OverflowButton != null)
            {
                this.PART_OverflowButton.FlyoutOpening -= this.OverflowButton_OnFlyoutOpening;
                this.PART_OverflowButton.FlyoutOpening += this.OverflowButton_OnFlyoutOpening;
            }

            // Every item starts on the bar, so each is templated and measured there once before the first layout decides
            if (this.PART_ItemsPanel != null)
            {
                foreach (FrameworkElement item in m_attachedItems)
                {
                    this.PART_ItemsPanel.Children.Add(item);
                }
            }

            VisualStateManager.GoToState(this, this.Orientation == Orientation.Horizontal ? kHorizontalState : kVerticalState, false);
            VisualStateManager.GoToState(this, kOverflowHiddenState, false);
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
        /// Holds the bar at its minimum size, as the measure found it, through MinWidth and MinHeight
        /// </summary>
        /// <remarks>
        /// A Width the app sets caps the bar's measure before MeasureOverride's answer is used (the framework clamps it
        /// between the min and max sizes), so returning a larger size from MeasureOverride is not enough to beat it.
        /// MinWidth beats Width, so the minimum goes onto MinWidth and MinHeight. WinUI3 has no coercion, so the bar sets
        /// them itself, to the larger of its minimum and what the app set on them (OnMinSizeChanged keeps the app's); a
        /// binding the app puts on either is replaced by that value. The minimum is only known once the items are
        /// measured, so it is held here, after the measure: the change invalidates the measure, and the layout pass
        /// measures the bar again before it finishes, at the size it then keeps.
        /// </remarks>
        protected override Size ArrangeOverride (Size finalSize)
        {
            if (m_measuredMinimumSize != m_heldMinimumSize)
            {
                m_heldMinimumSize = m_measuredMinimumSize;
                this.HoldMinimumSize();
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
            bool showsOverflowButton = this.ShowOverflowButton && layout.HasHiddenItems;
            VisualStateManager.GoToState(this, showsOverflowButton ? kOverflowShownState : kOverflowHiddenState, false);

            // 3. Report what is hidden, when it changed. An open overflow menu lists what was hidden, so it closes.
            List<FrameworkElement> hidden = layout.HiddenItemIndices.Select(index => items[index]).ToList();
            if (!hidden.SequenceEqual(m_hiddenItems))
            {
                m_hiddenItems.Clear();
                m_hiddenItems.AddRange(hidden);
                if (this.PART_OverflowButton?.IsOpen == true)
                {
                    this.PART_OverflowButton.IsOpen = false;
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
        internal List<MenuFlyoutItemBase> BuildOverflowMenu ()
        {
            var entries = new List<MenuFlyoutItemBase>();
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
                        entries.Add(new MenuFlyoutSeparator());
                        break;

                    case AJutToolbarButton button:
                        entries.Add(this.TrackOverflowEntry(
                            WithTemplatedIcon(
                                new MenuFlyoutItem { Text = button.Label, Icon = BuildMenuIcon(button.Icon, button.IconTemplate), IsEnabled = button.IsEnabled },
                                button.Icon,
                                button.IconTemplate
                            ),
                            button
                        ));
                        break;

                    case AJutToolbarRepeatButton repeatButton:
                        entries.Add(this.TrackOverflowEntry(
                            WithTemplatedIcon(
                                new MenuFlyoutItem { Text = repeatButton.Label, Icon = BuildMenuIcon(repeatButton.Icon, repeatButton.IconTemplate), IsEnabled = repeatButton.IsEnabled },
                                repeatButton.Icon,
                                repeatButton.IconTemplate
                            ),
                            repeatButton
                        ));
                        break;

                    case AJutToolbarToggleButton toggle:
                        entries.Add(this.TrackOverflowEntry(
                            WithTemplatedIcon(
                                new ToggleMenuFlyoutItem { Text = toggle.Label, Icon = BuildMenuIcon(toggle.Icon, toggle.IconTemplate), IsChecked = toggle.IsChecked == true, IsEnabled = toggle.IsEnabled },
                                toggle.Icon,
                                toggle.IconTemplate
                            ),
                            toggle
                        ));
                        break;

                    case AJutToolbarDropDownButton dropDown:
                        MenuFlyoutSubItem submenu = WithTemplatedIcon(
                            new MenuFlyoutSubItem { Text = dropDown.Label, Icon = BuildMenuIcon(dropDown.Icon, dropDown.IconTemplate), IsEnabled = dropDown.IsEnabled },
                            dropDown.Icon,
                            dropDown.IconTemplate
                        );
                        this.AddMenuItemCopies(submenu.Items, dropDown.MenuItems);
                        entries.Add(submenu);
                        break;
                }
            }

            return entries;
        }

        /// <summary>
        /// Does what picking a hidden item's overflow entry does: clicks a button or a repeat button once, toggles a toggle,
        /// and runs its Command. A disabled item takes nothing.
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
        // MinWidth and MinHeight become the larger of the bar's held minimum and what the app set on them
        private void HoldMinimumSize ()
        {
            m_isHoldingMinimumSize = true;
            this.MinWidth = Math.Max(m_appMinWidth, m_heldMinimumSize.Width);
            this.MinHeight = Math.Max(m_appMinHeight, m_heldMinimumSize.Height);
            m_isHoldingMinimumSize = false;
        }

        // Matches the attached items to Items: new toolbar items join (on the bar, so they are templated before the next
        //  layout measures them), removed ones leave, and anything that is not a toolbar item is logged and skipped
        private void SyncAttachedItems ()
        {
            foreach (FrameworkElement item in m_attachedItems.Where(attached => !this.Items.Contains(attached)).ToList())
            {
                ((IAJutToolbarItem)item).ToolbarItemCore.Toolbar = null;
                this.PART_ItemsPanel?.Children.Remove(item);
            }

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

            VisualStateManager.GoToState(this, this.Orientation == Orientation.Horizontal ? kHorizontalState : kVerticalState, false);
            this.InvalidateMeasure();
        }

        private double Along (Size size) => this.Orientation == Orientation.Horizontal ? size.Width : size.Height;

        private double Across (Size size) => this.Orientation == Orientation.Horizontal ? size.Height : size.Width;

        // An item is measured with nothing limiting it at each size, by showing that size's look for the measure and then
        //  its own again. Changing the look under a measure is safe here because each item ends the pass measured clean,
        //  the way a virtualizing panel changes its children while it measures. A hidden item is off the tree, and was
        //  templated while it was on the bar; if its measure comes back empty, its last lengths stand.
        private AJutToolbarItemMeasure MeasureItem (FrameworkElement item)
        {
            var unlimited = new Size(double.PositiveInfinity, double.PositiveInfinity);
            var toolbarItem = (IAJutToolbarItem)item;
            AJutToolbarItemCore core = toolbarItem.ToolbarItemCore;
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

            VisualStateManager.GoToState(this, kOverflowShownState, false);
            this.PART_OverflowButton.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double length = this.Along(this.PART_OverflowButton.DesiredSize);
            if (length > 0.0)
            {
                m_overflowButtonLength = length;
            }

            return m_overflowButtonLength;
        }

        // Takes what left the bar off the panel and puts what returns back in bar order, touching only the items whose
        //  place changed: each removal unloads an item, and an AJut button leaves its high contrast watch while unloaded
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
            foreach (MenuFlyoutItemBase entry in m_overflowEntryItems.Keys)
            {
                ((MenuFlyoutItem)entry).Click -= this.OverflowEntry_OnClick;
            }

            foreach (MenuFlyoutItem copy in m_copiedMenuItems.Keys)
            {
                copy.Click -= this.CopiedMenuItem_OnClick;
            }

            m_overflowEntryItems.Clear();
            m_copiedMenuItems.Clear();
            this.PART_OverflowButton.MenuItems.Clear();
            List<MenuFlyoutItemBase> entries = this.BuildOverflowMenu();
            this.NarrowCheckColumn(entries);
            this.StyleTemplatedIconEntries(entries);
            foreach (MenuFlyoutItemBase entry in entries)
            {
                this.PART_OverflowButton.MenuItems.Add(entry);
            }
        }

        // The stock menu leaves a wide column for a toggle's check, and every entry of a menu holding one pays for it. The
        //  overflow menu narrows it, a menu level at a time, since each submenu decides its own columns:
        //  - A toggle entry takes the overflow toggle style, whose check glyph has less room after it. The stock template
        //    sets that room as a literal, so no resource reaches it.
        //  - Every other entry of a level holding a toggle takes the narrower widths for the two stock resources its
        //    template reads the check and icon columns from, as lightweight styling through the entry's own Resources. A
        //    level with no toggle is left alone, since there the first of those resources is the icon's column instead.
        //  The widths and the toggle style are the overflow button's resources in AJutToolbar.xaml, so the look stays there.
        private void NarrowCheckColumn (IList<MenuFlyoutItemBase> level)
        {
            ResourceDictionary looks = this.PART_OverflowButton.Resources;
            if (!level.OfType<ToggleMenuFlyoutItem>().Any()
                || !looks.TryGetValue(kOverflowCheckColumnKey, out object checkColumn)
                || !looks.TryGetValue(kOverflowCheckAndIconColumnsKey, out object checkAndIconColumns)
                || !looks.TryGetValue(kOverflowToggleEntryStyleKey, out object toggleStyle))
            {
                foreach (MenuFlyoutSubItem submenu in level.OfType<MenuFlyoutSubItem>())
                {
                    this.NarrowCheckColumn(submenu.Items);
                }

                return;
            }

            foreach (MenuFlyoutItemBase entry in level)
            {
                if (entry is ToggleMenuFlyoutItem toggle)
                {
                    toggle.Style = (Style)toggleStyle;
                    continue;
                }

                entry.Resources[kStockCheckColumnKey] = checkColumn;
                entry.Resources[kStockCheckAndIconColumnsKey] = checkAndIconColumns;
                if (entry is MenuFlyoutSubItem submenu)
                {
                    this.NarrowCheckColumn(submenu.Items);
                }
            }
        }

        // The stock entry templates' icon slot holds only an icon element, so an entry showing a templated icon takes the
        //  bar's entry style for its kind, a copy of the stock one whose icon slot also draws OverflowEntryIcon with its
        //  template. Every other entry keeps the stock look. A toggle entry already has the overflow toggle style, which has
        //  the same slot (NarrowCheckColumn gives it to every toggle, since a toggle's level always holds a toggle).
        private void StyleTemplatedIconEntries (IEnumerable<MenuFlyoutItemBase> entries)
        {
            ResourceDictionary looks = this.PART_OverflowButton.Resources;
            foreach (MenuFlyoutItemBase entry in entries.Where(entry => GetOverflowEntryIconTemplate(entry) != null))
            {
                string styleKey = entry switch
                {
                    ToggleMenuFlyoutItem => null,
                    MenuFlyoutSubItem => kOverflowSubmenuEntryStyleKey,
                    MenuFlyoutItem => kOverflowEntryStyleKey,
                    _ => null,
                };

                if (styleKey != null && looks.TryGetValue(styleKey, out object style))
                {
                    entry.Style = (Style)style;
                }
            }
        }

        private MenuFlyoutItem TrackOverflowEntry (MenuFlyoutItem entry, FrameworkElement item)
        {
            m_overflowEntryItems[entry] = item;
            entry.Click -= this.OverflowEntry_OnClick;
            entry.Click += this.OverflowEntry_OnClick;
            return entry;
        }

        // The menu entry's icon, for every kind of item icon. A menu item takes only an icon element, and an element sits in
        //  one place at a time, so each entry gets its own, made from what the item shows: an icon source or an image source
        //  can back any number of elements, text becomes a FontIcon in the font the item draws it in, and a Geometry, which
        //  can back only one element and is already the bar's, becomes a PathIcon over a copy of it.
        //
        //  A templated icon has no icon element to be, since IconElement cannot be subclassed. Its entry gets a collapsed
        //  placeholder instead, and WithTemplatedIcon hands the icon and its template to the bar's entry templates, whose
        //  icon slot draws any content. The placeholder matters: the menu reserves its icon column, for every entry of a
        //  level, only where an entry's Icon is set, and an entry shows its icon slot only then.
        private static IconElement BuildMenuIcon (object icon, DataTemplate iconTemplate)
        {
            if (iconTemplate != null)
            {
                return new PathIcon { Visibility = Visibility.Collapsed };
            }

            return icon switch
            {
                IconSource iconSource => new IconSourceElement { IconSource = iconSource },
                ImageSource image => new ImageIcon { Source = image },
                Geometry geometry => geometry.Duplicate() is Geometry copy ? new PathIcon { Data = copy } : null,
                Uri uri => new ImageIcon { Source = UriToImageSourceConverter.ImageSourceFor(uri) },
                string text when text.Length > 0 => IconText.Classify(text) switch
                {
                    eIconTextKind.SymbolGlyph => new FontIcon { Glyph = text },
                    eIconTextKind.Emoji => new FontIcon { Glyph = text, FontFamily = new FontFamily(kEmojiFontFamily) },
                    _ => new FontIcon { Glyph = text, FontFamily = new FontFamily(kTextFontFamily) },
                },
                _ => null,
            };
        }

        // Hands a templated icon to the entry, for the bar's entry templates to draw (BuildMenuIcon gave it the placeholder).
        //  The icon goes as the item's own template takes it on the bar: a Uri as the image it names, since a binding into
        //  the slot's Content would hand on a Uri as text (AJutToolbarIconConverter says why), and a Geometry as a copy,
        //  since the bar's item already holds the original.
        private static TEntry WithTemplatedIcon<TEntry> (TEntry entry, object icon, DataTemplate iconTemplate) where TEntry : MenuFlyoutItemBase
        {
            if (iconTemplate == null)
            {
                return entry;
            }

            SetOverflowEntryIcon(entry, icon switch
            {
                Uri uri => UriToImageSourceConverter.ImageSourceFor(uri),
                Geometry geometry => geometry.Duplicate(),
                _ => icon,
            });
            SetOverflowEntryIconTemplate(entry, iconTemplate);
            return entry;
        }

        // A hidden drop down's submenu holds copies of its items, never the items themselves. A menu item sits in one menu
        //  at a time, and once a submenu has shown an item, WinUI3 keeps it parented there for a while after the menu
        //  closes: handing the items back to the drop down on close threw "No installed components were detected"
        //  (0x800F1000), and left the drop down's own menu half built. Copies are made fresh each time the menu opens, and
        //  picking one picks the item it copies, so the drop down's items never leave its own menu.
        private void AddMenuItemCopies (IList<MenuFlyoutItemBase> target, IEnumerable<MenuFlyoutItemBase> originals)
        {
            foreach (MenuFlyoutItemBase original in originals)
            {
                switch (original)
                {
                    case MenuFlyoutSeparator:
                        target.Add(new MenuFlyoutSeparator());
                        break;

                    case MenuFlyoutSubItem originalSubmenu:
                        var submenuCopy = new MenuFlyoutSubItem { Text = originalSubmenu.Text, Icon = CopyMenuIcon(originalSubmenu.Icon), IsEnabled = originalSubmenu.IsEnabled };
                        this.AddMenuItemCopies(submenuCopy.Items, originalSubmenu.Items);
                        target.Add(submenuCopy);
                        break;

                    case ToggleMenuFlyoutItem originalToggle:
                        target.Add(this.TrackMenuItemCopy(
                            new ToggleMenuFlyoutItem { Text = originalToggle.Text, Icon = CopyMenuIcon(originalToggle.Icon), IsChecked = originalToggle.IsChecked, IsEnabled = originalToggle.IsEnabled },
                            originalToggle
                        ));
                        break;

                    case MenuFlyoutItem originalItem:
                        target.Add(this.TrackMenuItemCopy(
                            new MenuFlyoutItem { Text = originalItem.Text, Icon = CopyMenuIcon(originalItem.Icon), IsEnabled = originalItem.IsEnabled },
                            originalItem
                        ));
                        break;
                }
            }
        }

        private MenuFlyoutItem TrackMenuItemCopy (MenuFlyoutItem copy, MenuFlyoutItem original)
        {
            m_copiedMenuItems[copy] = original;
            copy.Click -= this.CopiedMenuItem_OnClick;
            copy.Click += this.CopiedMenuItem_OnClick;
            return copy;
        }

        // A menu item raises Click only from inside the framework, so a pick goes through the original's own automation
        //  peer: Invoke on a MenuFlyoutItem raises its Click once and runs its Command, and Toggle on a ToggleMenuFlyoutItem
        //  flips IsChecked and raises its Click, both with the item off the visual tree, as it is while its drop down's own
        //  menu is closed. As with a button's peer, a disabled item is skipped rather than invoked.
        private static void PickDropDownMenuItem (MenuFlyoutItem original)
        {
            if (!original.IsEnabled)
            {
                return;
            }

            AutomationPeer peer = FrameworkElementAutomationPeer.CreatePeerForElement(original);
            if (original is ToggleMenuFlyoutItem && peer is IToggleProvider toggle)
            {
                toggle.Toggle();
            }
            else if (peer is IInvokeProvider invoke)
            {
                invoke.Invoke();
            }
        }

        // An icon element also sits in one place at a time, so a copy gets its own, made from what the original shows. A
        //  PathIcon's Geometry cannot be shared either, so its copy draws a copy of the Geometry.
        private static IconElement CopyMenuIcon (IconElement icon)
        {
            return icon switch
            {
                PathIcon path => path.Data?.Duplicate() is Geometry copy ? new PathIcon { Data = copy } : null,
                SymbolIcon symbol => new SymbolIcon(symbol.Symbol),
                FontIcon font => new FontIcon { Glyph = font.Glyph, FontFamily = font.FontFamily },
                BitmapIcon bitmap => new BitmapIcon { UriSource = bitmap.UriSource, ShowAsMonochrome = bitmap.ShowAsMonochrome },
                ImageIcon image => new ImageIcon { Source = image.Source },
                IconSourceElement iconSource => new IconSourceElement { IconSource = iconSource.IconSource },
                _ => null,
            };
        }
    }
}
