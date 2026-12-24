namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using AJut.UX.Theming;

    // ===========[ BumpStack ]==================================================
    // A scroll container with a chevron "bump" button at each end instead of a scroll bar, the GTK twin of WinUI3's
    // BumpStack. The buttons show only while the content runs past the stack, each disables at its end, and holding one
    // keeps bumping. While they show, the content is inset by a button's length (plus EdgeClearanceOffset) at both ends,
    // so scrolling all the way parks a button over empty space rather than over content. When, what is enabled, and how
    // far a bump goes are AJut.UX's BumpStackRules, which every stack's BumpStack follows.
    //
    // A child sits at its own size along the stack and is stretched across it. The stack asks for room for all of it, and
    // can be given as little as its two buttons take. The buttons sit over the content at its two ends.
    //
    // A plain mouse wheel only turns one way, so on a horizontal stack a mostly vertical turn scrolls it sideways. With
    // everything showing, or at an end, the turn is left for whatever the stack is in, so a page goes on scrolling.
    // Tabbing to something in the stack that is out of sight scrolls it into view.
    //
    // It draws and clips its own content rather than using Gtk.ScrolledWindow, since the room kept clear at the ends
    // depends on how long the content is, and GTK takes no change of size while it is placing widgets.
    /// <summary>
    /// A stack that scrolls along one axis with a bump button at each end instead of a scroll bar. The buttons appear
    /// only while the content overflows, disable at each end, and repeat while held.
    /// </summary>
    [GObject.Subclass<ThemedView>]
    public partial class BumpStack : ThemedView
    {
        private const int kDefaultBumpInterval = 50;
        private const int kDefaultBumpDelay = 300;

        private readonly ClippingViewport m_viewport = ClippingViewport.New();
        private readonly BumpStackButton m_backButton = BumpStackButton.New(isForward: false);
        private readonly BumpStackButton m_forwardButton = BumpStackButton.New(isForward: true);
        private readonly List<Gtk.Widget> m_attachedChildren = new List<Gtk.Widget>();
        private Gtk.Orientation m_orientation = Gtk.Orientation.Horizontal;
        private bool m_scrollingEnabled = true;
        private double m_edgeClearanceOffset;
        private double m_buttonFontSize = 12.0;
        private AJutButton.ButtonPadding m_buttonPadding = new AJutButton.ButtonPadding(4, 0, 4, 0);
        private int m_bumpInterval = kDefaultBumpInterval;
        private int m_bumpDelay = kDefaultBumpDelay;
        private string m_buttonBackgroundColorKey = ThemedColorKeys.BumpStack_ButtonBackground;
        private string m_buttonForegroundColorKey = ThemedColorKeys.BumpStack_ButtonForeground;
        private string m_buttonBorderColorKey = ThemedColorKeys.BumpStack_ButtonBorder;

        // As of the last layout: how far the content is scrolled and can be, and the room kept clear at each of its ends
        private double m_offset;
        private double m_scrollableLength;
        private double m_clearance;

        // Scrolled into view by the next layout, which is the first to know where it is
        private Gtk.Widget m_widgetToReveal;

        // The window the stack is in, listened to for where the keyboard goes
        private Gtk.Window m_window;
        private GObject.SignalHandler<GObject.Object, GObject.Object.NotifySignalArgs> m_windowHandler;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes an empty stack that runs from left to right</summary>
        public static new BumpStack New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // The buttons after the content, so they are over it for drawing and for the pointer
            foreach (Gtk.Widget child in new Gtk.Widget[] { m_viewport, m_backButton, m_forwardButton })
            {
                child.SetParent(this);
            }

            // Its own collection, so the handler lives exactly as long as the stack and needs no unsubscribe
            this.Children.CollectionChanged += this.Children_OnCollectionChanged;

            Gtk.EventControllerScroll wheel = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.BothAxes);
            wheel.OnScroll += WeakRelay.For<BumpStack, Gtk.EventControllerScroll, Gtk.EventControllerScroll.ScrollSignalArgs, bool>(this, OnWheelScrolled);
            this.AddController(wheel);

            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
            this.ApplyButtonTiming();
        }

        // ===========[ Events ]================================================
        private void Children_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.SyncChildren();

        private void OnOwnRealize (Gtk.Widget sender, EventArgs e)
        {
            m_window = this.GetRoot() as Gtk.Window;
            if (m_window != null)
            {
                m_windowHandler = WeakRelay.For<BumpStack, GObject.Object, GObject.Object.NotifySignalArgs>(this, OnWindowNotify);
                m_window.OnNotify += m_windowHandler;
            }
        }

        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e)
        {
            if (m_window != null)
            {
                m_window.OnNotify -= m_windowHandler;
                m_windowHandler = null;
                m_window = null;
            }
        }

        // Only for a key. A click puts the keyboard in what it is on, and moving that from under the pointer would lose the click.
        private static void OnWindowNotify (BumpStack self, GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            if ((e.Pspec.GetName() != "focus-widget") || !((Gtk.Window)sender).GetFocusVisible())
            {
                return;
            }

            Gtk.Widget focused = ((Gtk.Window)sender).GetFocus();
            if ((focused != null) && focused.IsAncestor(self.m_viewport))
            {
                self.Reveal(focused);
            }
        }

        private static bool OnWheelScrolled (BumpStack self, Gtk.EventControllerScroll wheel, Gtk.EventControllerScroll.ScrollSignalArgs e)
        {
            // Sideways as the content runs, so a swipe moves it the same way where text runs right to left
            double sideways = self.IsRightToLeft ? -e.Dx : e.Dx;
            double turn = (!self.IsHorizontal || (Math.Abs(e.Dy) > Math.Abs(e.Dx))) ? e.Dy : sideways;
            return self.MoveBy(wheel.GetUnit() == Gdk.ScrollUnit.Wheel ? turn * self.BumpAmount : turn);
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The widgets the stack holds, in order. Each sits at its own size along the stack and is stretched across it. The stack
        /// parents each one, so add it here and nowhere else.
        /// </summary>
        public ObservableCollection<Gtk.Widget> Children { get; } = new ObservableCollection<Gtk.Widget>();

        /// <summary>Which axis the stack runs and scrolls along: Horizontal (the default) or Vertical</summary>
        public Gtk.Orientation Orientation
        {
            get => m_orientation;
            set
            {
                if (m_orientation != value)
                {
                    m_orientation = value;
                    m_offset = 0.0;
                    this.QueueResize();
                }
            }
        }

        /// <summary>
        /// When false the content is only clipped: it doesn't scroll, and no bump buttons appear. For a host that uses the
        /// stack as a clip container in its non-scrolling states.
        /// </summary>
        public bool ScrollingEnabled
        {
            get => m_scrollingEnabled;
            set
            {
                if (m_scrollingEnabled != value)
                {
                    m_scrollingEnabled = value;
                    this.MoveContent();
                }
            }
        }

        /// <summary>How far one bump scrolls, or one notch of the mouse wheel, in pixels</summary>
        public double BumpAmount { get; set; } = 60.0;

        /// <summary>How often a held bump button bumps again once it repeats, in milliseconds</summary>
        public int BumpInterval
        {
            get => m_bumpInterval;
            set
            {
                m_bumpInterval = value;
                this.ApplyButtonTiming();
            }
        }

        /// <summary>How long a held bump button waits after its first bump before it repeats, in milliseconds</summary>
        public int BumpDelay
        {
            get => m_bumpDelay;
            set
            {
                m_bumpDelay = value;
                this.ApplyButtonTiming();
            }
        }

        /// <summary>Extra space, beyond a button's length, kept clear at each end of the content while the buttons show</summary>
        public double EdgeClearanceOffset
        {
            get => m_edgeClearanceOffset;
            set
            {
                m_edgeClearanceOffset = value;
                this.MoveContent();
            }
        }

        /// <summary>The <see cref="ThemedColors"/> key the bump buttons fill with</summary>
        public string ButtonBackgroundColorKey
        {
            get => m_buttonBackgroundColorKey;
            set
            {
                m_buttonBackgroundColorKey = value;
                this.RedrawButtons();
            }
        }

        /// <summary>The <see cref="ThemedColors"/> key the bump buttons' chevrons are drawn in</summary>
        public string ButtonForegroundColorKey
        {
            get => m_buttonForegroundColorKey;
            set
            {
                m_buttonForegroundColorKey = value;
                this.RedrawButtons();
            }
        }

        /// <summary>The <see cref="ThemedColors"/> key the bump buttons are outlined in, so they stand apart from what scrolls under them</summary>
        public string ButtonBorderColorKey
        {
            get => m_buttonBorderColorKey;
            set
            {
                m_buttonBorderColorKey = value;
                this.RedrawButtons();
            }
        }

        /// <summary>The size of the bump buttons' chevrons, in pixels: the glyph's font size on the other stacks</summary>
        public double ButtonFontSize
        {
            get => m_buttonFontSize;
            set
            {
                m_buttonFontSize = value;
                this.RedrawButtons();
                this.QueueResize();
            }
        }

        /// <summary>The space around each bump button's chevron</summary>
        public AJutButton.ButtonPadding ButtonPadding
        {
            get => m_buttonPadding;
            set
            {
                m_buttonPadding = value;
                this.QueueResize();
            }
        }

        internal BumpStackButton BackButton => m_backButton;
        internal BumpStackButton ForwardButton => m_forwardButton;
        internal double Offset => m_offset;

        private bool IsHorizontal => m_orientation == Gtk.Orientation.Horizontal;
        private bool IsRightToLeft => this.GetDirection() == Gtk.TextDirection.Rtl;

        // A button's length along the stack: its chevron, the padding on either side of it along the stack, and its outline
        private int ButtonLength
        {
            get
            {
                double padding = this.IsHorizontal
                    ? m_buttonPadding.Left + m_buttonPadding.Right
                    : m_buttonPadding.Top + m_buttonPadding.Bottom;
                return (int)Math.Ceiling(Math.Max(0.0, padding + m_buttonFontSize + (2.0 * BumpStackButton.kBorderThickness)));
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Scrolls so the first child matching <paramref name="predicate"/> is brought fully into view, kept clear of the
        /// bump buttons. Returns true if a child matched.
        /// </summary>
        public bool ScrollFirstElementIntoView (Func<Gtk.Widget, bool> predicate)
        {
            Gtk.Widget found = this.Children.FirstOrDefault(predicate);
            if (found == null)
            {
                return false;
            }

            this.Reveal(found);
            return true;
        }

        /// <summary>
        /// Scrolls by <paramref name="delta"/> pixels along the stack, kept inside the scrollable range: for a host
        /// following a drag. Does nothing while scrolling is off.
        /// </summary>
        public void ScrollBy (double delta) => this.MoveBy(delta);

        // Text that wraps in a vertical stack is taller the narrower it is
        protected override Gtk.SizeRequestMode OnGetRequestMode () => this.IsHorizontal ? Gtk.SizeRequestMode.ConstantSize : Gtk.SizeRequestMode.HeightForWidth;

        /// <summary>
        /// Along the stack, everything in it, and at least its two buttons. Across it, its thickest child.
        /// </summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // Its answer isn't used, but until it is asked GTK passes on no change of size from what is in it
            m_viewport.Measure(orientation, -1, out _, out _, out _, out _);

            minimum = 0;
            natural = 0;
            bool isAlong = orientation == m_orientation;
            foreach (Gtk.Widget child in this.FindChildrenToLayOut())
            {
                if (isAlong)
                {
                    natural += this.MeasureAlong(child, forSize);
                    continue;
                }

                // A horizontal stack's child has the width it asked for, and its height is for that
                int along = this.IsHorizontal ? this.MeasureAlong(child, -1) : -1;
                child.Measure(orientation, along, out int childMinimum, out int childNatural, out _, out _);
                minimum = Math.Max(minimum, childMinimum);
                natural = Math.Max(natural, childNatural);
            }

            if (isAlong)
            {
                minimum = Math.Min(natural, 2 * this.ButtonLength);
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            int length = this.IsHorizontal ? width : height;
            int thickness = this.IsHorizontal ? height : width;

            // 1. How long everything is, and with that whether the buttons show. It is judged without the room kept clear for them, so
            //  putting that in can't be what decides there is somewhere to scroll.
            List<Gtk.Widget> children = this.FindChildrenToLayOut();
            List<int> lengths = children.ConvertAll(child => this.MeasureAlong(child, this.IsHorizontal ? -1 : thickness));
            int contentLength = lengths.Sum();
            bool areButtonsShown = BumpStackRules.For(m_scrollingEnabled, 0.0, contentLength - length).AreShown;
            m_clearance = BumpStackRules.ButtonClearance(areButtonsShown, this.ButtonLength, m_edgeClearanceOffset);
            m_scrollableLength = areButtonsShown ? Math.Max(0.0, contentLength + (2.0 * m_clearance) - length) : 0.0;

            // 2. Where it is scrolled to: where it was, as far as the content still goes, or where the one to show shows
            m_offset = BumpStackRules.NudgedOffset(m_offset, 0.0, m_scrollableLength);
            this.PlaceContent(children, lengths, length, thickness);
            if (this.TryFindRevealOffset(length, out double revealed))
            {
                m_offset = revealed;
                this.PlaceContent(children, lengths, length, thickness);
            }

            // 3. The viewport over all of the stack, and the buttons over its ends
            m_viewport.Allocate(width, height, -1, null);
            this.PlaceButton(m_backButton, 0.0, areButtonsShown, length, thickness);
            this.PlaceButton(m_forwardButton, length - this.ButtonLength, areButtonsShown, length, thickness);
            BumpStackRules buttons = BumpStackRules.For(m_scrollingEnabled, m_offset, m_scrollableLength);
            m_backButton.SetSensitive(buttons.CanBumpBack);
            m_forwardButton.SetSensitive(buttons.CanBumpForward);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            base.OnSnapshot(snapshot);
            this.SnapshotChild(m_viewport, snapshot);
            this.SnapshotChild(m_backButton, snapshot);
            this.SnapshotChild(m_forwardButton, snapshot);
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>One bump of a button</summary>
        internal void Bump (bool isForward) => this.MoveBy(isForward ? this.BumpAmount : -this.BumpAmount);

        // Matches what is in the viewport to Children, in their order, which is the order Tab goes in
        private void SyncChildren ()
        {
            // 1. What left. The stack forgets it before letting go of it, since that moves the keyboard focus and handlers run in the middle.
            List<Gtk.Widget> removed = m_attachedChildren.Where(child => !this.Children.Contains(child)).ToList();
            m_attachedChildren.Clear();
            m_attachedChildren.AddRange(this.Children.Distinct());
            foreach (Gtk.Widget child in removed)
            {
                if (child.GetParent() == m_viewport)
                {
                    child.Unparent();
                }
            }

            // 2. What is here
            Gtk.Widget previous = null;
            foreach (Gtk.Widget child in m_attachedChildren)
            {
                if ((child.GetParent() != m_viewport) || (child.GetPrevSibling() != previous))
                {
                    child.InsertAfter(m_viewport, previous);
                }

                previous = child;
            }

            this.QueueResize();
        }

        private void ApplyButtonTiming ()
        {
            foreach (BumpStackButton button in new[] { m_backButton, m_forwardButton })
            {
                button.RepeatDelay = TimeSpan.FromMilliseconds(m_bumpDelay);
                button.RepeatInterval = TimeSpan.FromMilliseconds(m_bumpInterval);
            }
        }

        private List<Gtk.Widget> FindChildrenToLayOut () => m_attachedChildren.Where(child => child.ShouldLayout()).ToList();

        /// <param name="child">The child to measure</param>
        /// <param name="thickness">How thick the stack is across, or -1 when that isn't settled</param>
        private int MeasureAlong (Gtk.Widget child, int thickness)
        {
            if (thickness >= 0)
            {
                Gtk.Orientation across = this.IsHorizontal ? Gtk.Orientation.Vertical : Gtk.Orientation.Horizontal;
                child.Measure(across, -1, out int leastThickness, out _, out _, out _);
                thickness = Math.Max(thickness, leastThickness);
            }

            child.Measure(m_orientation, thickness, out _, out int natural, out _, out _);
            return natural;
        }

        private void PlaceContent (List<Gtk.Widget> children, List<int> lengths, int length, int thickness)
        {
            double start = m_clearance - m_offset;
            for (int index = 0; index < children.Count; ++index)
            {
                this.PlaceAlong(children[index], start, lengths[index], length, thickness);
                start += lengths[index];
            }
        }

        private void PlaceButton (BumpStackButton button, double start, bool isShown, int length, int thickness)
        {
            button.SetChildVisible(isShown);
            if (isShown)
            {
                button.SetRun(this.IsHorizontal, this.IsRightToLeft);
                button.Measure(Gtk.Orientation.Horizontal, -1, out _, out _, out _, out _);
                this.PlaceAlong(button, start, this.ButtonLength, length, thickness);
            }
        }

        // The stack runs from its right where text does
        private void PlaceAlong (Gtk.Widget widget, double start, int widgetLength, int length, int thickness)
        {
            if (!this.IsHorizontal)
            {
                PlaceChild(widget, 0.0, start, thickness, widgetLength);
                return;
            }

            PlaceChild(widget, this.IsRightToLeft ? length - start - widgetLength : start, 0.0, widgetLength, thickness);
        }

        // Where the stack is scrolled to for the widget waiting to be shown to be in view and clear of the buttons, from where it is now
        private bool TryFindRevealOffset (int length, out double offset)
        {
            offset = 0.0;
            Gtk.Widget widget = m_widgetToReveal;
            m_widgetToReveal = null;
            if ((widget == null) || !widget.IsAncestor(m_viewport) || !widget.ComputeBounds(m_viewport, out Graphene.Rect bounds))
            {
                return false;
            }

            double widgetLength = this.IsHorizontal ? bounds.GetWidth() : bounds.GetHeight();
            double start = this.IsHorizontal ? bounds.GetX() : bounds.GetY();
            if (this.IsHorizontal && this.IsRightToLeft)
            {
                start = length - start - widgetLength;
            }

            double? resolved = ScrollIntoViewMath.ResolveAxisOffset(start, widgetLength, m_offset, length, m_scrollableLength, m_clearance, m_clearance);
            offset = resolved ?? 0.0;
            return resolved.HasValue;
        }

        private void Reveal (Gtk.Widget widget)
        {
            m_widgetToReveal = widget;
            this.MoveContent();
        }

        /// <summary>Scrolls by this many pixels, as far as the content goes. False when it was already as far as it goes that way.</summary>
        private bool MoveBy (double change)
        {
            double offset = BumpStackRules.NudgedOffset(m_offset, change, m_scrollableLength);
            if (!m_scrollingEnabled || (offset == m_offset))
            {
                return false;
            }

            m_offset = offset;
            this.MoveContent();
            return true;
        }

        // Places everything again, with something else under a pointer that hasn't moved
        private void MoveContent ()
        {
            this.QueueAllocate();
            this.AimPointerAgain();
        }

        private void RedrawButtons ()
        {
            m_backButton.QueueDraw();
            m_forwardButton.QueueDraw();
        }
    }
}
