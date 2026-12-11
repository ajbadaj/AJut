namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidColor = Android.Graphics.Color;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;
    using Orientation = Android.Widget.Orientation;

    /// <summary>
    /// A bar of buttons, toggles and drop downs that gives way as it runs out of room. Items lose their labels (icon only,
    /// the label becoming the tooltip) as the bar's width runs short, as <see cref="HorizontalShrinkEffect"/> says, and what
    /// does not fit the bar's length hides, lowest <c>Priority</c> first. Hidden items are listed in
    /// <see cref="HiddenItems"/>, so an app can show them in its own menu, and in the bar's own overflow menu at its end,
    /// which <see cref="ShowOverflowButton"/> can turn off.
    /// </summary>
    /// <remarks>
    /// Items are <see cref="AJutToolbarButton"/>, <see cref="AJutToolbarRepeatButton"/>, <see cref="AJutToolbarToggleButton"/>,
    /// <see cref="AJutToolbarDropDownButton"/> and <see cref="AJutToolbarSeparator"/>, in <see cref="Items"/>; anything else
    /// is logged and skipped. In a layout, the views declared inside the tag become the items, in order, and
    /// ajutOrientation, ajutHorizontalShrinkEffect, ajutFixedShrinkWidth, ajutShowOverflowButton, ajutMinItemSize,
    /// ajutLabelOnlyShrinkEffect, ajutSurfaceColor, ajutBorderBrush, ajutBorderThickness and ajutCornerRadius set the
    /// matching properties. An item the app makes Gone is neither on the bar nor in the menu. The bar spans its
    /// <see cref="Orientation"/>, and its lengths are along it. An item with a label and no icon shrinks its label instead
    /// of losing it, as <see cref="LabelOnlyShrinkEffect"/> says, and every item is at least <see cref="MinItemSize"/> across
    /// and along. The bar is never smaller than its smallest look, border and padding included, even when its container
    /// asks for less. The layout is AJut.UX's <see cref="AJutToolbarRules"/>, the same on every stack.
    ///
    /// With the AJut theme loaded the bar sits on the banner surface, outlined in the common border, with rounded corners
    /// and its items inset from the border (<see cref="MobileLook.AJutToolbar"/>). Unthemed it draws nothing of its own but
    /// keeps a border width, so a <see cref="BorderBrush"/> set on it shows.
    /// </remarks>
    [Register("ajut.ux.controls.AJutToolbar")]
    public class AJutToolbar : ViewGroup
    {
        // The overflow button's name, for its tooltip and a screen reader
        private const string kOverflowButtonName = "More";

        // With the AJut theme loaded each key resolves through the palette; unthemed, the bar draws neither
        private static readonly ThemedColor kSurface = ThemedColor.FromArgb(MobileLook.AJutToolbar.Surface, 0x00000000, 0x00000000);
        private static readonly ThemedColor kBorder = ThemedColor.FromArgb(MobileLook.AJutToolbar.Border, 0x00000000, 0x00000000);

        // The items on this bar, in bar order: every one of Items that is a toolbar item
        private readonly List<View> m_attachedItems = new List<View>();
        private readonly List<View> m_hiddenItems = new List<View>();

        // What the last layout covered (the attached items the app has not made Gone), and what it decided for them
        private readonly List<View> m_laidOutItems = new List<View>();
        private AJutToolbarRules.Layout? m_layout;

        // The overflow menu's entries for buttons and toggles, with the item each picks, while it is built
        private readonly Dictionary<PopupMenuItem, View> m_overflowEntryItems = new Dictionary<PopupMenuItem, View>();

        private readonly GradientDrawable m_surface = new GradientDrawable();
        private IReadOnlyList<View>? m_hiddenItemsView;
        private OverflowMenuButton? m_overflowButton;
        private Orientation m_orientation = Orientation.Horizontal;
        private eToolbarShrinkEffect m_horizontalShrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow;
        private float? m_fixedShrinkWidth;
        private bool m_showOverflowButton = true;
        private int m_minItemSize;
        private eToolbarLabelOnlyShrinkEffect m_labelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
        private AndroidColor? m_surfaceColor;
        private AndroidColor? m_borderBrush;
        private int m_borderThickness;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbar (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AJutToolbar (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AJutToolbar (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        /// <summary>Used by the Android runtime to wrap a Java instance that already exists: nothing is read or made.</summary>
        protected AJutToolbar (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        // Views declared inside the tag were added as the bar's own children: they become its items
        protected override void OnFinishInflate ()
        {
            base.OnFinishInflate();
            var declared = new List<View>();
            for (int index = 0; index < this.ChildCount; ++index)
            {
                View? child = this.GetChildAt(index);
                if ((child != null) && !ReferenceEquals(child, m_overflowButton))
                {
                    declared.Add(child);
                }
            }

            foreach (View item in declared)
            {
                this.RemoveView(item);
                this.Items.Add(item);
            }
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when <see cref="HiddenItems"/> changes, as the bar lays itself out</summary>
        public event EventHandler<EventArgs>? HiddenItemsChanged;

        // Its own collection, so the handler lives exactly as long as the bar and needs no unsubscribe
        private void Items_OnCollectionChanged (object? sender, NotifyCollectionChangedEventArgs e) => this.SyncAttachedItems();

        // A pick from the overflow menu: the entry's own click, which a checkable entry raises after flipping itself
        private void OverflowEntry_OnClick (object? sender, EventArgs e)
        {
            if ((sender is PopupMenuItem entry) && m_overflowEntryItems.TryGetValue(entry, out View? item))
            {
                this.PickOverflowItem(item);
            }
        }

        // ===========[ Properties ]===================================
        /// <summary>Which way the bar spans; its lengths are along it. In a vertical bar each label sits beside its icon.</summary>
        public Orientation Orientation
        {
            get => m_orientation;
            set
            {
                m_orientation = value;
                foreach (AJutToolbarSeparator separator in m_attachedItems.OfType<AJutToolbarSeparator>())
                {
                    separator.SetBarOrientation(value);
                }

                this.RequestLayout();
            }
        }

        /// <summary>
        /// How items give way across the bar's width: by removing their labels (icon only). A label sits beside its icon
        /// in either orientation, so removing it only saves width: a horizontal bar removes labels as its length runs
        /// short, and a vertical bar as its width does, all together; a vertical bar short of height only hides. Defaults
        /// to RemoveLabelsOnOverflow.
        /// </summary>
        public eToolbarShrinkEffect HorizontalShrinkEffect
        {
            get => m_horizontalShrinkEffect;
            set
            {
                m_horizontalShrinkEffect = value;
                this.RequestLayout();
            }
        }

        /// <summary>
        /// For <see cref="eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth"/>: the bar's width, in pixels, below which every
        /// item's label goes, in either orientation. Unset (null), that setting acts as RemoveLabelsOnOverflow.
        /// </summary>
        public float? FixedShrinkWidth
        {
            get => m_fixedShrinkWidth;
            set
            {
                m_fixedShrinkWidth = value;
                this.RequestLayout();
            }
        }

        /// <summary>
        /// Whether the bar shows its own overflow button, listing the hidden items, while any are hidden. Off, an app shows
        /// <see cref="HiddenItems"/> itself.
        /// </summary>
        public bool ShowOverflowButton
        {
            get => m_showOverflowButton;
            set
            {
                m_showOverflowButton = value;
                this.RequestLayout();
            }
        }

        /// <summary>
        /// The least any item is across and along the bar, in pixels: every item is at least this wide and tall, the
        /// overflow button too, and an item with a label and no icon shrinks its label to it once small. With the border
        /// and padding, it is also the least the bar is across. Defaults to 35dp, a touch item's size; ajutMinItemSize sets
        /// it from a layout.
        /// </summary>
        public int MinItemSize
        {
            get => m_minItemSize;
            set
            {
                m_minItemSize = Math.Max(0, value);
                this.RequestLayout();
            }
        }

        /// <summary>
        /// How an item with a label and no icon gives way once the bar makes it small, having no icon to fall back on: its
        /// initials (the default), its label trimmed with an ellipsis, or its label cut off. Either way the text keeps clear
        /// of the item's padding, and the whole label becomes its tooltip. ajutLabelOnlyShrinkEffect sets it from a layout.
        /// </summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect
        {
            get => m_labelOnlyShrinkEffect;
            set
            {
                m_labelOnlyShrinkEffect = value;
                this.RequestLayout();
            }
        }

        /// <summary>The bar's overflow button, at its end: its right end, or the foot of a vertical bar</summary>
        public PopupMenuButton OverflowButton => m_overflowButton!;

        /// <summary>The bar's items, in bar order. In code, add an item here rather than with AddView.</summary>
        public ObservableCollection<View> Items { get; } = new ObservableCollection<View>();

        /// <summary>The items the bar has hidden, in bar order; <see cref="HiddenItemsChanged"/> says when it changes</summary>
        public IReadOnlyList<View> HiddenItems => m_hiddenItemsView ??= m_hiddenItems.AsReadOnly();

        /// <summary>
        /// The smallest the bar can be, in pixels, as its last measure found it: every item in its smallest look across, only
        /// the overflow button along, border and padding included. The bar measures at no less, even when its layout asks
        /// for less, so anything that sizes the bar (a slider, a splitter) stops here.
        /// </summary>
        public Size SmallestSize { get; private set; } = new Size(0, 0);

        /// <summary>
        /// The bar's fill. Null (the default) takes <see cref="MobileLook.AJutToolbar"/>'s surface with the AJut theme
        /// loaded, and none without it.
        /// </summary>
        public AndroidColor? SurfaceColor
        {
            get => m_surfaceColor;
            set
            {
                m_surfaceColor = value;
                this.RepaintSurface();
            }
        }

        /// <summary>
        /// The bar's border color. Null (the default) takes <see cref="MobileLook.AJutToolbar"/>'s border with the AJut theme
        /// loaded, and none without it.
        /// </summary>
        public AndroidColor? BorderBrush
        {
            get => m_borderBrush;
            set
            {
                m_borderBrush = value;
                this.RepaintSurface();
            }
        }

        /// <summary>The border's thickness, in pixels, inside which the padding and the items sit. Defaults to 1dp.</summary>
        public int BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = Math.Max(0, value);
                this.RepaintSurface();
                this.RequestLayout();
            }
        }

        /// <summary>The corner radius of the bar's fill and border, in pixels. Defaults to 6dp with the AJut theme loaded, and 0 without it.</summary>
        public float CornerRadius
        {
            get => m_surface.CornerRadius;
            set
            {
                m_surface.SetCornerRadius(value);
                this.Invalidate();
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Hands each item the bar's settings for how it sizes itself, before it is measured:
        /// <list type="bullet">
        /// <item><see cref="MinItemSize"/> and <see cref="LabelOnlyShrinkEffect"/>, as set on the bar. The overflow button
        /// takes MinItemSize as its minimum width and height, so it stays the size of a small item.</item>
        /// <item>The icon slot. Every item of a vertical bar keeps an icon-sized slot before its label while any of them has
        /// an icon, so all the labels start in one column, and an item with no icon shows the slot empty while its label
        /// shows whole. A horizontal bar, or one with no icons, keeps no slots. Items the bar has hidden count too, so the
        /// slots stay put while items hide and return.</item>
        /// </list>
        /// </summary>
        /// <param name="items">The items the bar lays out, each one an <see cref="IAJutToolbarItem"/></param>
        internal void ApplyItemSettings (IReadOnlyList<View> items)
        {
            bool keepsIconSlots = (m_orientation == Orientation.Vertical)
                && items.Any(item => ((IAJutToolbarItem)item).HasIcon);
            foreach (View item in items)
            {
                var toolbarItem = (IAJutToolbarItem)item;
                toolbarItem.KeepsIconSlot = keepsIconSlots;
                toolbarItem.MinItemSize = m_minItemSize;
                toolbarItem.LabelOnlyShrinkEffect = m_labelOnlyShrinkEffect;
            }

            // Set only when it changed, since each set asks for another layout pass
            if (m_overflowButton != null)
            {
                if (m_overflowButton.MinimumWidth != m_minItemSize)
                {
                    m_overflowButton.SetMinimumWidth(m_minItemSize);
                }

                if (m_overflowButton.MinimumHeight != m_minItemSize)
                {
                    m_overflowButton.SetMinimumHeight(m_minItemSize);
                }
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
        internal void LayOut (IReadOnlyList<View> items, IReadOnlyList<AJutToolbarItemMeasure> measures, double barLength, double overflowButtonLength, double barWidth = double.PositiveInfinity, double widestFullItemWidth = 0.0)
        {
            AJutToolbarRules.Layout layout = m_orientation == Orientation.Horizontal
                ? AJutToolbarRules.ComputeHorizontal(
                    measures,
                    barLength,
                    overflowButtonLength,
                    m_horizontalShrinkEffect,
                    m_fixedShrinkWidth
                )
                : AJutToolbarRules.ComputeVertical(
                    measures,
                    barLength,
                    overflowButtonLength,
                    barWidth,
                    widestFullItemWidth,
                    m_horizontalShrinkEffect,
                    m_fixedShrinkWidth
                );
            m_layout = layout;
            m_laidOutItems.Clear();
            m_laidOutItems.AddRange(items);

            // 1. Each item's size, and what leaves the bar
            var offBar = new HashSet<View>();
            for (int index = 0; index < items.Count; ++index)
            {
                ((IAJutToolbarItem)items[index]).IsSmall = layout.IsSmall[index];
                if (!layout.IsShown[index])
                {
                    offBar.Add(items[index]);
                }
            }

            this.SyncChildren(offBar);

            // 2. The overflow button shows only while something is hidden
            ViewStates overflowVisibility = (m_showOverflowButton && layout.HasHiddenItems) ? ViewStates.Visible : ViewStates.Gone;
            if ((m_overflowButton != null) && (m_overflowButton.Visibility != overflowVisibility))
            {
                m_overflowButton.Visibility = overflowVisibility;
            }

            // 3. Report what is hidden, when it changed. An open overflow menu lists what was hidden, so it closes.
            List<View> hidden = layout.HiddenItemIndices.Select(index => items[index]).ToList();
            if (!hidden.SequenceEqual(m_hiddenItems, ReferenceEqualityComparer.Instance))
            {
                m_hiddenItems.Clear();
                m_hiddenItems.AddRange(hidden);
                if (m_overflowButton?.IsOpen == true)
                {
                    m_overflowButton.IsOpen = false;
                }

                this.HiddenItemsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Builds the overflow menu's entries for the last layout's hidden items, in bar order: a button as an item, a toggle
        /// as a checkable item showing its state, a drop down as a submenu of its own menu items, and separators as dividers
        /// between groups. Each entry shows its item's label, icon and enabled state.
        /// </summary>
        /// <remarks>
        /// A drop down's submenu holds the drop down's own <see cref="PopupMenuItem"/>s rather than copies, as WinUI3 and WPF
        /// need: a PopupMenuItem is only what a menu is built from, each time it opens, and is in no view, so the same one
        /// can be listed by both menus, and picking it from either does the same thing.
        /// </remarks>
        internal List<PopupMenuItem> BuildOverflowMenu ()
        {
            foreach (PopupMenuItem entry in m_overflowEntryItems.Keys)
            {
                entry.Click -= this.OverflowEntry_OnClick;
            }

            m_overflowEntryItems.Clear();
            var entries = new List<PopupMenuItem>();
            if (m_layout == null)
            {
                return entries;
            }

            foreach (int index in m_layout.OverflowMenuIndices)
            {
                switch (m_laidOutItems[index])
                {
                    case AJutToolbarSeparator:
                        entries.Add(PopupMenuItem.CreateSeparator());
                        break;

                    case AJutToolbarButton button:
                        entries.Add(this.TrackOverflowEntry(
                            new PopupMenuItem(button.Label ?? string.Empty) { Icon = button.Icon, IsEnabled = button.Enabled },
                            button
                        ));
                        break;

                    case AJutToolbarRepeatButton repeatButton:
                        entries.Add(this.TrackOverflowEntry(
                            new PopupMenuItem(repeatButton.Label ?? string.Empty) { Icon = repeatButton.Icon, IsEnabled = repeatButton.Enabled },
                            repeatButton
                        ));
                        break;

                    case AJutToolbarToggleButton toggle:
                        entries.Add(this.TrackOverflowEntry(
                            new PopupMenuItem(toggle.Label ?? string.Empty)
                            {
                                Icon = toggle.Icon,
                                IsCheckable = true,
                                IsChecked = toggle.Checked,
                                IsEnabled = toggle.Enabled,
                            },
                            toggle
                        ));
                        break;

                    case AJutToolbarDropDownButton dropDown:
                        var submenu = new PopupMenuItem(dropDown.Label ?? string.Empty) { Icon = dropDown.Icon, IsEnabled = dropDown.Enabled };
                        foreach (PopupMenuItem menuItem in dropDown.MenuItems)
                        {
                            submenu.Items.Add(menuItem);
                        }

                        entries.Add(submenu);
                        break;
                }
            }

            return entries;
        }

        /// <summary>
        /// Does what picking a hidden item's overflow entry does: clicks a button, and toggles a toggle, as a tap would. A
        /// disabled item takes nothing.
        /// </summary>
        internal void PickOverflowItem (View item)
        {
            if (!item.Enabled)
            {
                return;
            }

            switch (item)
            {
                case AJutToolbarButton:
                case AJutToolbarRepeatButton:
                case AJutToolbarToggleButton:
                    // A toggle's PerformClick flips it before raising its click, as a tap does. A repeat button's clicks
                    //  once, since nothing holds it: only the click a press already made is skipped.
                    item.PerformClick();
                    break;
            }
        }

        protected override void OnMeasure (int widthMeasureSpec, int heightMeasureSpec)
        {
            bool isHorizontal = m_orientation == Orientation.Horizontal;
            int insetLeft = m_borderThickness + this.PaddingLeft;
            int insetTop = m_borderThickness + this.PaddingTop;
            int insetRight = m_borderThickness + this.PaddingRight;
            int insetBottom = m_borderThickness + this.PaddingBottom;
            int insetAlong = isHorizontal ? insetLeft + insetRight : insetTop + insetBottom;
            int insetAcross = isHorizontal ? insetTop + insetBottom : insetLeft + insetRight;

            // 1. The room the items get: what the bar is offered, less its own border and padding. Its length is along its
            //  orientation; its width also decides a vertical bar's labels.
            double barWidth = AvailableLength(widthMeasureSpec) - (insetLeft + insetRight);
            double barHeight = AvailableLength(heightMeasureSpec) - (insetTop + insetBottom);
            double barLength = isHorizontal ? barWidth : barHeight;

            // 2. The items laid out, with the bar's settings for how they size themselves (icon slots, MinItemSize and the
            //  label-only shrink), which their sizes include. An item the app made Gone takes no part.
            List<View> laidOut = m_attachedItems.Where(item => item.Visibility != ViewStates.Gone).ToList();
            this.ApplyItemSettings(laidOut);

            // 3. Each item's sizes: its length full and small, its thickness across the bar in its smallest look (labels
            //  removed, a label-only item's label shrunk), and the widest with its label
            var measures = new List<AJutToolbarItemMeasure>(laidOut.Count);
            var sizesByItem = new Dictionary<View, AJutToolbarItemSizes>(laidOut.Count, ReferenceEqualityComparer.Instance);
            int widestFullItemWidth = 0;
            foreach (View item in laidOut)
            {
                var toolbarItem = (IAJutToolbarItem)item;
                AJutToolbarItemSizes sizes = toolbarItem.MeasureSizes();
                sizesByItem[item] = sizes;
                measures.Add(
                    isHorizontal
                        ? new AJutToolbarItemMeasure(sizes.FullWidth, sizes.SmallWidth, toolbarItem.Priority, toolbarItem.IsSeparator, sizes.Height)
                        : new AJutToolbarItemMeasure(sizes.Height, sizes.Height, toolbarItem.Priority, toolbarItem.IsSeparator, sizes.SmallWidth)
                );

                if (!toolbarItem.IsSeparator)
                {
                    widestFullItemWidth = Math.Max(widestFullItemWidth, sizes.FullWidth);
                }
            }

            // 4. The overflow button's length, paid only once something hides, and its thickness
            int unlimited = MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);
            double overflowButtonLength = 0.0;
            double overflowButtonThickness = 0.0;
            if (m_showOverflowButton && (m_overflowButton != null))
            {
                m_overflowButton.Measure(unlimited, unlimited);
                overflowButtonLength = isHorizontal ? m_overflowButton.MeasuredWidth : m_overflowButton.MeasuredHeight;
                overflowButtonThickness = isHorizontal ? m_overflowButton.MeasuredHeight : m_overflowButton.MeasuredWidth;
            }

            this.LayOut(laidOut, measures, barLength, overflowButtonLength, barWidth, widestFullItemWidth);

            // The smallest the bar can be, both ways (steps 5 and 7 hold it). The arithmetic is shared by every stack, in
            //  AJutToolbarRules.ComputeSmallestSize: across, the thickest item in its smallest look, none under MinItemSize,
            //  or the overflow button; along, the overflow button, so when everything hides the button still fits. With the
            //  button off, or nothing on the bar to hide, only the border and padding are along.
            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(
                measures,
                m_minItemSize,
                overflowButtonLength,
                overflowButtonThickness,
                insetAlong,
                insetAcross
            );
            int minimumAcross = (int)Math.Ceiling(smallest.Across);
            int minimumAlong = (int)Math.Ceiling(smallest.Along);

            // 5. What is on the bar, at the sizes just decided, sets how thick the bar is across. Those come from step 3, not
            //  from measuring each item with nothing limiting it, which would give a vertical bar's shrunk label-only item
            //  its whole label's width. The bar is never thinner than its smallest look: a horizontal bar as tall as its
            //  tallest item, and a vertical one as wide as its widest small item, so a layout sized to it stops there rather
            //  than cutting its items. That minimum beats a smaller size the layout sets, the way a minimum width beats a
            //  width elsewhere: a view may measure larger than an exact spec, and its parent lays it out at what it measured,
            //  so the bar's surface never ends inside items it shows. Along the bar, the minimum is its overflow button
            //  (step 7).
            int naturalAcross = minimumAcross - insetAcross;
            for (int index = 0; index < this.ChildCount; ++index)
            {
                View child = this.GetChildAt(index)!;
                if (child.Visibility == ViewStates.Gone)
                {
                    continue;
                }

                if (sizesByItem.TryGetValue(child, out AJutToolbarItemSizes sizes))
                {
                    int across = isHorizontal ? sizes.Height : (((IAJutToolbarItem)child).IsSmall ? sizes.SmallWidth : sizes.FullWidth);
                    naturalAcross = Math.Max(naturalAcross, across);
                }
                else
                {
                    // The overflow button
                    child.Measure(unlimited, unlimited);
                    naturalAcross = Math.Max(naturalAcross, isHorizontal ? child.MeasuredHeight : child.MeasuredWidth);
                }
            }

            int acrossSize = Math.Max(minimumAcross, ResolveSize(naturalAcross + insetAcross, isHorizontal ? heightMeasureSpec : widthMeasureSpec));

            // 6. Each item stretches across the bar. Along it, a horizontal bar's shrunk label-only item takes exactly its
            //  small width, so its TextView trims or cuts its label there; on a vertical bar the stretch already does that.
            //  Every other item takes its natural length, measured again at MinItemSize where it comes up short, and a
            //  separator keeps its own. An exact width is only ever given to an item with no icon, so none is squeezed.
            int stretched = MeasureSpec.MakeMeasureSpec(Math.Max(0, acrossSize - insetAcross), MeasureSpecMode.Exactly);
            int leastAlong = MeasureSpec.MakeMeasureSpec(m_minItemSize, MeasureSpecMode.Exactly);
            int alongTotal = insetAlong;
            for (int index = 0; index < this.ChildCount; ++index)
            {
                View child = this.GetChildAt(index)!;
                if (child.Visibility == ViewStates.Gone)
                {
                    continue;
                }

                var toolbarItem = child as IAJutToolbarItem;
                bool keepsMinItemSize = toolbarItem is { IsSeparator: false };
                if (isHorizontal)
                {
                    if ((toolbarItem?.IsLabelShrunk == true) && sizesByItem.TryGetValue(child, out AJutToolbarItemSizes sizes))
                    {
                        child.Measure(MeasureSpec.MakeMeasureSpec(sizes.SmallWidth, MeasureSpecMode.Exactly), stretched);
                    }
                    else
                    {
                        child.Measure(unlimited, stretched);
                        if (keepsMinItemSize && (child.MeasuredWidth < m_minItemSize))
                        {
                            child.Measure(leastAlong, stretched);
                        }
                    }

                    alongTotal += child.MeasuredWidth;
                }
                else
                {
                    child.Measure(stretched, unlimited);
                    if (keepsMinItemSize && (child.MeasuredHeight < m_minItemSize))
                    {
                        child.Measure(stretched, leastAlong);
                    }

                    alongTotal += child.MeasuredHeight;
                }
            }

            // 7. The bar is never shorter than its minimum along
            int alongSize = Math.Max(minimumAlong, ResolveSize(alongTotal, isHorizontal ? widthMeasureSpec : heightMeasureSpec));
            this.SetMeasuredDimension(isHorizontal ? alongSize : acrossSize, isHorizontal ? acrossSize : alongSize);

            // 8. The minimum both ways is the bar's SmallestSize, replaced only when it changes
            int smallestWidth = isHorizontal ? minimumAlong : minimumAcross;
            int smallestHeight = isHorizontal ? minimumAcross : minimumAlong;
            if ((this.SmallestSize.Width != smallestWidth) || (this.SmallestSize.Height != smallestHeight))
            {
                this.SmallestSize = new Size(smallestWidth, smallestHeight);
            }
        }

        // The items run from the bar's start (its left, its right in a right to left layout, or its top), and the overflow
        //  button sits at its end
        protected override void OnLayout (bool changed, int l, int t, int r, int b)
        {
            bool isHorizontal = m_orientation == Orientation.Horizontal;
            bool isRightToLeft = isHorizontal && (this.LayoutDirection == Android.Views.LayoutDirection.Rtl);
            int width = r - l;
            int height = b - t;
            int insetLeft = m_borderThickness + this.PaddingLeft;
            int insetTop = m_borderThickness + this.PaddingTop;
            int insetRight = m_borderThickness + this.PaddingRight;
            int insetBottom = m_borderThickness + this.PaddingBottom;

            int offset = 0;
            for (int index = 0; index < this.ChildCount; ++index)
            {
                View child = this.GetChildAt(index)!;
                if ((child.Visibility == ViewStates.Gone) || ReferenceEquals(child, m_overflowButton))
                {
                    continue;
                }

                int childWidth = child.MeasuredWidth;
                int childHeight = child.MeasuredHeight;
                if (isHorizontal)
                {
                    int left = isRightToLeft ? width - insetRight - offset - childWidth : insetLeft + offset;
                    child.Layout(left, insetTop, left + childWidth, insetTop + childHeight);
                    offset += childWidth;
                }
                else
                {
                    child.Layout(insetLeft, insetTop + offset, insetLeft + childWidth, insetTop + offset + childHeight);
                    offset += childHeight;
                }
            }

            if ((m_overflowButton != null) && (m_overflowButton.Visibility != ViewStates.Gone))
            {
                int buttonWidth = m_overflowButton.MeasuredWidth;
                int buttonHeight = m_overflowButton.MeasuredHeight;
                if (isHorizontal)
                {
                    int left = isRightToLeft ? insetLeft : width - insetRight - buttonWidth;
                    m_overflowButton.Layout(left, insetTop, left + buttonWidth, insetTop + buttonHeight);
                }
                else
                {
                    int top = height - insetBottom - buttonHeight;
                    m_overflowButton.Layout(insetLeft, top, insetLeft + buttonWidth, top + buttonHeight);
                }
            }
        }

        // A night mode switch the activity handles itself (configChanges="uiMode") reaches the view here instead of
        // recreating it, and the themed colors depend on night mode, so repaint.
        protected override void OnConfigurationChanged (Configuration? newConfig)
        {
            base.OnConfigurationChanged(newConfig);
            this.RepaintSurface();
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            // 1. The look: themed, the surface's corners and the padding inside the border; unthemed, neither. The border
            //  keeps its width either way, so a BorderBrush set on an unthemed bar shows.
            float density = context.Resources?.DisplayMetrics?.Density ?? 1f;
            bool isThemed = ThemeColors.IsThemeLoaded;
            float cornerRadius = isThemed ? MobileLook.AJutToolbar.CornerRadius * density : 0f;
            m_borderThickness = (int)Math.Round(MobileLook.AJutToolbar.BorderThickness * density);
            m_minItemSize = (int)Math.Round(MobileLook.AJutToolbar.MinItemSize * density);
            bool hasLayoutPadding = false;
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutToolbar);
                m_orientation = (Orientation)values.GetInt(Resource.Styleable.AJutToolbar_ajutOrientation, (int)Orientation.Horizontal);
                m_horizontalShrinkEffect = (eToolbarShrinkEffect)values.GetInt(Resource.Styleable.AJutToolbar_ajutHorizontalShrinkEffect, (int)eToolbarShrinkEffect.RemoveLabelsOnOverflow);
                if (values.HasValue(Resource.Styleable.AJutToolbar_ajutFixedShrinkWidth))
                {
                    m_fixedShrinkWidth = values.GetDimension(Resource.Styleable.AJutToolbar_ajutFixedShrinkWidth, 0f);
                }

                m_showOverflowButton = values.GetBoolean(Resource.Styleable.AJutToolbar_ajutShowOverflowButton, true);
                m_minItemSize = Math.Max(0, values.GetDimensionPixelSize(Resource.Styleable.AJutToolbar_ajutMinItemSize, m_minItemSize));
                m_labelOnlyShrinkEffect = (eToolbarLabelOnlyShrinkEffect)values.GetInt(Resource.Styleable.AJutToolbar_ajutLabelOnlyShrinkEffect, (int)eToolbarLabelOnlyShrinkEffect.Initials);
                m_surfaceColor = AJutButtonCore.ReadColor(values, Resource.Styleable.AJutToolbar_ajutSurfaceColor);
                m_borderBrush = AJutButtonCore.ReadColor(values, Resource.Styleable.AJutToolbar_ajutBorderBrush);
                if (values.HasValue(Resource.Styleable.AJutToolbar_ajutBorderThickness))
                {
                    m_borderThickness = Math.Max(0, (int)Math.Round(values.GetDimension(Resource.Styleable.AJutToolbar_ajutBorderThickness, 0f)));
                }

                cornerRadius = values.GetDimension(Resource.Styleable.AJutToolbar_ajutCornerRadius, cornerRadius);
                hasLayoutPadding = values.HasValue(Resource.Styleable.AJutToolbar_android_padding)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingHorizontal)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingVertical)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingLeft)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingTop)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingRight)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingBottom)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingStart)
                    || values.HasValue(Resource.Styleable.AJutToolbar_android_paddingEnd);
                values.Recycle();
            }

            m_surface.SetCornerRadius(cornerRadius);
            this.Background = m_surface;
            if (isThemed && !hasLayoutPadding)
            {
                int padding = (int)Math.Round(MobileLook.AJutToolbar.Padding * density);
                this.SetPadding(padding, padding, padding, padding);
            }

            this.RepaintSurface();

            // 2. The overflow button, the bar's own child, shown only while something is hidden
            m_overflowButton = new OverflowMenuButton(context, this)
            {
                Visibility = ViewStates.Gone,
            };
            this.AddView(m_overflowButton);

            this.Items.CollectionChanged += this.Items_OnCollectionChanged;
        }

        private static double AvailableLength (int measureSpec)
        {
            return MeasureSpec.GetMode(measureSpec) == MeasureSpecMode.Unspecified
                ? double.PositiveInfinity
                : MeasureSpec.GetSize(measureSpec);
        }

        private void RepaintSurface ()
        {
            Context context = this.Context!;
            m_surface.SetColor(m_surfaceColor ?? ThemeColors.Resolve(context, kSurface).ToAndroidColor());
            m_surface.SetStroke(m_borderThickness, m_borderBrush ?? ThemeColors.Resolve(context, kBorder).ToAndroidColor());
            this.Invalidate();
        }

        // Matches the attached items to Items: new toolbar items join (as children, so the next layout measures them), removed
        //  ones leave, and anything that is not a toolbar item is logged and skipped
        private void SyncAttachedItems ()
        {
            foreach (View item in m_attachedItems.Where(attached => !this.Items.Contains(attached)).ToList())
            {
                ((IAJutToolbarItem)item).Toolbar = null;
                if (this.IndexOfChild(item) >= 0)
                {
                    this.RemoveView(item);
                }
            }

            m_attachedItems.Clear();
            foreach (View? item in this.Items)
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
                toolbarItem.Toolbar = this;
                (item as AJutToolbarSeparator)?.SetBarOrientation(m_orientation);
                if (this.IndexOfChild(item) < 0)
                {
                    this.AddView(item, Math.Max(0, this.IndexOfChild(m_overflowButton)));
                }
            }

            this.RequestLayout();
        }

        // Takes what left the bar off it and puts what returns back in bar order, before the overflow button, touching only
        //  the items whose place changed. This runs inside the bar's own measure, so it adds and removes children "in
        //  layout", which asks for no further layout pass: the measure under way places them.
        private void SyncChildren (HashSet<View> offBar)
        {
            for (int index = this.ChildCount - 1; index >= 0; --index)
            {
                View child = this.GetChildAt(index)!;
                if (!ReferenceEquals(child, m_overflowButton) && (offBar.Contains(child) || !m_attachedItems.Contains(child)))
                {
                    this.RemoveViewInLayout(child);
                }
            }

            int position = 0;
            foreach (View item in m_attachedItems)
            {
                if (offBar.Contains(item))
                {
                    continue;
                }

                if ((position < this.ChildCount) && ReferenceEquals(this.GetChildAt(position), item))
                {
                    ++position;
                    continue;
                }

                if (this.IndexOfChild(item) >= 0)
                {
                    this.RemoveViewInLayout(item);
                }

                this.AddViewInLayout(item, position, item.LayoutParameters ?? this.GenerateDefaultLayoutParams(), true);
                ++position;
            }
        }

        // Built fresh each time it opens, so every entry's label, check and enabled state is current
        private void FillOverflowMenu ()
        {
            PopupMenuButton button = this.OverflowButton;
            button.MenuItems.Clear();
            foreach (PopupMenuItem entry in this.BuildOverflowMenu())
            {
                button.MenuItems.Add(entry);
            }
        }

        private PopupMenuItem TrackOverflowEntry (PopupMenuItem entry, View item)
        {
            m_overflowEntryItems[entry] = item;
            entry.Click -= this.OverflowEntry_OnClick;
            entry.Click += this.OverflowEntry_OnClick;
            return entry;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// The bar's overflow button: a PopupMenuButton showing Android's vertical dots, sized like a small item and drawn
        /// like the items (ghosted, symbol colored), that lists whatever is hidden at the moment its menu opens
        /// </summary>
        private sealed class OverflowMenuButton : PopupMenuButton
        {
            private readonly AJutToolbar? m_owner;

            public OverflowMenuButton (Context context, AJutToolbar owner) : base(context)
            {
                m_owner = owner;
                this.IsGhost = true;
                this.IsSymbolColored = true;

                float density = context.Resources?.DisplayMetrics?.Density ?? 1f;
                int paddingHorizontal = (int)Math.Round(MobileLook.AJutToolbar.ItemPaddingHorizontal * density);
                int paddingVertical = (int)Math.Round(MobileLook.AJutToolbar.ItemPaddingVertical * density);
                this.SetPaddingRelative(paddingHorizontal, paddingVertical, paddingHorizontal, paddingVertical);
                this.SetMinWidth(0);
                this.SetMinimumWidth(0);
                this.SetMinHeight(0);
                this.SetMinimumHeight(0);

                // The dots in place of the text and the chevron
                int iconSize = (int)Math.Round(MobileLook.AJutToolbar.IconSize * density);
                AJutToolbarGlyphDrawable dots = AJutToolbarGlyphDrawable.ForOverflowDots(this);
                dots.SetBounds(0, 0, iconSize, iconSize);
                this.Text = string.Empty;
                this.CompoundDrawablePadding = 0;
                this.SetCompoundDrawablesRelative(dots, null, null, null);
                this.ContentDescription = kOverflowButtonName;
                this.TooltipText = kOverflowButtonName;
            }

            private OverflowMenuButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
            {
            }

            // The bar's items' look, the symbol button's, rather than a PopupMenuButton's own
            protected override ThemedColor? GetOwnThemeDefault (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => null;

            private protected override void OnMenuOpening () => m_owner?.FillOverflowMenu();
        }
    }
}
