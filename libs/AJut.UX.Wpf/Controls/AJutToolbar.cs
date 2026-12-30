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
    using AJut.UX.Theming;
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
    /// An item with a label and no icon shrinks its label instead of losing it, as <see cref="LabelOnlyShrinkEffect"/> says,
    /// and every item is at least <see cref="MinItemSize"/> across and along. The bar never asks for less than its smallest
    /// look, border and padding included, and lays itself out at no less; it leaves the app's MinWidth and MinHeight alone.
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

        // Of those drop downs' submenus, the copies that hold data with the submenu each copies, and the last click passed on
        private readonly Dictionary<MenuItem, MenuItem> m_copiedDataSubmenus = new Dictionary<MenuItem, MenuItem>();
        private RoutedEventArgs m_passedOnClick;
        private Size m_overflowButtonSize;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutToolbar ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutToolbar), new FrameworkPropertyMetadata(typeof(AJutToolbar)));
            FocusableProperty.OverrideMetadata(typeof(AJutToolbar), new FrameworkPropertyMetadata(false));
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

        // An entry a submenu made from data has no original to pick: it runs the Command its style gives it by itself, and
        //  its Click bubbles to its submenu, which is where an app hears it. So the click is raised on the submenu's
        //  original, still with the picked entry, whose Header and DataContext are the data, as its OriginalSource. It
        //  bubbles on from there, so a submenu further out leaves it alone. (Its Source is the submenu, not the entry:
        //  raising an event always sets it to the element it is raised on.)
        private void CopiedDataSubmenu_OnClick (object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(e, m_passedOnClick)
                || (e.OriginalSource is not MenuItem picked)
                || m_copiedMenuItems.ContainsKey(picked)
                || !m_copiedDataSubmenus.TryGetValue((MenuItem)sender, out MenuItem original))
            {
                return;
            }

            m_passedOnClick = e;
            original.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, picked));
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

        public static readonly DependencyProperty MinItemSizeProperty = DPUtils.Register(_ => _.MinItemSize, (double)MobileLook.AJutToolbar.DesktopMinItemSize, (d, e) => d.InvalidateMeasure());
        /// <summary>
        /// The least any item is across and along the bar: every item is at least this wide and tall, the overflow button
        /// included, and an item with a label and no icon shrinks its label to it once small. With the border and padding,
        /// it is also the least the bar is across. Defaults to 30, a desktop item's size.
        /// </summary>
        public double MinItemSize
        {
            get => (double)this.GetValue(MinItemSizeProperty);
            set => this.SetValue(MinItemSizeProperty, value);
        }

        public static readonly DependencyProperty LabelOnlyShrinkEffectProperty = DPUtils.Register(_ => _.LabelOnlyShrinkEffect, eToolbarLabelOnlyShrinkEffect.Initials, (d, e) => d.InvalidateMeasure());
        /// <summary>
        /// How an item with a label and no icon gives way once the bar makes it small, having no icon to fall back on: its
        /// initials (the default), its label trimmed with an ellipsis, or its label cut off. It shrinks into the icon column,
        /// its text keeps clear of its padding, and its whole label becomes its tooltip. On a horizontal bar it shrinks to
        /// MinItemSize, unless its initials need more; on a vertical bar its label is trimmed to the bar's width.
        /// </summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect
        {
            get => (eToolbarLabelOnlyShrinkEffect)this.GetValue(LabelOnlyShrinkEffectProperty);
            set => this.SetValue(LabelOnlyShrinkEffectProperty, value);
        }

        public static readonly DependencyProperty CornerRadiusProperty = DPUtils.Register(_ => _.CornerRadius);
        /// <summary>The corners of the bar's border</summary>
        public CornerRadius CornerRadius
        {
            get => (CornerRadius)this.GetValue(CornerRadiusProperty);
            set => this.SetValue(CornerRadiusProperty, value);
        }

        private static readonly DependencyPropertyKey SmallestSizePropertyKey = DPUtils.RegisterReadOnly(_ => _.SmallestSize);
        public static readonly DependencyProperty SmallestSizeProperty = SmallestSizePropertyKey.DependencyProperty;
        /// <summary>
        /// The smallest the bar can be, as its last measure found it: every item in its smallest look across, only the
        /// overflow button along, border and padding included. The bar never asks for less, and a Width or Height below it
        /// cuts the bar off, so anything that sizes the bar (a slider, a splitter) stops here.
        /// </summary>
        public Size SmallestSize
        {
            get => (Size)this.GetValue(SmallestSizeProperty);
            private set => this.SetValue(SmallestSizePropertyKey, value);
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

            // 2. The items laid out, and the bar's settings for how they size themselves, which their measures include. An
            //  item the app collapsed takes no part.
            List<FrameworkElement> laidOut = m_attachedItems.Where(item => item.Visibility != Visibility.Collapsed).ToList();
            this.ApplyItemSettings(laidOut, barWidth);

            // 3. Each item's length full and small, its thickness across the bar in its smallest look, and the widest
            //  with its label
            var measures = new List<AJutToolbarItemMeasure>(laidOut.Count);
            double widestFullItemWidth = 0.0;
            foreach (FrameworkElement item in laidOut)
            {
                measures.Add(this.MeasureItem(item));
                widestFullItemWidth = Math.Max(widestFullItemWidth, ((IAJutToolbarItem)item).ToolbarItemCore.FullWidth);
            }

            // 4. The overflow button's length, paid only once something hides
            Size overflowButtonSize = this.ShowOverflowButton ? this.MeasureOverflowButton() : new Size();
            double overflowButtonLength = this.Along(overflowButtonSize);

            this.LayOut(laidOut, measures, barLength, overflowButtonLength, barWidth, widestFullItemWidth);
            Size desired = base.MeasureOverride(availableSize);

            // 5. The bar never asks for less than its minimum, so a container that sizes to it gives it at least that
            Size minimum = this.MinimumSize(measures, overflowButtonSize);
            return new Size(
                Math.Max(desired.Width, minimum.Width),
                Math.Max(desired.Height, minimum.Height)
            );
        }

        /// <summary>
        /// Hands each item the bar's settings for how it sizes itself, before it is measured: MinItemSize and
        /// LabelOnlyShrinkEffect as set on the bar, a vertical bar's width (which a shrunk label trims to), and the icon slot.
        /// A label sits beside its icon, so in a vertical bar, where the items stack, an item with no icon would start its
        /// label where the others' icons are: once any item on a vertical bar has an icon, every item keeps an icon-sized
        /// slot, so all the labels start in one column. A horizontal bar, or one with no icons, keeps no slots. Items the
        /// bar has hidden count too, so the slots stay put while items hide and return.
        /// </summary>
        /// <param name="items">The items the bar lays out, each one an <see cref="IAJutToolbarItem"/></param>
        /// <param name="barWidth">The bar's width inside its border and padding</param>
        internal void ApplyItemSettings (IReadOnlyList<FrameworkElement> items, double barWidth)
        {
            bool isVertical = this.Orientation == Orientation.Vertical;
            bool keepsIconSlots = isVertical && items.Any(item => ((IAJutToolbarItem)item).HasIcon);
            foreach (FrameworkElement item in items)
            {
                AJutToolbarItemCore core = ((IAJutToolbarItem)item).ToolbarItemCore;
                core.KeepsIconSlot = keepsIconSlots;
                core.MinItemSize = this.MinItemSize;
                core.LabelOnlyShrinkEffect = this.LabelOnlyShrinkEffect;
                core.VerticalBarWidth = isVertical ? barWidth : double.NaN;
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
        // The smallest the bar can be once everything that gives way has, border and padding included: across, its thickest
        //  item in its smallest look (labels removed, a label-only item's label shrunk, every item at least MinItemSize),
        //  or its overflow button; along, its overflow button, the one thing left once everything else hides.
        //
        // It is the bar's own, held in its own layout: the bar asks its container for at least this, and FrameworkElement
        //  arranges an element at the size it asked for when its slot is smaller, so its surface never ends inside its
        //  items. The bar leaves the app's MinWidth and MinHeight alone, so it cannot take more room than an app-set Width
        //  or Height gives it: FrameworkElement.MeasureCore clamps what an element asks for to its Width and Height before
        //  its container sees it, and only MinWidth beats Width. Below such a size, or in a slot smaller than this, the bar
        //  keeps its minimum and is clipped to the smaller size, as any element is whose content outgrows its Width. It is
        //  kept as SmallestSize, so whatever sets such a size can stop at it.
        //
        // The arithmetic is AJutToolbarRules.ComputeSmallestSize, shared by every stack; the measuring is the bar's own. An
        //  overflow button that is off was measured as nothing, so it adds nothing.
        private Size MinimumSize (List<AJutToolbarItemMeasure> measures, Size overflowButtonSize)
        {
            Thickness border = this.BorderThickness;
            Thickness padding = this.Padding;
            var insets = new Size(
                border.Left + border.Right + padding.Left + padding.Right,
                border.Top + border.Bottom + padding.Top + padding.Bottom
            );

            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(
                measures,
                this.MinItemSize,
                this.Along(overflowButtonSize),
                this.Across(overflowButtonSize),
                this.Along(insets),
                this.Across(insets)
            );

            this.SmallestSize = this.Orientation == Orientation.Horizontal
                ? new Size(smallest.Along, smallest.Across)
                : new Size(smallest.Across, smallest.Along);
            return this.SmallestSize;
        }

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
                    toolbarItem.IsSeparator,
                    core.SmallThickness
                );
            }

            if (toolbarItem.IsSeparator)
            {
                item.Measure(unlimited);
                double length = this.Along(item.DesiredSize);
                core.RememberLengths(length, length, item.DesiredSize.Width, 0.0);
                return new AJutToolbarItemMeasure(core.FullLength, core.FullLength, 0, true);
            }

            // A label-only item's shrunk look is sized from what its label sits in, so that goes first
            toolbarItem.MeasureShrunkLabel();

            toolbarItem.ShowLook(false, true);
            item.Measure(unlimited);
            double fullLength = this.Along(item.DesiredSize);
            double fullWidth = item.DesiredSize.Width;

            toolbarItem.ShowLook(true, true);
            item.Measure(unlimited);
            double smallLength = this.Along(item.DesiredSize);
            double smallThickness = this.Across(item.DesiredSize);

            toolbarItem.ShowLook(toolbarItem.IsSmall, false);
            core.RememberLengths(fullLength, smallLength, fullWidth, smallThickness);
            return new AJutToolbarItemMeasure(core.FullLength, core.SmallLength, toolbarItem.Priority, false, core.SmallThickness);
        }

        // Measured shown, since a collapsed button measures to nothing; LayOut then shows or hides it. Its MinWidth and
        //  MinHeight are the bar's MinItemSize (AJutToolbar.xaml), so it is the size of a small item at least.
        private Size MeasureOverflowButton ()
        {
            if (this.PART_OverflowButton == null)
            {
                return new Size();
            }

            this.ShowOverflowButtonPart(true);
            this.PART_OverflowButton.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size size = this.PART_OverflowButton.DesiredSize;
            if (size.Width > 0.0 && size.Height > 0.0)
            {
                m_overflowButtonSize = size;
            }

            return m_overflowButtonSize;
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

            foreach (MenuItem copy in m_copiedDataSubmenus.Keys)
            {
                copy.Click -= this.CopiedDataSubmenu_OnClick;
            }

            m_overflowEntryItems.Clear();
            m_copiedMenuItems.Clear();
            m_copiedDataSubmenus.Clear();
            m_passedOnClick = null;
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
        //  picking one picks the item it copies, so the drop down's items never leave its own menu. An item the app does
        //  not show there (Visibility) is left out here too.
        //
        // A submenu's items can also be data, from its ItemsSource or put in Items directly. Data can be in any number of
        //  menus, so it goes in as it is, and the submenu makes its entries the way the original does.
        private void AddMenuItemCopies (ItemCollection target, IEnumerable<object> originals)
        {
            foreach (object original in originals)
            {
                if (original is UIElement { Visibility: not Visibility.Visible })
                {
                    continue;
                }

                switch (original)
                {
                    case Separator:
                        target.Add(new Separator());
                        break;

                    case MenuItem originalItem when originalItem.HasItems:
                        var submenuCopy = new MenuItem { Header = CopyMenuHeader(originalItem), Icon = CopyMenuIcon(originalItem.Icon), IsEnabled = originalItem.IsEnabled };
                        if (originalItem.Items.Cast<object>().Any(item => item is not Visual))
                        {
                            this.MakeEntriesLike(originalItem, submenuCopy);
                        }

                        this.AddMenuItemCopies(submenuCopy.Items, originalItem.Items.Cast<object>());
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

                    // Any other element sits in one place at a time, and the drop down's own menu has it
                    case Visual:
                        break;

                    default:
                        target.Add(original);
                        break;
                }
            }
        }

        // Has a submenu's copy make its entries from data the way the original does: the look, and the Command or anything
        //  else an ItemContainerStyle sets, which binds from the item or from the submenu's DataContext. Only for a submenu
        //  holding data, since the style would reach the copies of menu items as well, and a Command it set on one would run
        //  beside the original's. A click on one of those entries is passed on (CopiedDataSubmenu_OnClick).
        private void MakeEntriesLike (MenuItem original, MenuItem copy)
        {
            copy.DataContext = original.DataContext;
            copy.DisplayMemberPath = original.DisplayMemberPath;
            copy.ItemTemplate = original.ItemTemplate;
            copy.ItemTemplateSelector = original.ItemTemplateSelector;
            copy.ItemStringFormat = original.ItemStringFormat;
            copy.ItemContainerStyle = original.ItemContainerStyle;
            copy.ItemContainerStyleSelector = original.ItemContainerStyleSelector;
            copy.UsesItemContainerTemplate = original.UsesItemContainerTemplate;
            copy.ItemContainerTemplateSelector = original.ItemContainerTemplateSelector;

            m_copiedDataSubmenus[copy] = original;
            copy.Click -= this.CopiedDataSubmenu_OnClick;
            copy.Click += this.CopiedDataSubmenu_OnClick;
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
