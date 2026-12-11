namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using AJut.UX.Theming;
    using CoreGraphics;
    using ObjCRuntime;
    using UIKit;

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
    /// is logged and skipped. An item the app hides (Hidden) is neither on the bar nor in the menu. The bar spans its
    /// <see cref="Orientation"/>, and its lengths are along it. It lays its items out by frame itself, so add them to Items,
    /// never as subviews. Its intrinsic size is every item at full size, and it gives way along its length before anything
    /// else does (low compression resistance), so a layout that narrows it removes labels and then hides items rather than
    /// clipping them. An item with a label and no icon shrinks its label instead, as <see cref="LabelOnlyShrinkEffect"/>
    /// says, and every item is at least <see cref="MinItemSize"/> across and along. Laid out by constraints, the bar never
    /// gets smaller than its smallest look, border and padding included, even when its container asks for less. The layout
    /// is AJut.UX's <see cref="AJutToolbarRules"/>, the same on every stack.
    ///
    /// With the AJut theme loaded the bar sits on the banner surface, outlined in the common border, with rounded corners
    /// and its items inset from the border (<see cref="MobileLook.AJutToolbar"/>). Unthemed it draws nothing of its own but
    /// keeps a border width, so a <see cref="BorderBrush"/> set on it shows.
    /// </remarks>
    public class AJutToolbar : UIView
    {
        // The overflow button's name, for its tooltip and VoiceOver
        private const string kOverflowButtonName = "More";

        // The items on this bar, in bar order: every one of Items that is a toolbar item
        private readonly List<UIView> m_attachedItems = new List<UIView>();
        private readonly List<UIView> m_hiddenItems = new List<UIView>();

        // What the last layout covered (the attached items the app has not hidden), and what it decided for them
        private readonly List<UIView> m_laidOutItems = new List<UIView>();
        private AJutToolbarRules.Layout m_layout;

        // The overflow menu's entries for buttons and toggles, each with the item it picks, while the menu lists them
        private readonly List<OverflowEntryPick> m_overflowPicks = new List<OverflowEntryPick>();

        private OverflowMenuButton m_overflowButton;
        private IReadOnlyList<UIView> m_hiddenItemsView;
        private UILayoutConstraintAxis m_orientation = UILayoutConstraintAxis.Horizontal;
        private eToolbarShrinkEffect m_horizontalShrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow;
        private nfloat? m_fixedShrinkWidth;
        private bool m_showOverflowButton = true;
        private nfloat m_minItemSize = MobileLook.AJutToolbar.MinItemSize;
        private eToolbarLabelOnlyShrinkEffect m_labelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
        private UIColor m_surfaceColor;
        private UIColor m_borderBrush;
        private nfloat m_borderThickness = MobileLook.AJutToolbar.BorderThickness;
        private nfloat? m_cornerRadius;
        private UIEdgeInsets? m_padding;

        // The bar's own minimum size, held while it is laid out by constraints (see UpdateMinimumSize)
        private NSLayoutConstraint m_minimumWidth;
        private NSLayoutConstraint m_minimumHeight;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbar () : base(CGRect.Empty)
        {
            this.Setup();
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native view.</summary>
        protected AJutToolbar (NativeHandle handle) : base(handle)
        {
            this.Setup();
        }

        private void Setup ()
        {
            m_overflowButton = new OverflowMenuButton(this) { Hidden = true };
            this.AddSubview(m_overflowButton);
            this.Items.CollectionChanged += this.Items_OnCollectionChanged;
            this.ApplyCompressionResistance();
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when <see cref="HiddenItems"/> changes, as the bar lays itself out</summary>
        public event EventHandler<EventArgs> HiddenItemsChanged;

        // Its own collection, so the handler lives exactly as long as the bar and needs no unsubscribe
        private void Items_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.SyncAttachedItems();

        // ===========[ Properties ]===================================
        /// <summary>Which way the bar spans; its lengths are along it. In a vertical bar each label sits beside its icon.</summary>
        public UILayoutConstraintAxis Orientation
        {
            get => m_orientation;
            set
            {
                m_orientation = value;
                foreach (AJutToolbarSeparator separator in m_attachedItems.OfType<AJutToolbarSeparator>())
                {
                    separator.SetBarOrientation(value);
                }

                this.ApplyCompressionResistance();
                this.OnLayoutInputChanged();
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
                this.OnLayoutInputChanged();
            }
        }

        /// <summary>
        /// For <see cref="eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth"/>: the bar's width, in points, below which every
        /// item's label goes, in either orientation. Unset (null), that setting acts as RemoveLabelsOnOverflow.
        /// </summary>
        public nfloat? FixedShrinkWidth
        {
            get => m_fixedShrinkWidth;
            set
            {
                m_fixedShrinkWidth = value;
                this.OnLayoutInputChanged();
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
                this.OnLayoutInputChanged();
            }
        }

        /// <summary>
        /// The least any item is across and along the bar, in points: every item is at least this wide and tall, and an item
        /// with a label and no icon shrinks its label to it once small. With the border and padding, it is also the least the
        /// bar is across. Defaults to 35, a touch item's size.
        /// </summary>
        public nfloat MinItemSize
        {
            get => m_minItemSize;
            set
            {
                m_minItemSize = value;
                this.OnLayoutInputChanged();
            }
        }

        /// <summary>
        /// How an item with a label and no icon gives way once the bar makes it small, having no icon to fall back on: its
        /// initials (the default), its label trimmed with an ellipsis, or its label cut off. Either way the text keeps clear of
        /// the item's padding, and the whole label becomes its tooltip.
        /// </summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect
        {
            get => m_labelOnlyShrinkEffect;
            set
            {
                m_labelOnlyShrinkEffect = value;
                this.OnLayoutInputChanged();
            }
        }

        /// <summary>The bar's overflow button, at its end: its trailing end, or the foot of a vertical bar</summary>
        public PopupMenuButton OverflowButton => m_overflowButton;

        /// <summary>The bar's items, in bar order. Add an item here rather than as a subview.</summary>
        public ObservableCollection<UIView> Items { get; } = new ObservableCollection<UIView>();

        /// <summary>The items the bar has hidden, in bar order; <see cref="HiddenItemsChanged"/> says when it changes</summary>
        public IReadOnlyList<UIView> HiddenItems => m_hiddenItemsView ??= m_hiddenItems.AsReadOnly();

        /// <summary>The bar's fill. Null (the default) takes the banner surface with the AJut theme loaded, and none without it.</summary>
        public UIColor SurfaceColor
        {
            get => m_surfaceColor;
            set
            {
                m_surfaceColor = value;
                this.SetNeedsLayout();
            }
        }

        /// <summary>The bar's border color. Null (the default) takes the common border with the AJut theme loaded, and none without it.</summary>
        public UIColor BorderBrush
        {
            get => m_borderBrush;
            set
            {
                m_borderBrush = value;
                this.SetNeedsLayout();
            }
        }

        /// <summary>The border's thickness, in points, inside which the padding and the items sit. Defaults to 1, themed or not.</summary>
        public nfloat BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = (nfloat)Math.Max(0.0, (double)value);
                this.OnLayoutInputChanged();
            }
        }

        /// <summary>The corner radius of the bar's fill and border, in points. Null (the default) is 6 with the AJut theme loaded, and 0 without it.</summary>
        public nfloat? CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.SetNeedsLayout();
            }
        }

        /// <summary>The space between the border and the items, in points. Null (the default) is 5 all round with the AJut theme loaded, and none without it.</summary>
        public UIEdgeInsets? Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.OnLayoutInputChanged();
            }
        }

        /// <summary>Every item at full size along the bar, and the thickest item across it, inside the border and padding</summary>
        public override CGSize IntrinsicContentSize
        {
            get
            {
                bool isHorizontal = m_orientation == UILayoutConstraintAxis.Horizontal;
                UIEdgeInsets insets = this.Insets();
                List<UIView> items = this.ItemsToLayOut();
                this.ApplyItemSettings(items);
                var measures = new List<AJutToolbarItemMeasure>(items.Count);
                double across = 0.0;
                foreach (UIView item in items)
                {
                    var toolbarItem = (IAJutToolbarItem)item;
                    AJutToolbarItemSizes sizes = toolbarItem.MeasureSizes();
                    measures.Add(ToMeasure(toolbarItem, sizes, isHorizontal));
                    across = Math.Max(across, isHorizontal ? sizes.Height : sizes.FullWidth);
                }

                // The rules decide which separators show with everything on the bar, so the walk over them is the same one
                AJutToolbarRules.Layout full = AJutToolbarRules.ComputeHorizontal(measures, double.PositiveInfinity, 0.0, eToolbarShrinkEffect.Never, null);
                double along = 0.0;
                for (int index = 0; index < measures.Count; ++index)
                {
                    if (full.IsShown[index])
                    {
                        along += measures[index].FullLength;
                    }
                }

                double insetAlong = isHorizontal ? (double)(insets.Left + insets.Right) : (double)(insets.Top + insets.Bottom);
                double insetAcross = isHorizontal ? (double)(insets.Top + insets.Bottom) : (double)(insets.Left + insets.Right);
                return isHorizontal
                    ? new CGSize((nfloat)(along + insetAlong), (nfloat)(across + insetAcross))
                    : new CGSize((nfloat)(across + insetAcross), (nfloat)(along + insetAlong));
            }
        }

        /// <summary>
        /// The smallest the bar can be, measured now: every item in its smallest look across, only the overflow button
        /// along, border and padding included. Laid out by constraints, the bar never gets smaller, even when its container
        /// asks for less, so anything that sizes the bar (a slider, a splitter) stops here.
        /// </summary>
        public CGSize SmallestSize
        {
            get
            {
                // The arithmetic is AJutToolbarRules.ComputeSmallestSize, shared by every stack; the measuring is the bar's
                //  own. An overflow button that is off adds nothing.
                bool isHorizontal = m_orientation == UILayoutConstraintAxis.Horizontal;
                List<UIView> items = this.ItemsToLayOut();
                this.ApplyItemSettings(items);
                var measures = new List<AJutToolbarItemMeasure>(items.Count);
                foreach (UIView item in items)
                {
                    var toolbarItem = (IAJutToolbarItem)item;
                    measures.Add(ToMeasure(toolbarItem, toolbarItem.MeasureSizes(), isHorizontal));
                }

                double overflowButtonLength = 0.0;
                double overflowButtonThickness = 0.0;
                if (m_showOverflowButton && (m_overflowButton != null))
                {
                    AJutToolbarItemSizes overflowSizes = m_overflowButton.MeasureSizes();
                    overflowButtonLength = isHorizontal ? overflowSizes.SmallWidth : overflowSizes.Height;
                    overflowButtonThickness = isHorizontal ? overflowSizes.Height : overflowSizes.SmallWidth;
                }

                UIEdgeInsets insets = this.Insets();
                AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(
                    measures,
                    (double)m_minItemSize,
                    overflowButtonLength,
                    overflowButtonThickness,
                    isHorizontal ? (double)(insets.Left + insets.Right) : (double)(insets.Top + insets.Bottom),
                    isHorizontal ? (double)(insets.Top + insets.Bottom) : (double)(insets.Left + insets.Right)
                );

                return isHorizontal
                    ? new CGSize((nfloat)smallest.Along, (nfloat)smallest.Across)
                    : new CGSize((nfloat)smallest.Across, (nfloat)smallest.Along);
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>A change to what sizes the bar changes its minimum too, so the bar's own constraints are brought up to date</summary>
        public override void InvalidateIntrinsicContentSize ()
        {
            base.InvalidateIntrinsicContentSize();
            this.SetNeedsUpdateConstraints();
        }

        public override void UpdateConstraints ()
        {
            this.UpdateMinimumSize();
            base.UpdateConstraints();
        }

        // Moved into a container, it may now be laid out by constraints
        public override void MovedToSuperview ()
        {
            base.MovedToSuperview();
            this.SetNeedsUpdateConstraints();
        }

        public override void LayoutSubviews ()
        {
            base.LayoutSubviews();
            this.PaintSurface();
            this.LayOutItems();
        }

        /// <summary>
        /// Lays the items out along a bar of barLength from their measures, per <see cref="AJutToolbarRules"/>: sets each
        /// one's IsSmall, takes hidden items off the bar and puts returning ones back, shows the overflow button while
        /// anything is hidden, and updates <see cref="HiddenItems"/>, raising <see cref="HiddenItemsChanged"/> when it
        /// changed. Places nothing: <see cref="LayoutSubviews"/> sets the frames after.
        /// </summary>
        /// <param name="barWidth">A vertical bar's width, which decides its labels; a horizontal bar's is its length</param>
        /// <param name="widestFullItemWidth">For a vertical bar, the width of its widest item with its label</param>
        internal AJutToolbarRules.Layout LayOut (IReadOnlyList<UIView> items, IReadOnlyList<AJutToolbarItemMeasure> measures, double barLength, double overflowButtonLength, double barWidth = double.PositiveInfinity, double widestFullItemWidth = 0.0)
        {
            double? fixedShrinkWidth = m_fixedShrinkWidth.HasValue ? (double)m_fixedShrinkWidth.Value : null;
            AJutToolbarRules.Layout layout = m_orientation == UILayoutConstraintAxis.Horizontal
                ? AJutToolbarRules.ComputeHorizontal(
                    measures,
                    barLength,
                    overflowButtonLength,
                    m_horizontalShrinkEffect,
                    fixedShrinkWidth
                )
                : AJutToolbarRules.ComputeVertical(
                    measures,
                    barLength,
                    overflowButtonLength,
                    barWidth,
                    widestFullItemWidth,
                    m_horizontalShrinkEffect,
                    fixedShrinkWidth
                );
            m_layout = layout;
            m_laidOutItems.Clear();
            m_laidOutItems.AddRange(items);

            // 1. Each item's size, and what leaves the bar
            var offBar = new HashSet<UIView>();
            for (int index = 0; index < items.Count; ++index)
            {
                ((IAJutToolbarItem)items[index]).IsSmall = layout.IsSmall[index];
                if (!layout.IsShown[index])
                {
                    offBar.Add(items[index]);
                }
            }

            this.SyncSubviews(offBar);

            // 2. The overflow button shows only while something is hidden
            bool hidesOverflowButton = !(m_showOverflowButton && layout.HasHiddenItems);
            if (m_overflowButton.Hidden != hidesOverflowButton)
            {
                m_overflowButton.Hidden = hidesOverflowButton;
            }

            // 3. Report what is hidden, when it changed. An open overflow menu lists what was hidden, so it closes.
            List<UIView> hidden = layout.HiddenItemIndices.Select(index => items[index]).ToList();
            if (!hidden.SequenceEqual(m_hiddenItems, ReferenceEqualityComparer.Instance))
            {
                m_hiddenItems.Clear();
                m_hiddenItems.AddRange(hidden);
                if (m_overflowButton.IsOpen)
                {
                    m_overflowButton.IsOpen = false;
                }

                this.HiddenItemsChanged?.Invoke(this, EventArgs.Empty);
            }

            return layout;
        }

        /// <summary>
        /// Builds the overflow menu's entries for the last layout's hidden items, in bar order: a button or repeat button as
        /// an item, a toggle as a checkable item showing its state, a drop down as a submenu of its own menu items, and
        /// separators as dividers between groups. Each entry shows its item's label, icon and enabled state.
        /// </summary>
        /// <remarks>
        /// A drop down's submenu holds the drop down's own <see cref="PopupMenuItem"/>s rather than copies: a PopupMenuItem is
        /// only what a menu is built from, each time it opens, and is in no view, so the same one can be listed by both
        /// menus, and picking it from either does the same thing.
        /// </remarks>
        internal List<PopupMenuItem> BuildOverflowMenu ()
        {
            foreach (OverflowEntryPick pick in m_overflowPicks)
            {
                pick.Detach();
            }

            m_overflowPicks.Clear();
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
                                IsChecked = toggle.IsChecked,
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
        /// Does what picking a hidden item's overflow entry does: taps a button, and toggles a toggle, as a tap would. A
        /// disabled item takes nothing.
        /// </summary>
        /// <remarks>
        /// A tap sends both events, so a handler on either hears it: TouchUpInside, and the primary action UIAction handlers
        /// and commands bound through BindingSet listen for. A toggle is not flipped here: with ChangesSelectionAsPrimaryAction
        /// on, UIKit flips a button's selection itself when its primary action is sent, from code as from a tap, and before
        /// the TouchUpInside handlers run, so they read the new value. Flipping it here as well flipped it twice, back to
        /// where it started (seen on the iOS 27 simulator).
        /// </remarks>
        internal static void PickOverflowItem (UIView item)
        {
            const UIControlEvent kTap = UIControlEvent.PrimaryActionTriggered | UIControlEvent.TouchUpInside;

            switch (item)
            {
                case AJutToolbarToggleButton toggle when toggle.Enabled:
                    toggle.SendActionForControlEvents(kTap);
                    break;

                case AJutToolbarButton button when button.Enabled:
                    button.SendActionForControlEvents(kTap);
                    break;

                // A menu pick is one tap: the events go once, and no touch is held for the button to repeat on
                case AJutToolbarRepeatButton repeatButton when repeatButton.Enabled:
                    repeatButton.SendActionForControlEvents(kTap);
                    break;
            }
        }

        // ===========[ Helper Methods ]===================================
        private static AJutToolbarItemMeasure ToMeasure (IAJutToolbarItem item, AJutToolbarItemSizes sizes, bool isHorizontal)
        {
            return isHorizontal
                ? new AJutToolbarItemMeasure(sizes.FullWidth, sizes.SmallWidth, item.Priority, item.IsSeparator, sizes.Height)
                : new AJutToolbarItemMeasure(sizes.Height, sizes.Height, item.Priority, item.IsSeparator, sizes.SmallWidth);
        }

        // The border and the padding, which the items sit inside
        private UIEdgeInsets Insets ()
        {
            nfloat padding = ThemedColors.IsThemeLoaded ? MobileLook.AJutToolbar.Padding : 0f;
            UIEdgeInsets inner = m_padding ?? new UIEdgeInsets(padding, padding, padding, padding);
            return new UIEdgeInsets(inner.Top + m_borderThickness, inner.Left + m_borderThickness, inner.Bottom + m_borderThickness, inner.Right + m_borderThickness);
        }

        // An item the app hid takes no part
        private List<UIView> ItemsToLayOut () => m_attachedItems.Where(item => !item.Hidden).ToList();

        // The bar's SmallestSize is held by two required constraints of the bar's own while the bar is laid out by
        //  constraints, so a container's size for it that is smaller loses, the way a XAML MinWidth beats Width. Set such a
        //  size below required priority: two required constraints that disagree are a conflict Auto Layout settles by
        //  dropping one. A bar placed by frame keeps no constraints, since its frame is the app's to set.
        private void UpdateMinimumSize ()
        {
            if (m_overflowButton == null)
            {
                return;
            }

            CGSize minimum = this.SmallestSize;
            m_minimumWidth ??= this.WidthAnchor.ConstraintGreaterThanOrEqualTo(0);
            m_minimumHeight ??= this.HeightAnchor.ConstraintGreaterThanOrEqualTo(0);
            m_minimumWidth.Constant = minimum.Width;
            m_minimumHeight.Constant = minimum.Height;

            bool isLaidOutByConstraints = !this.TranslatesAutoresizingMaskIntoConstraints;
            m_minimumWidth.Active = isLaidOutByConstraints;
            m_minimumHeight.Active = isLaidOutByConstraints;
        }

        // Hands each item the bar's settings for how it sizes itself, before it is measured:
        //  - MinItemSize and LabelOnlyShrinkEffect, as set on the bar. The overflow button takes MinItemSize too, so it stays
        //    the size of a small item.
        //  - The icon slot. A label sits beside its icon, so in a vertical bar, where the items stack, an item with no icon
        //    would start its label where the others' icons are. Once any item on a vertical bar has an icon, every item keeps
        //    an icon-sized slot, so all the labels start in one column. A horizontal bar's items sit side by side, with
        //    nothing to line up.
        private void ApplyItemSettings (List<UIView> items)
        {
            bool reservesIconSlot = (m_orientation == UILayoutConstraintAxis.Vertical) && items.Any(item => ((IAJutToolbarItem)item).HasIcon);
            foreach (UIView item in items)
            {
                var toolbarItem = (IAJutToolbarItem)item;
                toolbarItem.ReservesIconSlot = reservesIconSlot;
                toolbarItem.MinItemSize = (double)m_minItemSize;
                toolbarItem.LabelOnlyShrinkEffect = m_labelOnlyShrinkEffect;
            }

            m_overflowButton?.SetMinItemSize((double)m_minItemSize);
        }

        // A horizontal bar gives way along its width before its neighbors do, and a vertical one along its height, so a
        //  layout that narrows it removes labels and hides items rather than clipping them
        private void ApplyCompressionResistance ()
        {
            const float kGivesWay = 250f;
            const float kHolds = 750f;

            bool isHorizontal = m_orientation == UILayoutConstraintAxis.Horizontal;
            this.SetContentCompressionResistancePriority(isHorizontal ? kGivesWay : kHolds, UILayoutConstraintAxis.Horizontal);
            this.SetContentCompressionResistancePriority(isHorizontal ? kHolds : kGivesWay, UILayoutConstraintAxis.Vertical);
        }

        private void OnLayoutInputChanged ()
        {
            this.InvalidateIntrinsicContentSize();
            this.SetNeedsLayout();
        }

        // The layer takes CGColors, which freeze a dynamic (light/dark) color, so they are resolved here: UIKit lays the view
        //  out again when the appearance changes
        private void PaintSurface ()
        {
            bool isThemed = ThemedColors.IsThemeLoaded;
            UIColor surface = m_surfaceColor ?? (isThemed ? ThemedColors.Get(MobileLook.AJutToolbar.Surface) : null) ?? UIColor.Clear;
            UIColor border = m_borderBrush ?? (isThemed ? ThemedColors.Get(MobileLook.AJutToolbar.Border) : null) ?? UIColor.Clear;
            this.Layer.BackgroundColor = surface.GetResolvedColor(this.TraitCollection).CGColor;
            this.Layer.BorderColor = border.GetResolvedColor(this.TraitCollection).CGColor;
            this.Layer.BorderWidth = m_borderThickness;
            this.Layer.CornerRadius = m_cornerRadius ?? (isThemed ? MobileLook.AJutToolbar.CornerRadius : 0f);
        }

        // Measures every item, runs the rules for the bar's size, then places what is on the bar from its start (its
        //  leading edge, or its top) and the overflow button at its end. Each item stretches across the bar at its own
        //  length along it.
        private void LayOutItems ()
        {
            bool isHorizontal = m_orientation == UILayoutConstraintAxis.Horizontal;
            UIEdgeInsets insets = this.Insets();
            CGRect bounds = this.Bounds;
            double barWidth = Math.Max(0.0, (double)(bounds.Width - insets.Left - insets.Right));
            double barHeight = Math.Max(0.0, (double)(bounds.Height - insets.Top - insets.Bottom));

            // 1. Each item's lengths, and the widest with its label
            List<UIView> items = this.ItemsToLayOut();
            this.ApplyItemSettings(items);
            var sizes = new List<AJutToolbarItemSizes>(items.Count);
            var measures = new List<AJutToolbarItemMeasure>(items.Count);
            double widestFullItemWidth = 0.0;
            foreach (UIView item in items)
            {
                var toolbarItem = (IAJutToolbarItem)item;
                AJutToolbarItemSizes itemSizes = toolbarItem.MeasureSizes();
                sizes.Add(itemSizes);
                measures.Add(ToMeasure(toolbarItem, itemSizes, isHorizontal));
                if (!toolbarItem.IsSeparator)
                {
                    widestFullItemWidth = Math.Max(widestFullItemWidth, itemSizes.FullWidth);
                }
            }

            // 2. The overflow button's length, paid only once something hides
            AJutToolbarItemSizes overflowSizes = m_overflowButton.MeasureSizes();
            double overflowButtonLength = m_showOverflowButton ? (isHorizontal ? overflowSizes.SmallWidth : overflowSizes.Height) : 0.0;
            AJutToolbarRules.Layout layout = this.LayOut(
                items,
                measures,
                isHorizontal ? barWidth : barHeight,
                overflowButtonLength,
                barWidth,
                widestFullItemWidth
            );

            // 3. Place what is on the bar. A horizontal bar in a right to left layout runs from its right.
            bool isRightToLeft = isHorizontal && (this.EffectiveUserInterfaceLayoutDirection == UIUserInterfaceLayoutDirection.RightToLeft);
            double offset = 0.0;
            for (int index = 0; index < items.Count; ++index)
            {
                if (!layout.IsShown[index])
                {
                    continue;
                }

                UIView item = items[index];
                if (isHorizontal)
                {
                    double width = layout.IsSmall[index] ? sizes[index].SmallWidth : sizes[index].FullWidth;
                    double left = isRightToLeft ? (double)(bounds.Width - insets.Right) - offset - width : (double)insets.Left + offset;
                    item.Frame = new CGRect(left, (double)insets.Top, width, barHeight);
                    offset += width;
                }
                else
                {
                    item.Frame = new CGRect((double)insets.Left, (double)insets.Top + offset, barWidth, sizes[index].Height);
                    offset += sizes[index].Height;
                }
            }

            if (!m_overflowButton.Hidden)
            {
                if (isHorizontal)
                {
                    double width = overflowSizes.SmallWidth;
                    double left = isRightToLeft ? (double)insets.Left : (double)(bounds.Width - insets.Right) - width;
                    m_overflowButton.Frame = new CGRect(left, (double)insets.Top, width, barHeight);
                }
                else
                {
                    double top = (double)(bounds.Height - insets.Bottom) - overflowSizes.Height;
                    m_overflowButton.Frame = new CGRect((double)insets.Left, top, barWidth, overflowSizes.Height);
                }
            }
        }

        // Matches the attached items to Items: new toolbar items join (as subviews, so the next layout places them),
        //  removed ones leave, and anything that is not a toolbar item is logged and skipped
        private void SyncAttachedItems ()
        {
            foreach (UIView item in m_attachedItems.Where(attached => !this.Items.Contains(attached)).ToList())
            {
                ((IAJutToolbarItem)item).Toolbar = null;
                ((IAJutToolbarItem)item).ReservesIconSlot = false;
                if (item.Superview == this)
                {
                    item.RemoveFromSuperview();
                }
            }

            m_attachedItems.Clear();
            foreach (UIView item in this.Items)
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

                // The bar places its items by frame
                item.TranslatesAutoresizingMaskIntoConstraints = true;
                if (item.Superview != this)
                {
                    this.InsertSubviewBelow(item, m_overflowButton);
                }
            }

            this.OnLayoutInputChanged();
        }

        // Takes what left the bar off it and puts what returns back, touching only the items whose place changed. The bar
        //  places its subviews by frame, so their order among the subviews does not matter.
        private void SyncSubviews (HashSet<UIView> offBar)
        {
            foreach (UIView subview in this.Subviews)
            {
                if ((subview != m_overflowButton) && (offBar.Contains(subview) || !m_attachedItems.Contains(subview)))
                {
                    subview.RemoveFromSuperview();
                }
            }

            foreach (UIView item in m_attachedItems)
            {
                if (!offBar.Contains(item) && (item.Superview != this))
                {
                    this.InsertSubviewBelow(item, m_overflowButton);
                }
            }
        }

        // Built fresh each time it opens, so every entry's label, check and enabled state is current
        private void FillOverflowMenu ()
        {
            m_overflowButton.MenuItems.Clear();
            foreach (PopupMenuItem entry in this.BuildOverflowMenu())
            {
                m_overflowButton.MenuItems.Add(entry);
            }
        }

        private PopupMenuItem TrackOverflowEntry (PopupMenuItem entry, UIView item)
        {
            m_overflowPicks.Add(new OverflowEntryPick(entry, item));
            return entry;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// The bar's overflow button: a PopupMenuButton showing the system's "..." symbol, sized like a small item and drawn
        /// like the items (ghosted, symbol colored), that lists whatever is hidden at the moment its menu opens
        /// </summary>
        /// <remarks>
        /// It holds its bar weakly. It is the bar's subview, so UIKit holds it natively, which keeps its managed peer alive
        /// too; a strong reference back would tie the bar and the button into a cycle the GC never breaks.
        /// </remarks>
        private sealed class OverflowMenuButton : PopupMenuButton
        {
            private readonly WeakReference<AJutToolbar> m_owner;
            private readonly AJutToolbarItemCore m_toolbarCore;

            public OverflowMenuButton (AJutToolbar owner)
            {
                m_owner = new WeakReference<AJutToolbar>(owner);
                this.CornerRadius = MobileLook.PopupMenuButton.CornerRadius;
                m_toolbarCore = new AJutToolbarItemCore(this, hasChevron: false)
                {
                    Icon = UIImage.GetSystemImage("ellipsis"),
                    Label = kOverflowButtonName,
                    IsSmall = true,
                };
            }

            public override CGSize IntrinsicContentSize => m_toolbarCore.IntrinsicSize;

            public AJutToolbarItemSizes MeasureSizes () => m_toolbarCore.MeasureSizes();

            public void SetMinItemSize (double minItemSize) => m_toolbarCore.MinItemSize = minItemSize;

            public override void UpdateConfiguration ()
            {
                base.UpdateConfiguration();
                m_toolbarCore?.ApplyForeground(this.Configuration?.BaseForegroundColor);
            }

            public override void LayoutSubviews ()
            {
                base.LayoutSubviews();
                m_toolbarCore?.LayOutContent(this.Bounds);
            }

            private protected override void OnMenuOpening ()
            {
                if (m_owner.TryGetTarget(out AJutToolbar owner))
                {
                    owner.FillOverflowMenu();
                }
            }
        }

        /// <summary>
        /// One overflow menu entry's pick: the entry's click, which a checkable entry raises after flipping itself, picks
        /// the hidden item it stands for. It holds the item, not the bar, so the overflow button, which keeps the entries,
        /// leads nothing back to the bar.
        /// </summary>
        private sealed class OverflowEntryPick
        {
            private readonly PopupMenuItem m_entry;
            private readonly UIView m_item;

            public OverflowEntryPick (PopupMenuItem entry, UIView item)
            {
                m_entry = entry;
                m_item = item;
                m_entry.Click += this.Entry_OnClick;
            }

            public void Detach () => m_entry.Click -= this.Entry_OnClick;

            private void Entry_OnClick (object sender, EventArgs e) => PickOverflowItem(m_item);
        }
    }
}
