namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using AJut.UX.Theming;

    // ===========[ ToggleStrip ]================================================
    // A row (or, with Orientation vertical, a column) of toggle buttons for picking one (or, with
    // AllowMultiSelect, several) of a few options: the GTK view over AJut.UX's
    // ToggleStripItemCollection, which owns every selection rule (single-select swapping, the
    // deselect veto, restoring a selection across an ItemsSource change, naming items). This class
    // only shows the items and lays them out. Which edges draw separators is AJut.UX's
    // ToggleStripItemEdges, the same on every stack.
    //
    // It is a strip of AJut-drawn buttons rather than GTK's own toggle buttons with the "linked"
    // class. Those can't take per-item padding, separators of a set thickness, an overflow menu,
    // scrolling or wrapping.
    //
    // None and All: AddNone and AddAll add choices that stand for an empty and a full selection.
    // None lights alone when nothing is selected, and All lights beside every item when every item
    // is. Neither is ever in the selection the strip hands out.
    //
    // OverflowBehavior, when the items do not fit along the strip:
    //  - Clip: the strip is cut off at its end.
    //  - Scroll: the strip scrolls along its length, and a newly selected item, or one the keyboard
    //    moves to, is scrolled into view. The mouse wheel scrolls it, sideways on a horizontal
    //    strip, and so does dragging the items. An arrow sits at each end while the items don't fit.
    //  - OverflowPopup: AJut.UX's ToggleStripOverflowCalculator decides which items stay in the
    //    strip, and the rest go in a menu behind a chevron at the end.
    //  - Wrap: the items that do not fit flow onto the next row (the next column, on a vertical
    //    strip), by AJut.UX's ToggleStripWrapLayout. Every row is filled to the strip's length.
    //
    // Size: along its length the strip asks for room for every item on one row, and can be given
    // less, down to its longest item and whatever its mode puts at the ends. A window can't be made
    // smaller than what is in it asks for at least, so without that the items would never overflow.
    //
    // The items source is only listened to while the strip is showing, so a long-lived source never
    // keeps a strip that was dropped. Showing again rebuilds from the source, which catches anything
    // that changed in between.
    //
    // Enabled is GTK's own Sensitive. Disabled, the strip looks like a disabled drop-down, and a
    // selected item keeps a muted fill, so the selection still shows.
    [GObject.Subclass<CustomWidget>]
    public partial class ToggleStrip : CustomWidget, IToggleStripHost
    {
        private const double kDefaultSeparatorThickness = 1.0;
        private const double kDefaultCornerRadius = 4.0;
        private const double kOverflowButtonLength = 22.0;

        // Each Scroll mode arrow's length along the strip: its 12 pixel chevron with 4 either side
        private const double kScrollArrowLength = 20.0;

        // How far one step of an arrow or one notch of the mouse wheel scrolls: a BumpStack's default bump
        private const double kScrollStepLength = 60.0;

        private readonly List<ToggleStripItem> m_shownItems = new List<ToggleStripItem>();
        private readonly List<ToggleStripItemButton> m_buttons = new List<ToggleStripItemButton>();
        private readonly List<int> m_overflowIndices = new List<int>();
        private readonly List<ToggleStripItem> m_menuItems = new List<ToggleStripItem>();
        private readonly ToggleStripDragScroll m_dragScroll = new ToggleStripDragScroll();
        private readonly ClippingViewport m_viewport = ClippingViewport.New();
        private ToggleStripItemCollection m_items;
        private ToggleStripOverflowButton m_overflowButton;
        private ToggleStripScrollArrow m_scrollBackArrow;
        private ToggleStripScrollArrow m_scrollForwardArrow;
        private IEnumerable m_itemsSource;
        private INotifyCollectionChanged m_listenedSource;
        private object m_selectedItem;
        private IList m_selectedItems;
        private bool m_isStoringSelection;
        private bool m_allowMultiSelect;
        private bool m_allowNoSelection;
        private bool m_addNone;
        private bool m_addAll;
        private string m_noneLabel = IToggleStripHost.kDefaultNoneLabel;
        private string m_allLabel = IToggleStripHost.kDefaultAllLabel;
        private eToggleStripChoicePlacement m_nonePlacement = eToggleStripChoicePlacement.First;
        private eToggleStripChoicePlacement m_allPlacement = eToggleStripChoicePlacement.First;
        private string m_displayPropertyPath = String.Empty;
        private Func<object, string> m_itemNameSelector;
        private eToggleStripOverflow m_overflowBehavior = eToggleStripOverflow.Clip;
        private Gtk.Orientation m_orientation = Gtk.Orientation.Horizontal;
        private double m_separatorThickness = kDefaultSeparatorThickness;
        private AJutButton.ButtonPadding m_itemPadding = new AJutButton.ButtonPadding(8, 4, 8, 4);
        private bool m_ensureUniformSize;
        private double m_cornerRadius = kDefaultCornerRadius;
        private Pango.FontDescription m_font;

        // Scroll mode: how far along the items the strip is scrolled, how long they are together, and how much of that shows
        private double m_scrollOffset;
        private double m_contentLength;
        private double m_viewportLength;

        // Scrolled into view by the next layout, which is the first to know where it is
        private ToggleStripItemButton m_buttonToReveal;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a strip with no items</summary>
        public static ToggleStrip New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Group;
            this.SetOverflow(Gtk.Overflow.Hidden);

            m_items = new ToggleStripItemCollection(this);
            m_items.CollectionChanged += this.OnItemsChanged;

            // In the order Tab visits them
            m_scrollBackArrow = ToggleStripScrollArrow.New(this, isForward: false);
            m_scrollForwardArrow = ToggleStripScrollArrow.New(this, isForward: true);
            m_overflowButton = ToggleStripOverflowButton.New(this);
            foreach (Gtk.Widget child in new Gtk.Widget[] { m_scrollBackArrow, m_viewport, m_scrollForwardArrow, m_overflowButton })
            {
                child.SetParent(this);
            }

            // A press belongs to the item under it, which claims it, so a drag is watched for on the events' way down to the item. This
            //  hears every event there is, a drag and drop passing over the strip too, and those hold that drag. Each is let go at once,
            //  or the picture that follows the pointer would stay on screen after the drop.
            Gtk.EventControllerLegacy drag = Gtk.EventControllerLegacy.New();
            drag.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            PromptSignalArgs.Connect(drag, "event", WeakRelay.For<ToggleStrip, Gtk.EventControllerLegacy, PromptSignalArgs, bool>(this, OnViewportEvent));
            m_viewport.AddController(drag);

            Gtk.EventControllerScroll wheel = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.BothAxes);
            wheel.OnScroll += WeakRelay.For<ToggleStrip, Gtk.EventControllerScroll, Gtk.EventControllerScroll.ScrollSignalArgs, bool>(this, OnWheelScrolled);
            this.AddController(wheel);

            // The strip's own signals, which live exactly as long as it does
            this.OnMap += this.OnOwnMap;
            this.OnUnmap += this.OnOwnUnmap;
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised after the selection changes, whether the user changed it or code did</summary>
        public event EventHandler<ToggleStripSelectionChangedEventArgs> SelectionChanged;

        private void OnOwnMap (Gtk.Widget sender, EventArgs e)
        {
            // Showing again is as common as a change of tab, and a rebuild loses the keyboard focus, so only for a source that changed
            this.ListenToSource(m_itemsSource as INotifyCollectionChanged);
            if (!this.IsInStepWithSource())
            {
                m_items.ResetFromSource(m_itemsSource, m_selectedItem);
            }
        }

        private void OnOwnUnmap (Gtk.Widget sender, EventArgs e)
        {
            this.ListenToSource(null);
            m_dragScroll.End();
        }

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e) => this.QueueDraw();
        private void OnSourceCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => m_items.ApplySourceChange(e);
        private void OnItemsChanged (object sender, NotifyCollectionChangedEventArgs e) => this.RebuildButtons();

        private void OnItemPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            int index = m_shownItems.IndexOf((ToggleStripItem)sender);
            if (index != -1)
            {
                m_buttons[index].Text = m_shownItems[index].Name;
                m_buttons[index].IsSelected = m_shownItems[index].IsSelected;
            }
        }

        // Click-and-drag scrolling. Once a press is a drag the item under it stops hearing about it, so the release clicks nothing
        //  and the drag doesn't press it again. The release itself goes through, since the item has its own press to finish.
        //
        // The event comes from the controller, never from what the signal carries: GirCore 0.8.1 ends the process handing over that one.
        private static bool OnViewportEvent (ToggleStrip self, Gtk.EventControllerLegacy controller, PromptSignalArgs e)
        {
            Gdk.Event pointerEvent = controller.GetCurrentEvent();
            switch (pointerEvent.GetEventType())
            {
                case Gdk.EventType.ButtonPress:
                case Gdk.EventType.TouchBegin:
                    // A touch has no button. A press does, but GirCore 0.8.1 makes a plain Gdk.Event of every event and never a
                    //  Gdk.ButtonEvent, so its button can only be asked for by handle.
                    bool canDrag = (pointerEvent.GetEventType() == Gdk.EventType.TouchBegin)
                        || (Gdk.Internal.ButtonEvent.GetButton(pointerEvent.Handle) == Gdk.Constants.BUTTON_PRIMARY);
                    if (canDrag && self.CanScroll && self.IsSensitive())
                    {
                        self.m_dragScroll.Begin(self.PositionAlongStrip(pointerEvent));
                    }

                    return false;

                case Gdk.EventType.MotionNotify:
                case Gdk.EventType.TouchUpdate:
                    return self.MoveDragScroll(self.PositionAlongStrip(pointerEvent));

                case Gdk.EventType.ButtonRelease:
                case Gdk.EventType.TouchEnd:
                case Gdk.EventType.TouchCancel:
                    self.m_dragScroll.End();
                    return false;

                default:
                    return false;
            }
        }

        // A plain mouse wheel only turns one way, so on a horizontal strip a mostly vertical turn scrolls it sideways. At an end,
        //  the turn is left for whatever the strip is in.
        private static bool OnWheelScrolled (ToggleStrip self, Gtk.EventControllerScroll wheel, Gtk.EventControllerScroll.ScrollSignalArgs e)
        {
            if (!self.CanScroll || !self.IsSensitive())
            {
                return false;
            }

            double turn = (self.IsVertical || (Math.Abs(e.Dy) > Math.Abs(e.Dx))) ? e.Dy : e.Dx;
            return self.ScrollBy(wheel.GetUnit() == Gdk.ScrollUnit.Wheel ? turn * kScrollStepLength : turn);
        }

        // ===========[ Properties ]============================================
        /// <summary>The items to show. An INotifyCollectionChanged source is followed as it changes.</summary>
        public IEnumerable ItemsSource
        {
            get => m_itemsSource;
            set
            {
                if (m_itemsSource == value)
                {
                    return;
                }

                m_itemsSource = value;
                if (this.GetMapped())
                {
                    this.ListenToSource(value as INotifyCollectionChanged);
                }

                m_items.ResetFromSource(value, m_selectedItem);
            }
        }

        /// <summary>
        /// The selected item's data (the last one selected, with AllowMultiSelect). Setting it selects the
        /// matching item by Equals, under the strip's usual rules, or once that item arrives when there is none
        /// yet; null clears the selection where the strip allows none.
        /// </summary>
        public object SelectedItem
        {
            get => m_selectedItem;
            set
            {
                if (m_isStoringSelection)
                {
                    return;
                }

                if (value == null)
                {
                    m_items.SelectOnly(null);
                    m_selectedItem = m_items.SelectedItem;
                    return;
                }

                // Kept for the items to select once they arrive, when none of them has it yet
                if (!m_items.SelectData(value))
                {
                    m_selectedItem = value;
                }
            }
        }

        /// <summary>
        /// Every selected item's data, in strip order. Setting it selects exactly the items it names, and an
        /// observable list changed in place selects what it then names, so a view that rebuilds the strip can
        /// hand it back what was selected. A list set before the items arrive is selected once they do. The
        /// list is kept filled in place with each change (an observable list then notifies as it changes)
        /// when it can be changed; otherwise a new list is set on each change.
        /// </summary>
        public IList SelectedItems
        {
            get => m_selectedItems;
            set
            {
                m_selectedItems = value;
                if (!m_items.FollowSelectionList(value))
                {
                    m_selectedItems = m_items.CaptureSelection();
                    m_items.FollowSelectionList(m_selectedItems);
                }
            }
        }

        /// <summary>The items as the strip holds them, with their names and selection</summary>
        public IReadOnlyList<ToggleStripItem> Items => m_items;

        /// <summary>Whether more than one item can be selected at once</summary>
        public bool AllowMultiSelect
        {
            get => m_allowMultiSelect;
            set
            {
                if (m_allowMultiSelect != value)
                {
                    m_allowMultiSelect = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>Whether the last selected item can be deselected, leaving nothing selected</summary>
        public bool AllowNoSelection
        {
            get => m_allowNoSelection;
            set
            {
                if (m_allowNoSelection != value)
                {
                    m_allowNoSelection = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>
        /// Adds a None choice, lit while nothing is selected, that deselects everything when picked. Ignored unless
        /// <see cref="AllowNoSelection"/> is true, and beside a [Flags] enum's own zero member, which is the None choice
        /// already. Neither choice is ever in <see cref="SelectedItems"/>.
        /// </summary>
        public bool AddNone
        {
            get => m_addNone;
            set
            {
                if (m_addNone != value)
                {
                    m_addNone = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>
        /// Adds an All choice, lit while every item is selected, that selects every item when picked. Ignored unless
        /// <see cref="AllowMultiSelect"/> is true, and beside a [Flags] enum's own member for every shown flag, which is the
        /// All choice already.
        /// </summary>
        public bool AddAll
        {
            get => m_addAll;
            set
            {
                if (m_addAll != value)
                {
                    m_addAll = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>The added None choice's text</summary>
        public string NoneLabel
        {
            get => m_noneLabel;
            set
            {
                if (m_noneLabel != value)
                {
                    m_noneLabel = value;
                    m_items.ResetNames();
                }
            }
        }

        /// <summary>The added All choice's text</summary>
        public string AllLabel
        {
            get => m_allLabel;
            set
            {
                if (m_allLabel != value)
                {
                    m_allLabel = value;
                    m_items.ResetNames();
                }
            }
        }

        /// <summary>Whether the added None choice goes before the items (First, the default) or after them. None always comes before All.</summary>
        public eToggleStripChoicePlacement NonePlacement
        {
            get => m_nonePlacement;
            set
            {
                if (m_nonePlacement != value)
                {
                    m_nonePlacement = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>Whether the added All choice goes before the items (First, the default) or after them. None always comes before All.</summary>
        public eToggleStripChoicePlacement AllPlacement
        {
            get => m_allPlacement;
            set
            {
                if (m_allPlacement != value)
                {
                    m_allPlacement = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>The property of each item's data shown as its name; the data's ToString when empty</summary>
        public string DisplayPropertyPath
        {
            get => m_displayPropertyPath;
            set
            {
                m_displayPropertyPath = value ?? String.Empty;
                m_items.ResetNames();
            }
        }

        /// <summary>
        /// Names each item from its data, and wins over <see cref="DisplayPropertyPath"/> when set. Prefer this
        /// in a trimmed or AOT build, where the reflection DisplayPropertyPath needs can be stripped.
        /// </summary>
        public Func<object, string> ItemNameSelector
        {
            get => m_itemNameSelector;
            set
            {
                m_itemNameSelector = value;
                m_items.ResetNames();
            }
        }

        /// <summary>What happens when the items do not fit; Clip by default</summary>
        public eToggleStripOverflow OverflowBehavior
        {
            get => m_overflowBehavior;
            set
            {
                m_overflowBehavior = value;
                this.QueueResize();
            }
        }

        /// <summary>Lays the items out left to right (the default) or top to bottom</summary>
        public Gtk.Orientation Orientation
        {
            get => m_orientation;
            set
            {
                m_orientation = value;
                m_overflowButton.IsVertical = this.IsVertical;
                m_scrollBackArrow.IsVertical = this.IsVertical;
                m_scrollForwardArrow.IsVertical = this.IsVertical;
                this.QueueResize();
            }
        }

        /// <summary>Width of the strip's outline and of the line between neighboring items, in pixels, 1 by default</summary>
        public double SeparatorThickness
        {
            get => m_separatorThickness;
            set
            {
                m_separatorThickness = Math.Max(0.0, value);
                this.ResizeItems();
            }
        }

        /// <summary>Space around each item's name</summary>
        public AJutButton.ButtonPadding ItemPadding
        {
            get => m_itemPadding;
            set
            {
                m_itemPadding = value;
                this.ResizeItems();
            }
        }

        /// <summary>Makes every item as wide as the widest one; a vertical strip's items always are, unless they wrap</summary>
        public bool EnsureUniformSize
        {
            get => m_ensureUniformSize;
            set
            {
                m_ensureUniformSize = value;
                this.QueueResize();
            }
        }

        /// <summary>Corner radius of the strip in pixels, 4 by default</summary>
        public double CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.QueueDraw();
            }
        }

        /// <summary>The font of the items' names, or null, the default, for the font of the UI around the strip. Anything a description leaves out comes from there too.</summary>
        public Pango.FontDescription Font
        {
            get => m_font;
            set
            {
                m_font = value;
                this.ResizeItems();
            }
        }

        /// <summary>The buttons that show the items, in strip order, for tests to work</summary>
        internal IReadOnlyList<ToggleStripItemButton> Buttons => m_buttons;

        internal ToggleStripOverflowButton OverflowButton => m_overflowButton;
        internal ToggleStripScrollArrow ScrollBackArrow => m_scrollBackArrow;
        internal ToggleStripScrollArrow ScrollForwardArrow => m_scrollForwardArrow;
        internal double ScrollOffset => m_scrollOffset;

        private bool IsVertical => m_orientation == Gtk.Orientation.Vertical;

        /// <summary>Whether this is a Scroll strip with more items than it has room to show</summary>
        private bool CanScroll => (m_overflowBehavior == eToggleStripOverflow.Scroll) && (m_contentLength > m_viewportLength + ToggleStripScrollIndicators.kEndTolerance);

        // ===========[ IToggleStripHost Implementations ]======================
        void IToggleStripHost.OnSelectionChanged (ToggleStripSelectionChange change)
        {
            m_isStoringSelection = true;
            try
            {
                m_selectedItem = change.SelectedItem;
                this.StoreSelectedItems(change.CurrentSelection);
            }
            finally
            {
                m_isStoringSelection = false;
            }

            // Selection changes which items claim the row first, so the split is redone
            if (m_overflowBehavior == eToggleStripOverflow.OverflowPopup)
            {
                this.QueueAllocate();
            }
            else if ((m_overflowBehavior == eToggleStripOverflow.Scroll) && (change.Selected != null))
            {
                int index = m_shownItems.IndexOf(change.Selected);
                if (index != -1)
                {
                    this.ScrollIntoView(m_buttons[index]);
                }
            }

            this.SelectionChanged?.Invoke(this, new ToggleStripSelectionChangedEventArgs(change.PreviousSelection, change.CurrentSelection, change.IsUserChange));
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Shows <paramref name="items"/>, the same as setting <see cref="ItemsSource"/>, and keeps the public properties of
        /// <typeparamref name="T"/> in an app that trims, so <see cref="DisplayPropertyPath"/> still finds the property it
        /// names. ItemsSource takes an IEnumerable, so the trimmer can't tell which type the path is read from, and under full
        /// trimming it removes a property nothing else reads: the items are then named from their data, even with
        /// [DynamicallyAccessedMembers] on the type. An item of a type derived from T isn't covered by T; name those with
        /// <see cref="ItemNameSelector"/>, or keep the property with
        /// [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(...))] on the method that calls this.
        /// </summary>
        public void SetItemsSource<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> (IEnumerable<T> items)
        {
            this.ItemsSource = items;
        }

        // A wrapping strip gets deeper as it gets shorter
        protected override Gtk.SizeRequestMode OnGetRequestMode ()
        {
            if (m_overflowBehavior != eToggleStripOverflow.Wrap)
            {
                return Gtk.SizeRequestMode.ConstantSize;
            }

            return this.IsVertical ? Gtk.SizeRequestMode.WidthForHeight : Gtk.SizeRequestMode.HeightForWidth;
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            if (m_buttons.Count == 0)
            {
                return;
            }

            double[] lengths = this.MeasureItemLengths();
            if (orientation == m_orientation)
            {
                // Every item measures with a separator's room, and the first one drops it
                double total = lengths.Sum() - m_separatorThickness;
                double longest = lengths.Max() - m_separatorThickness;
                natural = (int)Math.Ceiling(total);
                minimum = Math.Min(natural, (int)Math.Ceiling(longest + this.LengthTakenAtTheEnds()));
                return;
            }

            double[] crossLengths = this.MeasureItemCrossLengths();
            double depth = crossLengths.Max();
            if (m_overflowBehavior == eToggleStripOverflow.Wrap)
            {
                // With no length to go by yet, it is one row
                depth = this.ComputeWrapLayout(lengths, crossLengths, forSize > 0 ? forSize : Double.PositiveInfinity, Double.NaN).CrossLength;
            }

            natural = (int)Math.Ceiling(depth);
            minimum = natural;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            double available = this.IsVertical ? height : width;
            double depth = this.IsVertical ? width : height;
            double[] lengths = this.MeasureItemLengths();

            m_overflowIndices.Clear();
            if (m_overflowBehavior == eToggleStripOverflow.Wrap)
            {
                this.PlaceEnds(available, depth, available, showsArrows: false);
                this.PlaceWrappedItems(lengths, available);
            }
            else
            {
                this.PlaceItemsInOneRow(lengths, available, depth);
            }

            m_buttonToReveal = null;
            this.UpdateScrollArrows();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            int height = this.GetHeight();
            bool isEnabled = this.IsSensitive();

            // 1. The surface and everything on it, cut to the strip's rounded corners, so no item has corners to round
            using (Graphene.Rect bounds = SnapshotXT.MakeRect(0.0, 0.0, width, height))
            {
                var rounded = new Gsk.RoundedRect();
                rounded.InitFromRect(bounds, (float)Math.Max(0.0, m_cornerRadius));
                snapshot.PushRoundedClip(rounded);
            }

            snapshot.AppendThemedBox(MobileLook.ToggleStrip.StripSurfaceFor(isEnabled), 0.0, 0.0, width, height);
            foreach (Gtk.Widget child in new Gtk.Widget[] { m_viewport, m_scrollBackArrow, m_scrollForwardArrow, m_overflowButton })
            {
                this.SnapshotChild(child, snapshot);
            }

            snapshot.Pop();

            // 2. The outline, over the fills that reach the edge
            snapshot.AppendRoundedSurface(width, height, m_cornerRadius, default, ThemedColors.Get(MobileLook.ToggleStrip.StripBorderFor(isEnabled)), m_separatorThickness);
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>An item's button was clicked. The item's own rules decide what that does, and a refused deselect changes nothing.</summary>
        internal void OnItemClicked (ToggleStripItemButton button)
        {
            int index = m_buttons.IndexOf(button);
            if (index != -1)
            {
                ToggleItem(m_shownItems[index]);
            }
        }

        /// <summary>Opens the menu of the items there was no room for</summary>
        internal void ShowOverflowMenu ()
        {
            m_menuItems.Clear();
            foreach (int index in m_overflowIndices)
            {
                m_menuItems.Add(m_shownItems[index]);
            }

            m_overflowButton.ShowMenu(m_menuItems);
        }

        /// <summary>An item was picked from the menu, by its place there. The source can have dropped it while the menu was open.</summary>
        internal void OnOverflowChoicePicked (int menuIndex)
        {
            if ((menuIndex >= 0) && (menuIndex < m_menuItems.Count) && m_shownItems.Contains(m_menuItems[menuIndex]))
            {
                ToggleItem(m_menuItems[menuIndex]);
            }
        }

        /// <summary>One step of an arrow</summary>
        internal void StepScroll (bool isForward) => this.ScrollBy(isForward ? kScrollStepLength : -kScrollStepLength);

        /// <summary>Scrolls a Scroll strip as little as shows all of an item, once it is next laid out</summary>
        internal void ScrollIntoView (ToggleStripItemButton button)
        {
            m_buttonToReveal = button;
            this.QueueAllocate();
        }

        private static void ToggleItem (ToggleStripItem item) => item.IsSelected = !item.IsSelected;

        private void ListenToSource (INotifyCollectionChanged source)
        {
            if (m_listenedSource != null)
            {
                m_listenedSource.CollectionChanged -= this.OnSourceCollectionChanged;
            }

            m_listenedSource = source;
            if (m_listenedSource != null)
            {
                m_listenedSource.CollectionChanged -= this.OnSourceCollectionChanged;
                m_listenedSource.CollectionChanged += this.OnSourceCollectionChanged;
            }
        }

        private bool IsInStepWithSource ()
        {
            IEnumerable<object> source = m_itemsSource?.Cast<object>() ?? Enumerable.Empty<object>();
            return source.SequenceEqual(m_items.ValueItems.Select(item => item.Data));
        }

        private void StoreSelectedItems (IList current)
        {
            // A list handed in is filled in place, so a binding to it sees the changes. Otherwise a new list is handed out. The
            //  items collection fills it, so the list's own change notices are not taken as a selection set from outside.
            if ((m_selectedItems == null) || !m_items.FillSelectionList(m_selectedItems, current))
            {
                m_selectedItems = current.Cast<object>().ToList();
                m_items.FollowSelectionList(m_selectedItems);
            }
        }

        private void RebuildButtons ()
        {
            foreach (ToggleStripItem item in m_shownItems)
            {
                item.PropertyChanged -= this.OnItemPropertyChanged;
            }

            foreach (ToggleStripItemButton button in m_buttons)
            {
                button.Unparent();
            }

            m_shownItems.Clear();
            m_buttons.Clear();
            m_buttonToReveal = null;
            foreach (ToggleStripItem item in m_items)
            {
                item.PropertyChanged += this.OnItemPropertyChanged;
                m_shownItems.Add(item);

                ToggleStripItemButton button = ToggleStripItemButton.New(this);
                button.Text = item.Name;
                button.IsSelected = item.IsSelected;
                button.SetParent(m_viewport);
                m_buttons.Add(button);
            }

            this.QueueResize();
        }

        // Each item asks for its size again, with what the strip now gives it
        private void ResizeItems ()
        {
            foreach (ToggleStripItemButton button in m_buttons)
            {
                button.QueueResize();
            }

            this.QueueResize();
        }

        // ----- Measuring
        private static int MeasureNatural (Gtk.Widget widget, Gtk.Orientation orientation)
        {
            widget.Measure(orientation, -1, out _, out int natural, out _, out _);
            return natural;
        }

        // Each item's length along the strip, with room for a separator leading it. The first item placed has none, and the
        //  layout takes that room back off it. Items are one length on a vertical strip, and with EnsureUniformSize.
        private double[] MeasureItemLengths ()
        {
            double[] lengths = m_buttons.Select(_MeasureLength).ToArray();
            if ((this.IsVertical || m_ensureUniformSize) && (lengths.Length > 0))
            {
                Array.Fill(lengths, lengths.Max());
            }

            return lengths;

            double _MeasureLength (ToggleStripItemButton button) => MeasureNatural(button, m_orientation) + m_separatorThickness;
        }

        // Each item's depth across the strip, with no separator. A vertical strip's items keep their own widths here, so that in
        //  Wrap mode each column is as wide as its widest item.
        private double[] MeasureItemCrossLengths ()
        {
            Gtk.Orientation across = this.IsVertical ? Gtk.Orientation.Horizontal : Gtk.Orientation.Vertical;
            double[] crossLengths = m_buttons.Select(_MeasureCrossLength).ToArray();
            if ((!this.IsVertical || m_ensureUniformSize) && (crossLengths.Length > 0))
            {
                Array.Fill(crossLengths, crossLengths.Max());
            }

            return crossLengths;

            double _MeasureCrossLength (ToggleStripItemButton button) => MeasureNatural(button, across);
        }

        private double LengthTakenAtTheEnds ()
        {
            switch (m_overflowBehavior)
            {
                case eToggleStripOverflow.Scroll: return 2.0 * kScrollArrowLength;
                case eToggleStripOverflow.OverflowPopup: return kOverflowButtonLength + m_separatorThickness;
                default: return 0.0;
            }
        }

        private ToggleStripWrapLayout ComputeWrapLayout (double[] lengths, double[] crossLengths, double availableLength, double fillLength)
        {
            return ToggleStripWrapLayout.Compute(lengths, crossLengths, m_separatorThickness, availableLength, fillLength, this.IsVertical);
        }

        // ----- Placing
        private void PlaceWrappedItems (double[] lengths, double available)
        {
            ToggleStripWrapLayout layout = this.ComputeWrapLayout(lengths, this.MeasureItemCrossLengths(), available, available);
            for (int index = 0; index < m_buttons.Count; ++index)
            {
                ToggleStripWrapLayout.Slot slot = layout.Slots[index];
                m_buttons[index].Edges = slot.Edges;
                this.Place(m_buttons[index], slot.Along, slot.Length, slot.Across, slot.CrossLength);
            }
        }

        private void PlaceItemsInOneRow (double[] lengths, double available, double depth)
        {
            // 1. Which items show
            var isShown = new bool[lengths.Length];
            Array.Fill(isShown, true);
            if (m_overflowBehavior == eToggleStripOverflow.OverflowPopup)
            {
                // The item just picked (SelectedItem) claims the strip ahead of the other selected ones. The chevron's room
                //  includes the separator the last item then draws before it. The first item's length has a separator's
                //  room in it that it won't use, so there is that much more to go around.
                bool[] isSelected = m_shownItems.Select(item => item.IsSelected).ToArray();
                int pickedIndex = m_shownItems.FindLastIndex(item => item.IsSelected && Equals(item.Data, m_selectedItem));
                ToggleStripOverflowResult result = ToggleStripOverflowCalculator.Compute(lengths, isSelected, available + m_separatorThickness, kOverflowButtonLength + m_separatorThickness, pickedIndex);
                m_overflowIndices.AddRange(result.OverflowIndices);
                foreach (int index in m_overflowIndices)
                {
                    isShown[index] = false;
                }
            }

            // 2. Where each one starts and how long it is. A length carries room for a leading separator: the first item has
            //    none, and the last one takes a trailing one when the chevron follows it.
            bool hasOverflow = m_overflowIndices.Count > 0;
            int shownCount = lengths.Length - m_overflowIndices.Count;
            int placedCount = 0;
            double position = 0.0;
            var starts = new double[lengths.Length];
            for (int index = 0; index < lengths.Length; ++index)
            {
                starts[index] = position;
                if (!isShown[index])
                {
                    continue;
                }

                ToggleStripItemEdges edges = ToggleStripItemEdges.For(placedCount, shownCount, this.IsVertical, hasOverflow);
                bool hasLeadingSeparator = this.IsVertical ? edges.SeparatorTop : edges.SeparatorLeft;
                bool hasTrailingSeparator = this.IsVertical ? edges.SeparatorBottom : edges.SeparatorRight;
                lengths[index] += (hasTrailingSeparator ? m_separatorThickness : 0.0) - (hasLeadingSeparator ? 0.0 : m_separatorThickness);
                m_buttons[index].Edges = edges;
                position += lengths[index];
                ++placedCount;
            }

            // 3. What sits at the ends, and how much is left between them to scroll in
            bool isScrolling = m_overflowBehavior == eToggleStripOverflow.Scroll;
            bool showsArrows = isScrolling && (position > available + ToggleStripScrollIndicators.kEndTolerance);
            m_contentLength = position;
            m_viewportLength = showsArrows ? Math.Max(0.0, available - this.LengthTakenAtTheEnds()) : available;
            m_scrollOffset = isScrolling ? this.FindScrollOffset(starts, lengths) : 0.0;
            this.PlaceEnds(available, depth, position, showsArrows);

            // 4. The items
            for (int index = 0; index < m_buttons.Count; ++index)
            {
                m_buttons[index].SetChildVisible(isShown[index]);
                if (isShown[index])
                {
                    this.Place(m_buttons[index], starts[index] - m_scrollOffset, lengths[index], 0.0, depth);
                }
            }
        }

        // The viewport, and either the arrows or the overflow chevron. The chevron follows the last item.
        private void PlaceEnds (double available, double depth, double itemsEnd, bool showsArrows)
        {
            bool hasOverflow = m_overflowIndices.Count > 0;
            m_scrollBackArrow.SetChildVisible(showsArrows);
            m_scrollForwardArrow.SetChildVisible(showsArrows);
            m_overflowButton.SetChildVisible(hasOverflow);
            if (showsArrows)
            {
                this.Place(m_scrollBackArrow, 0.0, kScrollArrowLength, 0.0, depth);
                this.Place(m_scrollForwardArrow, available - kScrollArrowLength, kScrollArrowLength, 0.0, depth);
                this.Place(m_viewport, kScrollArrowLength, Math.Max(0.0, available - (2.0 * kScrollArrowLength)), 0.0, depth);
                return;
            }

            this.Place(m_viewport, 0.0, available, 0.0, depth);
            if (hasOverflow)
            {
                this.Place(m_overflowButton, itemsEnd, kOverflowButtonLength, 0.0, depth);
            }
        }

        // Puts a child at a place along and across the strip. Both of its ends are rounded to whole pixels, rather than its start
        //  and its size, so neighbors meet with no gap.
        private void Place (Gtk.Widget child, double along, double length, double across, double depth)
        {
            int alongStart = (int)Math.Round(along);
            int alongSize = Math.Max(0, (int)Math.Round(along + length) - alongStart);
            int acrossStart = (int)Math.Round(across);
            int acrossSize = Math.Max(0, (int)Math.Round(across + depth) - acrossStart);

            // GTK wants a widget asked for its size before it is given one, whatever the answer
            MeasureNatural(child, m_orientation);
            child.SetChildVisible(true);
            using (Graphene.Point topLeft = this.IsVertical ? SnapshotXT.MakePoint(acrossStart, alongStart) : SnapshotXT.MakePoint(alongStart, acrossStart))
            {
                Gsk.Transform transform = Gsk.Transform.New().Translate(topLeft);
                child.Allocate(this.IsVertical ? acrossSize : alongSize, this.IsVertical ? alongSize : acrossSize, -1, transform);
            }
        }

        // ----- Scrolling
        // Where the strip is scrolled to once it is laid out: where it was, moved to show the item waiting to be shown, and kept
        //  inside the items
        private double FindScrollOffset (double[] starts, double[] lengths)
        {
            double offset = m_scrollOffset;
            int index = (m_buttonToReveal == null) ? -1 : m_buttons.IndexOf(m_buttonToReveal);
            if (index != -1)
            {
                offset = Math.Max(offset, starts[index] + lengths[index] - m_viewportLength);
                offset = Math.Min(offset, starts[index]);
            }

            return this.KeepInside(offset);
        }

        private double KeepInside (double offset) => Math.Clamp(offset, 0.0, Math.Max(0.0, m_contentLength - m_viewportLength));

        /// <summary>Scrolls by this many pixels, as far as the items go. False when it was already as far as it goes that way.</summary>
        private bool ScrollBy (double change)
        {
            double offset = this.KeepInside(m_scrollOffset + change);
            if (!this.CanScroll || (offset == m_scrollOffset))
            {
                return false;
            }

            m_scrollOffset = offset;
            this.QueueAllocate();
            return true;
        }

        // Each arrow can be pressed while the strip can still scroll its way
        private void UpdateScrollArrows ()
        {
            if (this.CanScroll)
            {
                ToggleStripScrollIndicators reach = ToggleStripScrollIndicators.For(m_scrollOffset, m_contentLength, m_viewportLength);
                m_scrollBackArrow.SetSensitive(reach.ShowBack);
                m_scrollForwardArrow.SetSensitive(reach.ShowForward);
            }
        }

        // In the window's coordinates, which stay put while the items move under the pointer
        private double PositionAlongStrip (Gdk.Event pointerEvent)
        {
            pointerEvent.GetPosition(out double x, out double y);
            return this.IsVertical ? y : x;
        }

        /// <summary>The pointer moved with a press going on. True once that press is a drag, and so no longer the item's.</summary>
        private bool MoveDragScroll (double position)
        {
            bool wasDragging = m_dragScroll.IsDragging;
            double moved = m_dragScroll.Move(position);
            if (!wasDragging && m_dragScroll.IsDragging)
            {
                foreach (ToggleStripItemButton button in m_buttons)
                {
                    button.DropPress();
                }
            }

            // The items follow the pointer, so the offset moves against it
            this.ScrollBy(-moved);
            return m_dragScroll.IsDragging;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>What <see cref="SelectionChanged"/> reports: the selected data before and after</summary>
        public sealed class ToggleStripSelectionChangedEventArgs : EventArgs
        {
            public ToggleStripSelectionChangedEventArgs (IList previousSelection, IList currentSelection, bool isUserChange = true)
            {
                this.PreviousSelection = previousSelection;
                this.CurrentSelection = currentSelection;
                this.IsUserChange = isUserChange;
            }

            public IList PreviousSelection { get; }
            public IList CurrentSelection { get; }

            /// <summary>
            /// True when the user made the change, by clicking an item or pressing a key on it; false when code set SelectedItem
            /// or SelectedItems, or a change to the items source took selected items away.
            /// </summary>
            public bool IsUserChange { get; }
        }
    }
}
