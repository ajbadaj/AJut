namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using AJut;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ AJutToolbar ]================================================
    // A bar of buttons, toggles and drop downs that gives way as it runs out of room. Items lose
    // their labels (icon only, the label becoming the tooltip) as the bar's width runs short, as
    // HorizontalShrinkEffect says, and what does not fit the bar's length hides, lowest Priority
    // first. Hidden items are listed in HiddenItems, so an app can show them in its own menu, and
    // in the bar's own overflow menu at its end, which ShowOverflowButton can turn off. The layout
    // is AJut.UX's AJutToolbarRules, the same on every stack.
    //
    // Items are AJutToolbarButton, AJutToolbarRepeatButton, AJutToolbarToggleButton,
    // AJutToolbarDropDownButton and AJutToolbarSeparator, in Items; anything else is logged and
    // skipped. An item the app hides (SetVisible) is neither on the bar nor in the menu.
    //
    // The bar spans its Orientation, and its lengths are along it. It asks for room for every item at
    // full size, and for no less than its smallest look, border and padding included (SmallestSize),
    // so GTK never makes it smaller than that and a window or a box that narrows it takes labels and
    // then items off it. An item with a label and no icon shrinks its label instead, as
    // LabelOnlyShrinkEffect says, and every item is at least MinItemSize across and along.
    //
    // What the bar takes off itself is still its child, and only not a visible one
    // (SetChildVisible), so it can be measured for its way back. An item's own Visible stays the
    // app's. GTK moves the keyboard on from an item that goes.
    //
    // With the AJut theme loaded the bar sits on the banner surface, outlined in the common border,
    // with rounded corners and its items inset from the border (MobileLook.AJutToolbar). Unthemed
    // it draws nothing of its own but keeps a border width, so a BorderBrush set on it shows.
    [GObject.Subclass<CustomWidget>]
    public partial class AJutToolbar : CustomWidget
    {
        private readonly AJutToolbarOverflowButton m_overflowButton = AJutToolbarOverflowButton.New();

        // The items on this bar, in bar order: every one of Items that is a toolbar item, once
        private readonly List<Gtk.Widget> m_attachedItems = new List<Gtk.Widget>();
        private readonly List<Gtk.Widget> m_hiddenItems = new List<Gtk.Widget>();

        // What the overflow menu lists as of the last layout: the hidden items, and the separators between their groups
        private readonly List<Gtk.Widget> m_overflowMenuItems = new List<Gtk.Widget>();

        // Where everything on the bar was put last, to tell when something moved
        private List<Place> m_places = new List<Place>();

        // The overflow menu's entries for buttons and toggles, each with the item it picks, while the menu lists them
        private readonly List<OverflowEntryPick> m_overflowPicks = new List<OverflowEntryPick>();

        private IReadOnlyList<Gtk.Widget> m_hiddenItemsView;
        private Gtk.Orientation m_orientation = Gtk.Orientation.Horizontal;
        private eToolbarShrinkEffect m_horizontalShrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow;
        private double? m_fixedShrinkWidth;
        private bool m_showOverflowButton = true;
        private double m_minItemSize = MobileLook.AJutToolbar.DesktopMinItemSize;
        private eToolbarLabelOnlyShrinkEffect m_labelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
        private ColorArgb? m_surfaceColor;
        private ColorArgb? m_borderBrush;
        private double m_borderThickness = MobileLook.AJutToolbar.BorderThickness;
        private double? m_cornerRadius;
        private AJutButton.ButtonPadding? m_padding;

        // What a layout leaves to be done once GTK is through placing widgets
        private bool m_isFinishQueued;
        private bool m_hasMovedItems;
        private bool m_hasNewHiddenItems;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes an empty bar</summary>
        public static AJutToolbar New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Toolbar;
            m_overflowButton.SetParent(this);
            m_overflowButton.SetChildVisible(false);

            // Its own collection, so the handler lives exactly as long as the bar and needs no unsubscribe
            this.Items.CollectionChanged += this.Items_OnCollectionChanged;
            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="HiddenItems"/> has changed, once the bar has laid itself out</summary>
        public event EventHandler<EventArgs> HiddenItemsChanged;

        private void Items_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.SyncAttachedItems();

        // The padding follows the theme, which only redraws as it changes. It may also have changed while the bar was in no window.
        private void OnOwnRealize (Gtk.Widget sender, EventArgs e)
        {
            ThemedColors.ThemeLoadedChanged -= this.OnThemeLoadedChanged;
            ThemedColors.ThemeLoadedChanged += this.OnThemeLoadedChanged;
            this.QueueResize();
        }

        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => ThemedColors.ThemeLoadedChanged -= this.OnThemeLoadedChanged;

        private void OnThemeLoadedChanged (object sender, EventArgs e) => this.QueueResize();

        // ===========[ Properties ]============================================
        /// <summary>Which way the bar spans; its lengths are along it. In a vertical bar each label sits beside its icon.</summary>
        public Gtk.Orientation Orientation
        {
            get => m_orientation;
            set
            {
                m_orientation = value;
                foreach (AJutToolbarSeparator separator in m_attachedItems.OfType<AJutToolbarSeparator>())
                {
                    separator.SetBarOrientation(value);
                }

                this.ApplyItemSettings();
            }
        }

        /// <summary>
        /// How items give way across the bar's width: by removing their labels (icon only). A label sits beside its icon in either
        /// orientation, so removing it only saves width: a horizontal bar removes labels as its length runs short, and a vertical
        /// bar as its width does, all together; a vertical bar short of height only hides. Defaults to RemoveLabelsOnOverflow.
        /// </summary>
        public eToolbarShrinkEffect HorizontalShrinkEffect
        {
            get => m_horizontalShrinkEffect;
            set
            {
                m_horizontalShrinkEffect = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// For <see cref="eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth"/>: the bar's width, in pixels, below which every item's
        /// label goes, in either orientation. Unset (null), that setting acts as RemoveLabelsOnOverflow.
        /// </summary>
        public double? FixedShrinkWidth
        {
            get => m_fixedShrinkWidth;
            set
            {
                m_fixedShrinkWidth = value;
                this.QueueResize();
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
                this.QueueResize();
            }
        }

        /// <summary>
        /// The least any item is across and along the bar, in pixels: every item is at least this wide and tall, and an item with a
        /// label and no icon shrinks its label to it once small. With the border and padding, it is also the least the bar is
        /// across. Defaults to 30, a desktop item's size.
        /// </summary>
        public double MinItemSize
        {
            get => m_minItemSize;
            set
            {
                m_minItemSize = value;
                this.ApplyItemSettings();
            }
        }

        /// <summary>
        /// How an item with a label and no icon gives way once the bar makes it small, having no icon to fall back on: its initials
        /// (the default), its label trimmed with an ellipsis, or its label cut off. Either way the text keeps clear of the item's
        /// padding, and the whole label becomes its tooltip.
        /// </summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect
        {
            get => m_labelOnlyShrinkEffect;
            set
            {
                m_labelOnlyShrinkEffect = value;
                this.ApplyItemSettings();
            }
        }

        /// <summary>The bar's overflow button, at its end: its trailing end, or the foot of a vertical bar</summary>
        public PopupMenuButton OverflowButton => m_overflowButton;

        /// <summary>The bar's items, in bar order. The bar parents each one, so add it here and nowhere else.</summary>
        public ObservableCollection<Gtk.Widget> Items { get; } = new ObservableCollection<Gtk.Widget>();

        /// <summary>The items the bar has hidden, in bar order; <see cref="HiddenItemsChanged"/> says when it changes</summary>
        public IReadOnlyList<Gtk.Widget> HiddenItems => m_hiddenItemsView ??= m_hiddenItems.AsReadOnly();

        /// <summary>The bar's fill. Null (the default) takes the banner surface with the AJut theme loaded, and none without it.</summary>
        public ColorArgb? SurfaceColor
        {
            get => m_surfaceColor;
            set
            {
                m_surfaceColor = value;
                this.QueueDraw();
            }
        }

        /// <summary>The bar's border color. Null (the default) takes the common border with the AJut theme loaded, and none without it.</summary>
        public ColorArgb? BorderBrush
        {
            get => m_borderBrush;
            set
            {
                m_borderBrush = value;
                this.QueueDraw();
            }
        }

        /// <summary>The border's thickness, in pixels, inside which the padding and the items sit. Defaults to 1, themed or not.</summary>
        public double BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = Math.Max(0.0, value);
                this.QueueResize();
            }
        }

        /// <summary>The corner radius of the bar's fill and border, in pixels. Null (the default) is 6 with the AJut theme loaded, and 0 without it.</summary>
        public double? CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.QueueDraw();
            }
        }

        /// <summary>The space between the border and the items, in pixels. Null (the default) is 5 all round with the AJut theme loaded, and none without it.</summary>
        public AJutButton.ButtonPadding? Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// The smallest the bar can be, measured now: every item in its smallest look across, only the overflow button along, border
        /// and padding included. It is the least the bar asks GTK for, so nothing that sizes the bar can make it smaller.
        /// </summary>
        public System.Drawing.Size SmallestSize
        {
            get
            {
                AJutToolbarRules.BarSize smallest = this.ComputeSmallestSize(this.MeasureItems());
                int along = (int)Math.Ceiling(smallest.Along);
                int across = (int)Math.Ceiling(smallest.Across);
                return this.IsHorizontal ? new System.Drawing.Size(along, across) : new System.Drawing.Size(across, along);
            }
        }

        private bool IsHorizontal => m_orientation == Gtk.Orientation.Horizontal;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Every item at full size along the bar and the thickest across it, and no less than <see cref="SmallestSize"/></summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // 1. The smallest, which GTK then keeps to
            List<ItemSize> sizes = this.MeasureItems();
            AJutToolbarRules.BarSize smallest = this.ComputeSmallestSize(sizes);
            Insets insets = this.FindInsets();
            if (orientation != m_orientation)
            {
                minimum = (int)Math.Ceiling(smallest.Across);
                natural = sizes.Count == 0 ? 0 : sizes.Max(size => this.IsHorizontal ? size.Height : size.FullWidth);
                natural += this.IsHorizontal ? insets.Vertical : insets.Horizontal;
                return;
            }

            // 2. Everything at full size. The rules say which separators show with everything on the bar.
            minimum = (int)Math.Ceiling(smallest.Along);
            natural = this.IsHorizontal ? insets.Horizontal : insets.Vertical;
            List<AJutToolbarItemMeasure> measures = this.ToMeasures(sizes);
            AJutToolbarRules.Layout full = AJutToolbarRules.ComputeHorizontal(measures, Double.PositiveInfinity, 0.0, eToolbarShrinkEffect.Never, null);
            for (int index = 0; index < measures.Count; ++index)
            {
                if (full.IsShown[index])
                {
                    natural += (int)measures[index].FullLength;
                }
            }
        }

        // Runs the rules for the bar's size, then places what is on the bar from its start (its leading edge, or its top) and the overflow
        //  button at its end. Each item stretches across the bar at its own length along it.
        //
        // GTK loses a resize that is asked for while it is placing widgets, so nothing here may ask for one, and nothing here may run an
        //  app's code, which could. An item going small only redraws, and what is left waits for FinishLayout.
        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            Insets insets = this.FindInsets();
            int barWidth = Math.Max(0, width - insets.Horizontal);
            int barHeight = Math.Max(0, height - insets.Vertical);
            List<ItemSize> sizes = this.MeasureItems();
            ItemSize overflowSize = MeasureItem(m_overflowButton);
            AJutToolbarRules.Layout layout = this.ComputeLayout(sizes, overflowSize, barWidth, barHeight);

            // 1. What is on the bar, in its place
            var places = new List<Place>(sizes.Count + 1);
            int offset = 0;
            for (int index = 0; index < sizes.Count; ++index)
            {
                ItemSize size = sizes[index];
                AJutToolbarItemCore core = ((IAJutToolbarItem)size.Item).Core;
                if (core != null)
                {
                    core.IsSmall = layout.IsSmall[index];
                }

                size.Item.SetChildVisible(layout.IsShown[index]);
                if (!layout.IsShown[index])
                {
                    continue;
                }

                int length = this.IsHorizontal
                    ? (layout.IsSmall[index] ? size.SmallWidth : size.FullWidth)
                    : size.Height;
                _Place(size.Item, offset, length);
                offset += length;
            }

            // 2. The overflow button, at the end, only while something is hidden
            bool showsOverflowButton = m_showOverflowButton && layout.HasHiddenItems;
            m_overflowButton.SetChildVisible(showsOverflowButton);
            if (showsOverflowButton)
            {
                int length = this.IsHorizontal ? overflowSize.SmallWidth : overflowSize.Height;
                _Place(m_overflowButton, (this.IsHorizontal ? barWidth : barHeight) - length, length);
            }

            // 3. What the menu lists, and what is hidden
            m_overflowMenuItems.Clear();
            m_overflowMenuItems.AddRange(layout.OverflowMenuIndices.Select(index => sizes[index].Item));
            this.SetHiddenItems(layout.HiddenItemIndices.Select(index => sizes[index].Item).ToList());
            if (!places.SequenceEqual(m_places))
            {
                m_places = places;
                m_hasMovedItems = true;
                this.QueueFinishLayout();
            }

            // A horizontal bar runs from its right where text does
            void _Place (Gtk.Widget item, int along, int length)
            {
                places.Add(new Place(item, along, length));
                if (!this.IsHorizontal)
                {
                    PlaceChild(item, insets.Left, insets.Top + along, barWidth, length);
                    return;
                }

                bool isRightToLeft = this.GetDirection() == Gtk.TextDirection.Rtl;
                PlaceChild(item, insets.Left + (isRightToLeft ? barWidth - along - length : along), insets.Top, length, barHeight);
            }
        }

        /// <summary>The fill and border, and the items over them</summary>
        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            double cornerRadius = m_cornerRadius ?? (ThemedColors.IsThemeLoaded ? MobileLook.AJutToolbar.CornerRadius : 0.0);
            snapshot.AppendRoundedSurface(
                this.GetWidth(),
                this.GetHeight(),
                cornerRadius,
                m_surfaceColor ?? ThemedColors.Get(ThemedColorKeys.AJutToolbar_Surface),
                m_borderBrush ?? ThemedColors.Get(ThemedColorKeys.AJutToolbar_Border),
                m_borderThickness
            );

            foreach (Gtk.Widget item in m_attachedItems)
            {
                this.SnapshotChild(item, snapshot);
            }

            this.SnapshotChild(m_overflowButton, snapshot);
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// Called by an item whose icon, label or visibility changed. An item the app has just hidden leaves the overflow menu and
        /// <see cref="HiddenItems"/> here, since a bar that isn't showing has no next layout to do it in.
        /// </summary>
        internal void OnItemChanged ()
        {
            this.ApplyItemSettings();
            this.DropGoneHiddenItems();
        }

        /// <summary>
        /// Fills the overflow menu, as it opens, with an entry for each hidden item, in bar order: a button or repeat button as an
        /// item, a toggle as a checkable item showing its state, a drop down as a submenu of its own menu items, and separators as
        /// dividers between groups. Each entry shows its item's label, icon and enabled state as they are now.
        /// </summary>
        /// <remarks>
        /// A drop down's submenu holds the drop down's own <see cref="PopupMenuItem"/>s rather than copies: a PopupMenuItem is only
        /// what a menu is built from, each time it opens, so both menus can list the same one, and picking it from either does the
        /// same thing.
        /// </remarks>
        internal void FillOverflowMenu ()
        {
            this.ClearOverflowMenu();
            foreach (Gtk.Widget item in m_overflowMenuItems)
            {
                // The app may have hidden one, or taken it off the bar, since the last layout
                if (!item.GetVisible() || !m_attachedItems.Contains(item))
                {
                    continue;
                }

                AJutToolbarItemCore core = ((IAJutToolbarItem)item).Core;
                if (core == null)
                {
                    m_overflowButton.MenuItems.Add(PopupMenuItem.CreateSeparator());
                    continue;
                }

                var entry = new PopupMenuItem(core.Label ?? String.Empty) { Icon = core.Icon, IsEnabled = item.IsSensitive() };
                m_overflowButton.MenuItems.Add(entry);
                if (item is AJutToolbarDropDownButton dropDown)
                {
                    foreach (PopupMenuItem menuItem in dropDown.MenuItems)
                    {
                        entry.Items.Add(menuItem);
                    }

                    // With nothing in it there is nothing to open, and it would show as an entry that can be picked and does nothing
                    entry.IsEnabled &= dropDown.MenuItems.Any(menuItem => !menuItem.IsSeparator);
                    continue;
                }

                if (item is AJutToolbarToggleButton toggle)
                {
                    entry.IsCheckable = true;
                    entry.IsChecked = toggle.IsChecked;
                }

                m_overflowPicks.Add(new OverflowEntryPick(entry, (ManagedButton)item));
            }
        }

        private void ClearOverflowMenu ()
        {
            foreach (OverflowEntryPick pick in m_overflowPicks)
            {
                pick.Detach();
            }

            m_overflowPicks.Clear();
            m_overflowButton.MenuItems.Clear();
        }

        private static ItemSize MeasureItem (Gtk.Widget item)
        {
            item.Measure(Gtk.Orientation.Horizontal, -1, out int smallWidth, out int fullWidth, out _, out _);
            item.Measure(Gtk.Orientation.Vertical, -1, out _, out int height, out _, out _);
            return new ItemSize(item, smallWidth, fullWidth, height);
        }

        // An item the app hid takes no part
        private List<ItemSize> MeasureItems () => m_attachedItems.Where(item => item.GetVisible()).Select(MeasureItem).ToList();

        private List<AJutToolbarItemMeasure> ToMeasures (List<ItemSize> sizes)
        {
            var measures = new List<AJutToolbarItemMeasure>(sizes.Count);
            foreach (ItemSize size in sizes)
            {
                AJutToolbarItemCore core = ((IAJutToolbarItem)size.Item).Core;
                int priority = core?.Priority ?? 0;
                measures.Add(this.IsHorizontal
                    ? new AJutToolbarItemMeasure(size.FullWidth, size.SmallWidth, priority, core == null, size.Height)
                    : new AJutToolbarItemMeasure(size.Height, size.Height, priority, core == null, size.SmallWidth));
            }

            return measures;
        }

        private AJutToolbarRules.Layout ComputeLayout (List<ItemSize> sizes, ItemSize overflowSize, int barWidth, int barHeight)
        {
            List<AJutToolbarItemMeasure> measures = this.ToMeasures(sizes);
            if (this.IsHorizontal)
            {
                return AJutToolbarRules.ComputeHorizontal(
                    measures,
                    barWidth,
                    m_showOverflowButton ? overflowSize.SmallWidth : 0.0,
                    m_horizontalShrinkEffect,
                    m_fixedShrinkWidth
                );
            }

            double widestFullItemWidth = 0.0;
            for (int index = 0; index < sizes.Count; ++index)
            {
                if (!measures[index].IsSeparator)
                {
                    widestFullItemWidth = Math.Max(widestFullItemWidth, sizes[index].FullWidth);
                }
            }

            return AJutToolbarRules.ComputeVertical(
                measures,
                barHeight,
                m_showOverflowButton ? overflowSize.Height : 0.0,
                barWidth,
                widestFullItemWidth,
                m_horizontalShrinkEffect,
                m_fixedShrinkWidth
            );
        }

        // An overflow button that is off adds nothing
        private AJutToolbarRules.BarSize ComputeSmallestSize (List<ItemSize> sizes)
        {
            Insets insets = this.FindInsets();
            ItemSize overflowSize = MeasureItem(m_overflowButton);
            double overflowLength = this.IsHorizontal ? overflowSize.SmallWidth : overflowSize.Height;
            double overflowThickness = this.IsHorizontal ? overflowSize.Height : overflowSize.SmallWidth;
            return AJutToolbarRules.ComputeSmallestSize(
                this.ToMeasures(sizes),
                m_minItemSize,
                m_showOverflowButton ? overflowLength : 0.0,
                m_showOverflowButton ? overflowThickness : 0.0,
                this.IsHorizontal ? insets.Horizontal : insets.Vertical,
                this.IsHorizontal ? insets.Vertical : insets.Horizontal
            );
        }

        // The border and the padding, which the items sit inside, each side on whole pixels as widgets are
        private Insets FindInsets ()
        {
            double themed = ThemedColors.IsThemeLoaded ? MobileLook.AJutToolbar.Padding : 0.0;
            AJutButton.ButtonPadding padding = m_padding ?? new AJutButton.ButtonPadding(themed, themed, themed, themed);
            return new Insets(_Whole(padding.Left), _Whole(padding.Top), _Whole(padding.Right), _Whole(padding.Bottom));

            int _Whole (double side) => (int)Math.Ceiling(Math.Max(0.0, side) + m_borderThickness);
        }

        // Hands each item the bar's settings for how it sizes itself, whenever one of them changes:
        //  - MinItemSize and LabelOnlyShrinkEffect, as set on the bar. The overflow button takes MinItemSize too, so it stays
        //    the size of a small item.
        //  - The icon slot. A label sits beside its icon, so in a vertical bar, where the items stack, an item with no icon
        //    would start its label where the others' icons are. Once any item on a vertical bar has an icon, every item keeps
        //    an icon-sized slot, so all the labels start in one column. A horizontal bar's items sit side by side, with
        //    nothing to line up.
        private void ApplyItemSettings ()
        {
            bool reservesIconSlot = !this.IsHorizontal
                && m_attachedItems.Any(item => item.GetVisible() && (((IAJutToolbarItem)item).Core?.HasIcon == true));
            foreach (IAJutToolbarItem item in m_attachedItems)
            {
                if (item.Core != null)
                {
                    item.Core.ReservesIconSlot = reservesIconSlot;
                    item.Core.MinItemSize = m_minItemSize;
                    item.Core.LabelOnlyShrinkEffect = m_labelOnlyShrinkEffect;
                }
            }

            m_overflowButton.Core.MinItemSize = m_minItemSize;
            this.QueueResize();
        }

        // Matches the attached items to Items: new toolbar items join as children, removed ones leave, and anything that is not a toolbar
        //  item is logged and skipped
        private void SyncAttachedItems ()
        {
            var items = new List<Gtk.Widget>();
            foreach (Gtk.Widget item in this.Items)
            {
                if (item is not IAJutToolbarItem)
                {
                    Logger.LogError($"AJutToolbar skips a {item?.GetType().Name ?? "null"} in its Items: its items are AJutToolbarButton, AJutToolbarRepeatButton, AJutToolbarToggleButton, AJutToolbarDropDownButton and AJutToolbarSeparator");
                    continue;
                }

                if (!items.Contains(item))
                {
                    items.Add(item);
                }
            }

            // 1. What left. The bar forgets it before letting go of it, since that moves the keyboard focus and handlers run in the middle.
            List<Gtk.Widget> removed = m_attachedItems.Where(item => !items.Contains(item)).ToList();
            m_attachedItems.Clear();
            m_attachedItems.AddRange(items);
            foreach (Gtk.Widget item in removed)
            {
                this.LetItemGo(item);
            }

            // 2. What is here, in bar order, which is the order Tab goes in. The overflow button stays last.
            Gtk.Widget previous = null;
            foreach (Gtk.Widget item in items)
            {
                if ((item.GetParent() != this) || (item.GetPrevSibling() != previous))
                {
                    item.InsertAfter(this, previous);
                }

                (item as AJutToolbarSeparator)?.SetBarOrientation(m_orientation);
                previous = item;
            }

            this.ApplyItemSettings();
            this.DropGoneHiddenItems();
        }

        // It goes as it came: at full size, and showing wherever it is put next
        private void LetItemGo (Gtk.Widget item)
        {
            this.ClearOverflowMenu();
            if (item.GetParent() == this)
            {
                item.Unparent();
            }

            item.SetChildVisible(true);
            AJutToolbarItemCore core = ((IAJutToolbarItem)item).Core;
            if (core != null)
            {
                core.IsSmall = false;
                core.ReservesIconSlot = false;
            }
        }

        private void DropGoneHiddenItems ()
        {
            this.SetHiddenItems(m_hiddenItems.Where(item => item.GetVisible() && m_attachedItems.Contains(item)).ToList());
        }

        private void SetHiddenItems (List<Gtk.Widget> hidden)
        {
            if (!hidden.SequenceEqual(m_hiddenItems))
            {
                m_hiddenItems.Clear();
                m_hiddenItems.AddRange(hidden);
                m_hasNewHiddenItems = true;
                this.QueueFinishLayout();
            }
        }

        private void QueueFinishLayout ()
        {
            if (!m_isFinishQueued)
            {
                m_isFinishQueued = true;
                GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, this.FinishLayout);
            }
        }

        private bool FinishLayout ()
        {
            m_isFinishQueued = false;

            // Items moved under a pointer that may not have
            if (m_hasMovedItems)
            {
                m_hasMovedItems = false;
                this.AimPointerAgain();
            }

            // An open overflow menu lists what was hidden, so it closes
            if (m_hasNewHiddenItems)
            {
                m_hasNewHiddenItems = false;
                try
                {
                    m_overflowButton.IsOpen = false;
                    this.HiddenItemsChanged?.Invoke(this, EventArgs.Empty);
                }
                catch (Exception exc)
                {
                    // Let out of a GLib callback it would end the app
                    Logger.LogError("[AJutToolbar] What heard that the hidden items changed threw", exc);
                }
            }

            return GLib.Constants.SOURCE_REMOVE;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>An item's width when small and with its label, and its height, which is the same either way, in pixels</summary>
        private readonly record struct ItemSize (Gtk.Widget Item, int SmallWidth, int FullWidth, int Height);

        /// <summary>Where something on the bar was put, from the bar's start</summary>
        private readonly record struct Place (Gtk.Widget Item, int Along, int Length);

        /// <summary>The room on each side of the items that the border and the padding take</summary>
        private readonly record struct Insets (int Left, int Top, int Right, int Bottom)
        {
            public int Horizontal => this.Left + this.Right;
            public int Vertical => this.Top + this.Bottom;
        }

        /// <summary>
        /// One overflow menu entry's pick: the entry's click, which a checkable entry raises after flipping itself, does what a
        /// click on the hidden item would, and a held repeat button's one click. It holds the item, not the bar, so the overflow
        /// button, which keeps the entries, leads nothing back to the bar.
        /// </summary>
        private sealed class OverflowEntryPick
        {
            private readonly PopupMenuItem m_entry;
            private readonly ManagedButton m_item;

            public OverflowEntryPick (PopupMenuItem entry, ManagedButton item)
            {
                m_entry = entry;
                m_item = item;
                m_entry.Click += this.Entry_OnClick;
            }

            public void Detach () => m_entry.Click -= this.Entry_OnClick;

            // The app may have hidden the item while the menu was open. PerformClick does nothing for a disabled one.
            private void Entry_OnClick (object sender, EventArgs e)
            {
                if (m_item.GetVisible())
                {
                    m_item.PerformClick();
                }
            }
        }
    }
}
