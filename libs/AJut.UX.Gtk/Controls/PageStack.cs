namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Diagnostics;
    using System.Linq;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ PageStack ]==================================================
    // BumpStack's sibling for paging, the GTK twin of WinUI3's PageStack: one child (a page) shows at a time, with a page button at
    // each end and, optionally, a strip of dots and a page count. A click on a page button or a dot runs an animated transition to
    // that page. The neighbor pages sit just past the shown one, faded and mostly cut off, so a sliver of each shows past its page
    // button as a hint that there is more. Which page shows, where each page sits, how faded it is, how a transition eases, and
    // which dots the strip shows are AJut.UX's PageStackRules and PageStackDotRange, which every stack's PageStack follows.
    //
    // Each child goes in a host the stack owns, so the stack can move and fade a page without writing to the app's own widget. A
    // page that isn't the shown one takes no clicks and no keyboard, and one that can't be seen at all isn't drawn.
    //
    // Leaving a page: the keyboard, when it is somewhere on that page, goes to the stack itself, so nothing typed after goes into a
    // page nobody can see. A press that is still going on there ends too, so a button held on it stops repeating.
    //
    // Across the stack it is as thick as its thickest page, plus the page padding and the dot strip. Along it, it asks for its
    // longest page with the page buttons and the peeks around it. Pages are given all the room there is.
    //
    // The page buttons (the progression buttons) are AJutButtons, so they take its look, ghosting and accent. They run along their
    // side of the stack up to ProgressionButtonMaxLength, centered on the pages, or the stack's full length past the dot strip when
    // it is zero, and sit ProgressionButtonEdgeMargin off the edge they are against. Each draws its chevron unless it is given a
    // picture of its own (BackButtonContent, ForwardButtonContent), and the pages are inset by the longer of the two. The first and
    // last pages slide to sit ProgressionButtonContentMargin past their button (PageStackRules.EndPageShift).
    //
    // The dot strip slides with the pages: a pick turns its dot current at once, and the strip then shifts by however many dots the
    // pick was away, on the same clock and easing as the page transition, so the current dot settles back where the range puts it.
    // While it slides the strip holds the dots of both ranges, so the ones leaving slide out of view rather than vanish. A jump too
    // far for the two strips to share a dot takes its new place at once.
    //
    // Everything that moves is stepped once a frame by one tick callback, which runs only while something is moving. GTK keeps the
    // stack for as long as one is set, so it is taken off as the stack leaves the screen, with everything landed where it was going.
    //
    // Where text runs right to left, so does the stack.
    /// <summary>
    /// Shows one of its children at a time as a page, with a page button at each end and an optional dot strip, and runs an
    /// animated transition to whichever page is picked. The neighbor pages peek in, faded, past the page buttons.
    /// </summary>
    [GObject.Subclass<ThemedView>]
    public partial class PageStack : ThemedView
    {
        private const double kDotPadding = 3.0;
        private const double kPageCountGap = 8.0;
        private const double kDefaultTransitionMilliseconds = 600.0;

        private readonly ClippingViewport m_pagesClip = ClippingViewport.New();
        private readonly ClippingViewport m_dotsClip = ClippingViewport.New();
        private readonly PageStackCount m_pageCount = PageStackCount.New();
        private readonly PageStackButton m_backButton = PageStackButton.New(isForward: false);
        private readonly PageStackButton m_forwardButton = PageStackButton.New(isForward: true);
        private readonly List<PageStackDot> m_dots = new List<PageStackDot>();
        private List<PageStackHost> m_hosts = new List<PageStackHost>();
        private Gtk.Orientation m_orientation = Gtk.Orientation.Horizontal;
        private int m_selectedIndex;
        private bool m_showDots;
        private int m_dotReach = 5;
        private bool m_showPageCount;
        private string m_pageCountFormat = PageStackRules.kDefaultPageCountFormat;
        private double m_pageSpacing = 8.0;
        private double m_pagePeek = 16.0;
        private AJutButton.ButtonPadding? m_pagePadding;
        private AJutButton.ButtonPadding? m_dotStripPadding;
        private double m_inactivePageOpacity = 0.25;
        private double m_dotSize = 8.0;
        private string m_dotColorKey = ThemedColorKeys.PageStack_Dot;
        private string m_currentDotColorKey = ThemedColorKeys.PageStack_CurrentDot;
        private double m_progressionButtonMaxLength = 90.0;
        private double m_progressionButtonEdgeMargin = 3.0;
        private double m_progressionButtonContentMargin = 3.0;
        private AJutButton.ButtonPadding m_progressionButtonPadding = new AJutButton.ButtonPadding(9, 7, 9, 7);
        private double m_progressionButtonCornerRadius;
        private double m_progressionButtonFontSize = 12.0;
        private bool m_progressionButtonIsGhost = true;
        private ColorArgb? m_progressionButtonPropagatedAccentColor;
        private string m_progressionButtonBackgroundColorKey;
        private string m_progressionButtonForegroundColorKey;
        private string m_progressionButtonBorderColorKey;
        private Gdk.Paintable m_backButtonContent;
        private Gdk.Paintable m_forwardButtonContent;

        // Where the stack is, as a page index that sits between two pages during a transition
        private uint m_tick;
        private double m_position;
        private bool m_isInTransition;
        private double m_transitionFrom;
        private double m_transitionTo;
        private long m_transitionStartTimestamp;

        // The dots there are, one for each page from the first of them, and which page's dot the strip starts at, between two during a slide
        private int m_dotSpanFirstPage;
        private int m_rangeDotCount;
        private double m_dotScroll;
        private double m_dotScrollFrom;
        private int m_dotScrollTo;
        private bool m_isDotSliding;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes an empty stack whose pages run from left to right</summary>
        public static new PageStack New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.SetFocusable(true);
            this.SetOverflow(Gtk.Overflow.Hidden);

            // The buttons after the pages, so they are over the peeks for drawing and for the pointer
            foreach (Gtk.Widget child in new Gtk.Widget[] { m_pagesClip, m_dotsClip, m_pageCount, m_backButton, m_forwardButton })
            {
                child.SetParent(this);
            }

            // Its own collection, so the handler lives exactly as long as the stack and needs no unsubscribe
            this.Children.CollectionChanged += this.Children_OnCollectionChanged;

            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.OnKeyPressed += WeakRelay.For<PageStack, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnKeyPressed);
            this.AddController(keys);

            Gtk.GestureClick click = Gtk.GestureClick.New();
            click.OnPressed += WeakRelay.For<PageStack, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPointerPressed);
            this.AddController(click);

            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
            this.OnUnmap += this.OnOwnUnmap;
            this.ApplyProgressionButtonLook();
            this.RefreshShownPage();
            this.RefreshDots();
            this.RefreshPageCount();
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="SelectedIndex"/> changes, whether set from code, a click, a key, or a page added or removed</summary>
        public event EventHandler<EventArgs> SelectedIndexChanged;

        private void Children_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            // 1. The page the stack shows goes on being the one it shows as pages are added and removed. One moved or replaced keeps the index.
            int oldPageCount = m_hosts.Count;
            int selectedIndex = e.Action switch
            {
                NotifyCollectionChangedAction.Add => PageStackRules.SelectedIndexAfterInsert(m_selectedIndex, oldPageCount, e.NewStartingIndex, e.NewItems.Count),
                NotifyCollectionChangedAction.Remove => PageStackRules.SelectedIndexAfterRemoval(m_selectedIndex, oldPageCount, e.OldStartingIndex, e.OldItems.Count),
                _ => m_selectedIndex,
            };
            bool hasChanged = selectedIndex != m_selectedIndex;
            m_selectedIndex = selectedIndex;

            // 2. Its place is taken at once: only a pick runs a transition
            List<PageStackHost> removed = this.SyncHosts();
            this.JumpTo(this.EffectiveSelectedIndex);
            this.RefreshDots();
            this.RefreshPageCount();
            this.QueueResize();

            // 3. What left is let go of last, since that can move the keyboard, and the app's handlers for that find the stack as it is now
            foreach (PageStackHost host in removed)
            {
                this.LeavePage(host);
                host.Child = null;
                host.Unparent();
            }

            this.RefreshShownPage();
            if (hasChanged)
            {
                this.SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnOwnRealize (Gtk.Widget sender, EventArgs e)
        {
            ThemedColors.ColorsInEffectChanged -= this.OnColorsInEffectChanged;
            ThemedColors.ColorsInEffectChanged += this.OnColorsInEffectChanged;
            this.ApplyProgressionButtonColors();
        }

        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => ThemedColors.ColorsInEffectChanged -= this.OnColorsInEffectChanged;

        private void OnColorsInEffectChanged (object sender, EventArgs e) => this.ApplyProgressionButtonColors();

        // Lands everything where it was going, and lets go of the tick callback
        private void OnOwnUnmap (Gtk.Widget sender, EventArgs e)
        {
            if (m_tick != 0)
            {
                this.RemoveTickCallback(m_tick);
                m_tick = 0;
            }

            if (m_isInTransition)
            {
                this.JumpTo((int)m_transitionTo);
            }

            foreach (PageStackDot dot in m_dots)
            {
                dot.LandLook();
            }
        }

        // Answers whether the key was the stack's, which stops it going any further. Keys that whatever has the keyboard on the page has
        //  no use for come here as well.
        private static bool OnKeyPressed (PageStack self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            const Gdk.ModifierType kModifiers = Gdk.ModifierType.ControlMask | Gdk.ModifierType.AltMask | Gdk.ModifierType.SuperMask | Gdk.ModifierType.ShiftMask;

            if ((e.State & kModifiers) != 0)
            {
                return false;
            }

            int shown = self.EffectiveSelectedIndex;
            int towardRight = self.IsRightToLeft ? -1 : 1;
            int target;
            switch ((int)e.Keyval)
            {
                case Gdk.Constants.KEY_Left or Gdk.Constants.KEY_KP_Left when self.IsHorizontal:
                    target = shown - towardRight;
                    break;

                case Gdk.Constants.KEY_Right or Gdk.Constants.KEY_KP_Right when self.IsHorizontal:
                    target = shown + towardRight;
                    break;

                case Gdk.Constants.KEY_Up or Gdk.Constants.KEY_KP_Up when !self.IsHorizontal:
                    target = shown - 1;
                    break;

                case Gdk.Constants.KEY_Down or Gdk.Constants.KEY_KP_Down when !self.IsHorizontal:
                    target = shown + 1;
                    break;

                case Gdk.Constants.KEY_Home or Gdk.Constants.KEY_KP_Home:
                    target = 0;
                    break;

                case Gdk.Constants.KEY_End or Gdk.Constants.KEY_KP_End:
                    target = self.Children.Count - 1;
                    break;

                default:
                    return false;
            }

            // Past the last page an arrow would go on to GTK, which moves the keyboard out of the stack with it. One press too many
            //  shouldn't do that.
            return self.GoTo(target) || self.HasFocus;
        }

        // A press on nothing that takes the keyboard for itself gives it to the stack, for its keys to page
        private static void OnPointerPressed (PageStack self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e) => self.TakeKeyboard();

        private bool OnTick (Gtk.Widget sender, Gdk.FrameClock clock)
        {
            // The transition first, since landing it can set a dot easing
            bool isAnyMoving = this.StepTransition();
            foreach (PageStackDot dot in m_dots)
            {
                isAnyMoving |= dot.StepLook();
            }

            if (!isAnyMoving)
            {
                m_tick = 0;
            }

            return isAnyMoving ? GLib.Constants.SOURCE_CONTINUE : GLib.Constants.SOURCE_REMOVE;
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The pages, in order. Each is given the whole page area. The stack parents each one, so add it here and nowhere else.
        /// </summary>
        public ObservableCollection<Gtk.Widget> Children { get; } = new ObservableCollection<Gtk.Widget>();

        /// <summary>Which way the pages run: Horizontal (the default) or Vertical</summary>
        public Gtk.Orientation Orientation
        {
            get => m_orientation;
            set
            {
                if (m_orientation != value)
                {
                    m_orientation = value;
                    this.RefreshPageCount();
                    this.QueueResize();
                }
            }
        }

        /// <summary>
        /// The index of the page shown. An index past either end shows the page at that end, and is kept as given, so one
        /// set before the pages are added still lands once they are. Setting it runs a transition to that page.
        /// </summary>
        public int SelectedIndex
        {
            get => m_selectedIndex;
            set
            {
                if (m_selectedIndex != value)
                {
                    m_selectedIndex = value;
                    this.BeginTransitionTo(this.EffectiveSelectedIndex);
                    this.RefreshDots(slideDots: m_isInTransition);
                    this.RefreshPageCount();
                    this.RefreshShownPage();
                    this.SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>Whether a strip of dots shows under the pages (beside them when vertical), one per page in the dot range</summary>
        public bool ShowDots
        {
            get => m_showDots;
            set
            {
                m_showDots = value;
                this.RefreshDots();
                this.QueueResize();
            }
        }

        /// <summary>
        /// How many dots show behind and ahead of the current page's dot: 5 shows 11 dots, plus a smaller, faded dot at
        /// each end while there are more pages past them. Clicking one of those goes to the page just past the range.
        /// </summary>
        public int DotReach
        {
            get => m_dotReach;
            set
            {
                m_dotReach = value;
                this.RefreshDots();
                this.QueueResize();
            }
        }

        /// <summary>Whether the page count ("3 of 7") shows after the dots, or on its own where the dots would be when they are off</summary>
        public bool ShowPageCount
        {
            get => m_showPageCount;
            set
            {
                m_showPageCount = value;
                this.RefreshPageCount();
            }
        }

        /// <summary>
        /// The page count's text, with {0} for the shown page's number from one and {1} for the page count: "{0} of {1}"
        /// by default. The format's own words draw smaller and fainter than the counts, and when vertical, each word goes
        /// on a line of its own.
        /// </summary>
        public string PageCountFormat
        {
            get => m_pageCountFormat;
            set
            {
                m_pageCountFormat = value;
                this.RefreshPageCount();
            }
        }

        /// <summary>How long a transition from one page to another takes, eased out; zero jumps straight there</summary>
        public TimeSpan TransitionDuration { get; set; } = TimeSpan.FromMilliseconds(kDefaultTransitionMilliseconds);

        /// <summary>The gap between one page and the next, in pixels</summary>
        public double PageSpacing
        {
            get => m_pageSpacing;
            set
            {
                m_pageSpacing = value;
                this.QueueResize();
            }
        }

        /// <summary>How much of each neighbor page shows past its page button, in pixels, as a hint that there is more</summary>
        public double PagePeek
        {
            get => m_pagePeek;
            set
            {
                m_pagePeek = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// The space around the pages, inside the page buttons. Null, the default, is 5 on the side the pages would otherwise
        /// crowd: the top when horizontal, the left when vertical. When neither the dots nor the page count shows, the
        /// bottom (or right) gets 5 as well, since no strip sits there.
        /// </summary>
        public AJutButton.ButtonPadding? PagePadding
        {
            get => m_pagePadding;
            set
            {
                m_pagePadding = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// The space around the dot strip. Null, the default, is 4 on the side facing the pages: the top when horizontal, the
        /// left when vertical. When vertical with no dots, the right gets 4 as well, so the page count stays off the edge.
        /// </summary>
        public AJutButton.ButtonPadding? DotStripPadding
        {
            get => m_dotStripPadding;
            set
            {
                m_dotStripPadding = value;
                this.QueueResize();
            }
        }

        /// <summary>How opaque the pages that are not shown draw, so their peeks read as hints rather than content</summary>
        public double InactivePageOpacity
        {
            get => m_inactivePageOpacity;
            set
            {
                m_inactivePageOpacity = value;
                this.QueueAllocate();
            }
        }

        /// <summary>The <see cref="ThemedColors"/> key every dot but the current page's fills with, and the page count is drawn in</summary>
        public string DotColorKey
        {
            get => m_dotColorKey;
            set
            {
                m_dotColorKey = value;
                this.RedrawDotStrip();
            }
        }

        /// <summary>The <see cref="ThemedColors"/> key the current page's dot fills with</summary>
        public string CurrentDotColorKey
        {
            get => m_currentDotColorKey;
            set
            {
                m_currentDotColorKey = value;
                this.RedrawDotStrip();
            }
        }

        /// <summary>The diameter of a full size dot, in pixels; the edge dots draw smaller</summary>
        public double DotSize
        {
            get => m_dotSize;
            set
            {
                m_dotSize = value;
                this.RedrawDotStrip();
                this.QueueResize();
            }
        }

        /// <summary>
        /// How far each progression button may run along the side it sits on, in pixels: up and down when horizontal, side
        /// to side when vertical. A capped button centers on the pages. Zero (or NaN) runs it the stack's full length, past
        /// the dot strip. 90 by default.
        /// </summary>
        public double ProgressionButtonMaxLength
        {
            get => m_progressionButtonMaxLength;
            set
            {
                m_progressionButtonMaxLength = value;
                this.QueueAllocate();
            }
        }

        /// <summary>
        /// The space between each progression button and the edge of the stack it sits against, in pixels: the left and
        /// right ends when horizontal, the top and bottom when vertical. The pages are inset by it too, so the peeks keep
        /// their size. 3 by default.
        /// </summary>
        public double ProgressionButtonEdgeMargin
        {
            get => m_progressionButtonEdgeMargin;
            set
            {
                m_progressionButtonEdgeMargin = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// How far the first page sits past the back progression button, and the last page past the forward one, in pixels.
        /// A page in the middle leaves room for its neighbors' peeks (PagePeek and PageSpacing) on both sides; an end page
        /// has no neighbor on its far side, so the pages slide to bring it this close, and the neighbor on the other side
        /// peeks in wider by as much. Moving off an end page eases the slide out with the transition. 3 by default.
        /// </summary>
        public double ProgressionButtonContentMargin
        {
            get => m_progressionButtonContentMargin;
            set
            {
                m_progressionButtonContentMargin = value;
                this.QueueAllocate();
            }
        }

        /// <summary>
        /// The space inside each progression button, around its chevron or picture: 9 left and right, 7 top and bottom by default
        /// </summary>
        public AJutButton.ButtonPadding ProgressionButtonPadding
        {
            get => m_progressionButtonPadding;
            set
            {
                m_progressionButtonPadding = value;
                this.ApplyProgressionButtonLook();
            }
        }

        /// <summary>The corner radius of each progression button, in pixels, 0 by default</summary>
        public double ProgressionButtonCornerRadius
        {
            get => m_progressionButtonCornerRadius;
            set
            {
                m_progressionButtonCornerRadius = value;
                this.ApplyProgressionButtonLook();
            }
        }

        /// <summary>The size of the progression buttons' chevrons, in pixels: the glyph's font size on the other stacks</summary>
        public double ProgressionButtonFontSize
        {
            get => m_progressionButtonFontSize;
            set
            {
                m_progressionButtonFontSize = value;
                this.ApplyProgressionButtonLook();
            }
        }

        /// <summary>
        /// When true (the default), the progression buttons draw no background or border at rest, as an AJutButton's
        /// IsGhost does, so the neighbor pages' peeks show through them until they are pointed at
        /// </summary>
        public bool ProgressionButtonIsGhost
        {
            get => m_progressionButtonIsGhost;
            set
            {
                m_progressionButtonIsGhost = value;
                this.ApplyProgressionButtonLook();
            }
        }

        /// <summary>
        /// An optional accent the progression buttons take every state's colors from, as an AJutButton's
        /// PropagatedAccentColor does. Null, the default, means none.
        /// </summary>
        public ColorArgb? ProgressionButtonPropagatedAccentColor
        {
            get => m_progressionButtonPropagatedAccentColor;
            set
            {
                m_progressionButtonPropagatedAccentColor = value;
                this.ApplyProgressionButtonLook();
            }
        }

        /// <summary>
        /// The <see cref="ThemedColors"/> key the progression buttons fill with at rest. Null, the default, leaves it to the
        /// AJutButton look (or the accent's, with ProgressionButtonPropagatedAccentColor set). The buttons sit over the
        /// neighbor pages' peeks, so a see-through fill shows the peek through them.
        /// </summary>
        public string ProgressionButtonBackgroundColorKey
        {
            get => m_progressionButtonBackgroundColorKey;
            set
            {
                m_progressionButtonBackgroundColorKey = value;
                this.ApplyProgressionButtonColors();
            }
        }

        /// <summary>
        /// The <see cref="ThemedColors"/> key the progression buttons' chevrons and pictures draw in at rest. Null, the
        /// default, leaves it to the AJutButton look (or the accent's).
        /// </summary>
        public string ProgressionButtonForegroundColorKey
        {
            get => m_progressionButtonForegroundColorKey;
            set
            {
                m_progressionButtonForegroundColorKey = value;
                this.ApplyProgressionButtonColors();
            }
        }

        /// <summary>
        /// The <see cref="ThemedColors"/> key the progression buttons are outlined in at rest. Null, the default, leaves it
        /// to the AJutButton look (or the accent's).
        /// </summary>
        public string ProgressionButtonBorderColorKey
        {
            get => m_progressionButtonBorderColorKey;
            set
            {
                m_progressionButtonBorderColorKey = value;
                this.ApplyProgressionButtonColors();
            }
        }

        /// <summary>
        /// The picture the back progression button shows, drawn in the button's foreground at its own size. With none, it is
        /// the back chevron. The pages are inset by the longer of the two buttons.
        /// </summary>
        public Gdk.Paintable BackButtonContent
        {
            get => m_backButtonContent;
            set
            {
                m_backButtonContent = value;
                this.ApplyProgressionButtonLook();
            }
        }

        /// <summary>
        /// The picture the forward progression button shows, drawn in the button's foreground at its own size. With none, it
        /// is the forward chevron. The pages are inset by the longer of the two buttons.
        /// </summary>
        public Gdk.Paintable ForwardButtonContent
        {
            get => m_forwardButtonContent;
            set
            {
                m_forwardButtonContent = value;
                this.ApplyProgressionButtonLook();
            }
        }

        internal PageStackButton BackButton => m_backButton;
        internal PageStackButton ForwardButton => m_forwardButton;
        internal PageStackCount PageCount => m_pageCount;
        internal IReadOnlyList<PageStackDot> Dots => m_dots;
        internal double Position => m_position;

        /// <summary>Whether anything is moving: a transition, or a dot easing to a new look</summary>
        internal bool IsAnimating => m_tick != 0;

        private bool IsHorizontal => m_orientation == Gtk.Orientation.Horizontal;
        private bool IsRightToLeft => this.GetDirection() == Gtk.TextDirection.Rtl;
        private int EffectiveSelectedIndex => PageStackRules.EffectiveSelectedIndex(m_selectedIndex, m_hosts.Count);
        private double DotCellLength => m_dotSize + (2.0 * kDotPadding);

        // The pages' padding. Left unset, it pads their far side too while no strip sits there.
        private AJutButton.ButtonPadding EffectivePagePadding
        {
            get
            {
                const double kDefaultGap = 5.0;
                return m_pagePadding ?? this.MakeDefaultPadding(
                    kDefaultGap,
                    isGapOnBothSides: !PageStackRules.IsDotStripShown(m_showDots, m_showPageCount, m_hosts.Count)
                );
            }
        }

        // The dot strip's padding. A vertical count with no dots beside it would run to the stack's edge, so left unset it gets the gap
        //  there too.
        private AJutButton.ButtonPadding EffectiveDotStripPadding
        {
            get
            {
                const double kDefaultGap = 4.0;
                return m_dotStripPadding ?? this.MakeDefaultPadding(
                    kDefaultGap,
                    isGapOnBothSides: !this.IsHorizontal && !PageStackRules.AreDotsShown(m_showDots, m_hosts.Count)
                );
            }
        }

        // ===========[ Public Interface Methods ]==============================
        // Text that wraps on a page is taller the narrower the page is
        protected override Gtk.SizeRequestMode OnGetRequestMode () => Gtk.SizeRequestMode.HeightForWidth;

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // Their answers aren't used, but until they are asked GTK passes on no change of size from what is in them
            m_pagesClip.Measure(orientation, -1, out _, out _, out _, out _);
            m_dotsClip.Measure(orientation, -1, out _, out _, out _, out _);

            // 1. The largest page, at the width it would have
            bool isWidth = orientation == Gtk.Orientation.Horizontal;
            int pageWidth = (isWidth || (forSize < 0)) ? -1 : this.FindPageLength(Gtk.Orientation.Horizontal, forSize);
            minimum = 0;
            natural = 0;
            foreach (PageStackHost host in m_hosts)
            {
                host.Measure(orientation, pageWidth, out int pageMinimum, out int pageNatural, out _, out _);
                minimum = Math.Max(minimum, pageMinimum);
                natural = Math.Max(natural, pageNatural);
            }

            // 2. What goes around it, and along the stack at least all of the dot strip. The strip is cut off sooner than it would
            //  make a window wider, since it can be asked to show a dot for every page.
            int around = (int)Math.Ceiling(this.FindRoomAroundPage(orientation));
            minimum += around;
            natural += around;
            if (orientation == m_orientation)
            {
                AJutButton.ButtonPadding padding = this.EffectiveDotStripPadding;
                double paddingAlong = isWidth ? padding.Left + padding.Right : padding.Top + padding.Bottom;
                natural = Math.Max(natural, (int)Math.Ceiling(this.MeasureDotStrip().Length + paddingAlong));
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            double stripThickness = this.FindDotStripThickness();
            double pagesWidth = this.IsHorizontal ? width : Math.Max(0.0, width - stripThickness);
            double pagesHeight = this.IsHorizontal ? Math.Max(0.0, height - stripThickness) : height;
            this.PlacePages(width, height, pagesWidth);
            this.Place(m_pagesClip, 0.0, 0.0, pagesWidth, pagesHeight, width);

            bool areButtonsShown = PageStackRules.ArePageButtonsShown(m_hosts.Count);
            this.PlaceProgressionButton(m_backButton, isBack: true, areButtonsShown, width, height, pagesWidth, pagesHeight);
            this.PlaceProgressionButton(m_forwardButton, isBack: false, areButtonsShown, width, height, pagesWidth, pagesHeight);
            this.PlaceDotStrip(width, height, stripThickness);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            base.OnSnapshot(snapshot);
            for (Gtk.Widget child = this.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                this.SnapshotChild(child, snapshot);
            }

            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(this.GetWidth(), this.GetHeight());
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// Picks a page as a person does, through a page button, a dot or a key: false when there is no such page, or the stack
        /// already shows it
        /// </summary>
        internal bool GoTo (int pageIndex)
        {
            if ((pageIndex < 0) || (pageIndex >= m_hosts.Count) || (pageIndex == this.EffectiveSelectedIndex))
            {
                return false;
            }

            this.SelectedIndex = pageIndex;
            return true;
        }

        /// <summary>One click of a page button. The keyboard comes to the stack with it, so its keys go on from there.</summary>
        internal void GoToNeighbor (bool isForward)
        {
            this.TakeKeyboard();
            this.GoTo(this.EffectiveSelectedIndex + (isForward ? 1 : -1));
        }

        /// <summary>
        /// Has the stack step what is moving once a frame, unless it is already. False while it isn't on the screen, where there are no
        /// frames to step it.
        /// </summary>
        internal bool StartAnimating ()
        {
            if (!this.GetMapped())
            {
                return false;
            }

            if (m_tick == 0)
            {
                m_tick = this.AddTickCallback(this.OnTick);
            }

            return true;
        }

        // Matches the hosts to Children, one each and in the same order, which is the order Tab goes in. A page keeps its host as others
        //  come and go around it, so it keeps the keyboard and everything else it has. Answers the hosts no page has now.
        private List<PageStackHost> SyncHosts ()
        {
            List<PageStackHost> unclaimed = m_hosts;
            var hosts = new List<PageStackHost>(this.Children.Count);
            foreach (Gtk.Widget page in this.Children)
            {
                PageStackHost host = unclaimed.Find(candidate => candidate.Page == page);
                if (host != null)
                {
                    unclaimed.Remove(host);
                }

                hosts.Add(host ?? PageStackHost.New(page));
            }

            m_hosts = hosts;
            Gtk.Widget previous = null;
            foreach (PageStackHost host in hosts)
            {
                if ((host.GetParent() != m_pagesClip) || (host.GetPrevSibling() != previous))
                {
                    host.InsertAfter(m_pagesClip, previous);
                }

                previous = host;
            }

            return unclaimed;
        }

        // Settles which page takes the pointer and the keyboard, and which page buttons have somewhere to go. Leaving a page can run the
        //  app's handlers, and those can pick yet another page, so the shown page is asked for again after.
        private void RefreshShownPage ()
        {
            foreach (PageStackHost host in m_hosts.ToArray())
            {
                if (host.IsShownPage && (host != this.FindShownHost()))
                {
                    this.LeavePage(host);
                }
            }

            PageStackHost shown = this.FindShownHost();
            if (shown != null)
            {
                shown.IsShownPage = true;
            }

            m_backButton.SetSensitive(PageStackRules.CanGoBack(this.EffectiveSelectedIndex));
            m_forwardButton.SetSensitive(PageStackRules.CanGoForward(this.EffectiveSelectedIndex, m_hosts.Count));
            this.AimPointerAgain();
        }

        private PageStackHost FindShownHost () => m_hosts.ElementAtOrDefault(this.EffectiveSelectedIndex);

        private void LeavePage (PageStackHost host)
        {
            host.IsShownPage = false;
            Gtk.Widget focused = this.FindFocused();
            if ((focused != null) && focused.IsAncestor(host) && !this.GrabFocus())
            {
                this.GetRoot().SetFocus(null);
            }

            host.EndPresses();
        }

        private Gtk.Widget FindFocused () => this.GetRoot()?.GetFocus();

        private void TakeKeyboard ()
        {
            Gtk.Widget focused = this.FindFocused();
            if ((focused != this) && (focused?.IsAncestor(this) != true))
            {
                this.GrabFocus();
            }
        }

        private void BeginTransitionTo (int pageIndex)
        {
            if ((pageIndex < 0) || (this.TransitionDuration <= TimeSpan.Zero) || !this.StartAnimating())
            {
                this.JumpTo(pageIndex);
                return;
            }

            // Started from wherever the stack is now, so a pick during a transition carries on from mid way
            m_isInTransition = true;
            m_transitionFrom = m_position;
            m_transitionTo = pageIndex;
            m_transitionStartTimestamp = Stopwatch.GetTimestamp();
        }

        private void JumpTo (int pageIndex)
        {
            m_isInTransition = false;
            this.LandDotSlide();
            m_position = Math.Max(0, pageIndex);
            this.ShowWhatCanBeSeen();
            this.QueueAllocate();
        }

        // A page past its neighbors' peeks can't be seen at all. A page's handlers can run as it comes and goes, so this is never called
        //  while the stack is being laid out.
        private void ShowWhatCanBeSeen ()
        {
            for (int index = 0; index < m_hosts.Count; ++index)
            {
                m_hosts[index].SetChildVisible(Math.Abs(index - m_position) <= 1.0);
            }
        }

        // Moves a transition along for the time gone by: true while it is still going
        private bool StepTransition ()
        {
            if (!m_isInTransition)
            {
                return false;
            }

            TimeSpan elapsed = Stopwatch.GetElapsedTime(m_transitionStartTimestamp);
            m_position = PageStackRules.TransitionPosition(m_transitionFrom, m_transitionTo, elapsed, this.TransitionDuration);
            if (m_isDotSliding)
            {
                m_dotScroll = PageStackRules.TransitionPosition(m_dotScrollFrom, m_dotScrollTo, elapsed, this.TransitionDuration);
            }

            this.ShowWhatCanBeSeen();
            this.QueueAllocate();
            if (PageStackRules.IsTransitionDone(elapsed, this.TransitionDuration))
            {
                m_isInTransition = false;
                this.LandDotSlide();
                this.AimPointerAgain();
            }

            return m_isInTransition;
        }

        /// <summary>How much of the stack's width or height is not the shown page's</summary>
        private double FindRoomAroundPage (Gtk.Orientation orientation)
        {
            AJutButton.ButtonPadding padding = this.EffectivePagePadding;
            double paddingRoom = (orientation == Gtk.Orientation.Horizontal) ? padding.Left + padding.Right : padding.Top + padding.Bottom;
            return paddingRoom + ((orientation == m_orientation) ? 2.0 * this.FindPageClearance() : this.FindDotStripThickness());
        }

        private int FindPageLength (Gtk.Orientation orientation, int stackLength) => Math.Max(0, (int)Math.Round(stackLength - this.FindRoomAroundPage(orientation)));

        // The pages are inset by the longer of the two buttons at both ends, so the shown page stays centered
        private double FindPageClearance ()
        {
            return PageStackRules.PageClearance(
                PageStackRules.ArePageButtonsShown(m_hosts.Count),
                Math.Max(m_backButton.FindLength(m_orientation), m_forwardButton.FindLength(m_orientation)),
                m_pagePeek,
                m_pageSpacing,
                m_progressionButtonEdgeMargin
            );
        }

        // Places and fades each page for where the stack is now, mid transition or not, inside the page padding
        private void PlacePages (int width, int height, double pagesWidth)
        {
            int pageWidth = this.FindPageLength(Gtk.Orientation.Horizontal, width);
            int pageHeight = this.FindPageLength(Gtk.Orientation.Vertical, height);
            int pageLength = this.IsHorizontal ? pageWidth : pageHeight;
            double clearance = this.FindPageClearance();
            AJutButton.ButtonPadding padding = this.EffectivePagePadding;

            // An end page has no neighbor on its far side to leave a peek for, so every page slides to put it
            //  ProgressionButtonContentMargin past that side's button
            double endShift = PageStackRules.EndPageShift(m_position, m_hosts.Count, m_pagePeek, m_pageSpacing, m_progressionButtonContentMargin);
            for (int index = 0; index < m_hosts.Count; ++index)
            {
                PageStackHost host = m_hosts[index];
                if (host.GetChildVisible())
                {
                    double along = clearance + endShift + PageStackRules.PageOffset(index, m_position, pageLength, m_pageSpacing);
                    host.SetOpacity(PageStackRules.PageOpacity(index, m_position, m_inactivePageOpacity));
                    this.Place(
                        host,
                        padding.Left + (this.IsHorizontal ? along : 0.0),
                        padding.Top + (this.IsHorizontal ? 0.0 : along),
                        pageWidth,
                        pageHeight,
                        pagesWidth
                    );
                }
            }
        }

        // Places a progression button on its side of the stack, at its own length along the stack, held off the edge it sits against.
        //  Uncapped, it runs the stack's full length across, past the dot strip. Capped, it keeps to the pages' area and centers on it.
        private void PlaceProgressionButton (PageStackButton button, bool isBack, bool isShown, int width, int height, double pagesWidth, double pagesHeight)
        {
            button.SetChildVisible(isShown);
            if (!isShown)
            {
                return;
            }

            button.SetRun(this.IsHorizontal, this.IsRightToLeft);
            double limit = PageStackRules.PageButtonLengthLimit(m_progressionButtonMaxLength);
            bool isCapped = !Double.IsPositiveInfinity(limit);
            double pagesThickness = this.IsHorizontal ? pagesHeight : pagesWidth;
            double thickness = isCapped ? Math.Min(limit, pagesThickness) : (this.IsHorizontal ? height : width);
            double across = isCapped ? (pagesThickness - thickness) / 2.0 : 0.0;

            int length = button.FindLength(m_orientation);
            double edge = Math.Max(0.0, m_progressionButtonEdgeMargin);
            double along = isBack ? edge : (this.IsHorizontal ? width : height) - edge - length;
            if (this.IsHorizontal)
            {
                this.Place(button, along, across, length, thickness, width);
            }
            else
            {
                this.Place(button, across, along, thickness, length, width);
            }
        }

        // Places the dot strip past the pages: the dots' viewport and the page count after it, centered along the stack inside the
        //  strip's padding, and each dot along the viewport for where the strip has slid to
        private void PlaceDotStrip (int width, int height, double stripThickness)
        {
            StripSize strip = this.MeasureDotStrip();
            m_dotsClip.SetChildVisible(strip.DotsLength > 0.0);
            m_pageCount.SetChildVisible(strip.CountLength > 0.0);
            if (strip.Length <= 0.0)
            {
                return;
            }

            // 1. The strip, inside its padding, and where in it the dots and the count start for the pair to be centered
            AJutButton.ButtonPadding padding = this.EffectiveDotStripPadding;
            double left = padding.Left + (this.IsHorizontal ? 0.0 : width - stripThickness);
            double top = padding.Top + (this.IsHorizontal ? height - stripThickness : 0.0);
            double innerWidth = width - padding.Right - left;
            double innerHeight = height - padding.Bottom - top;
            double start = ((this.IsHorizontal ? innerWidth : innerHeight) - strip.Length) / 2.0;

            // 2. The dots
            double cell = this.DotCellLength;
            if (strip.DotsLength > 0.0)
            {
                _PlaceInStrip(m_dotsClip, start, strip.DotsLength, cell);
                for (int index = 0; index < m_dots.Count; ++index)
                {
                    double along = (m_dotSpanFirstPage + index - m_dotScroll) * cell;
                    this.Place(
                        m_dots[index],
                        this.IsHorizontal ? along : 0.0,
                        this.IsHorizontal ? 0.0 : along,
                        cell,
                        cell,
                        this.IsHorizontal ? strip.DotsLength : cell
                    );
                }
            }

            // 3. The page count after them
            if (strip.CountLength > 0.0)
            {
                _PlaceInStrip(m_pageCount, start + strip.Length - strip.CountLength, strip.CountLength, strip.CountThickness);
            }

            void _PlaceInStrip (Gtk.Widget widget, double along, double length, double thickness)
            {
                double across = ((this.IsHorizontal ? innerHeight : innerWidth) - thickness) / 2.0;
                if (this.IsHorizontal)
                {
                    this.Place(widget, left + along, top + across, length, thickness, width);
                }
                else
                {
                    this.Place(widget, left + across, top + along, thickness, length, width);
                }
            }
        }

        // Everything is placed from the left, and the other way around where text runs right to left
        private void Place (Gtk.Widget widget, double x, double y, double width, double height, double roomWidth)
        {
            widget.Measure(Gtk.Orientation.Horizontal, -1, out _, out _, out _, out _);
            PlaceChild(widget, this.IsRightToLeft ? roomWidth - x - width : x, y, width, height);
        }

        private StripSize MeasureDotStrip ()
        {
            bool areDotsShown = PageStackRules.AreDotsShown(m_showDots, m_hosts.Count);
            double dotsLength = areDotsShown ? m_rangeDotCount * this.DotCellLength : 0.0;
            if (!PageStackRules.IsPageCountShown(m_showPageCount, m_hosts.Count))
            {
                return new StripSize(dotsLength, dotsLength, 0.0, 0.0);
            }

            m_pageCount.Measure(Gtk.Orientation.Horizontal, -1, out _, out int countWidth, out _, out _);
            m_pageCount.Measure(Gtk.Orientation.Vertical, -1, out _, out int countHeight, out _, out _);
            int countLength = this.IsHorizontal ? countWidth : countHeight;
            int countThickness = this.IsHorizontal ? countHeight : countWidth;
            return new StripSize(dotsLength + (areDotsShown ? kPageCountGap : 0.0) + countLength, dotsLength, countLength, countThickness);
        }

        // How thick the dot strip is across the stack: the dots or the page count, whichever is thicker, and its padding
        private double FindDotStripThickness ()
        {
            StripSize strip = this.MeasureDotStrip();
            if (strip.Length <= 0.0)
            {
                return 0.0;
            }

            AJutButton.ButtonPadding padding = this.EffectiveDotStripPadding;
            return Math.Max((strip.DotsLength > 0.0) ? this.DotCellLength : 0.0, strip.CountThickness)
                + (this.IsHorizontal ? padding.Top + padding.Bottom : padding.Left + padding.Right);
        }

        // Matches the dot strip to the shown page. With slideDots, the strip slides to its new place on the running transition's
        //  clock rather than taking it at once.
        private void RefreshDots (bool slideDots = false)
        {
            this.QueueAllocate();
            int pageCount = m_hosts.Count;
            if (!PageStackRules.AreDotsShown(m_showDots, pageCount))
            {
                m_isDotSliding = false;
                m_rangeDotCount = 0;
                this.SyncDotSpan(new PageStackRules.DotSpan(0, -1));
                return;
            }

            // 1. Where the strip is going, and whether it slides there or takes its place at once
            PageStackDotRange range = PageStackDotRange.For(pageCount, this.EffectiveSelectedIndex, m_dotReach);
            m_isDotSliding = slideDots && PageStackRules.ShouldSlideDots(m_dotScroll, range.FirstDotPage, range.DotCount);
            if (!m_isDotSliding)
            {
                m_dotScroll = range.FirstDotPage;
            }

            m_dotScrollFrom = m_dotScroll;
            m_dotScrollTo = range.FirstDotPage;
            m_rangeDotCount = range.DotCount;

            // 2. The dots it holds: the new range's, and while sliding the old one's too
            this.SyncDotSpan(
                m_isDotSliding
                    ? PageStackRules.DotSlideSpan(m_dotScroll, range.FirstDotPage, range.DotCount, pageCount)
                    : new PageStackRules.DotSpan(range.FirstDotPage, range.LastDotPage)
            );

            // 3. Set each for its page, against the new range, so a dot sliding out of view already looks like an edge dot
            for (int index = 0; index < m_dots.Count; ++index)
            {
                int page = m_dotSpanFirstPage + index;
                PageStackDot dot = m_dots[index];
                dot.PageIndex = page;
                dot.SetKind(range.KindOf(page));
                dot.SetAccessibleName($"Page {page + 1} of {pageCount}");
            }
        }

        // Keeps a dot for each page of the span, in order. The span only ever grows or shrinks at its ends, so each dot stays with its
        //  page and only the dots at the ends come and go.
        private void SyncDotSpan (PageStackRules.DotSpan span)
        {
            // 1. Drop the dots past either end of the span
            while ((m_dots.Count > 0) && (m_dotSpanFirstPage < span.FirstPage))
            {
                this.RemoveDotAt(0);
                ++m_dotSpanFirstPage;
            }

            while ((m_dots.Count > 0) && ((m_dotSpanFirstPage + m_dots.Count - 1) > span.LastPage))
            {
                this.RemoveDotAt(m_dots.Count - 1);
            }

            // 2. Add the dots the span reaches past what there is
            if (m_dots.Count == 0)
            {
                m_dotSpanFirstPage = span.FirstPage;
            }

            while ((m_dots.Count > 0) && (m_dotSpanFirstPage > span.FirstPage))
            {
                this.InsertDotAt(0);
                --m_dotSpanFirstPage;
            }

            while ((m_dotSpanFirstPage + m_dots.Count - 1) < span.LastPage)
            {
                this.InsertDotAt(m_dots.Count);
            }
        }

        private void InsertDotAt (int index)
        {
            PageStackDot dot = PageStackDot.New();
            dot.InsertAfter(m_dotsClip, (index > 0) ? m_dots[index - 1] : null);
            m_dots.Insert(index, dot);
        }

        private void RemoveDotAt (int index)
        {
            PageStackDot dot = m_dots[index];
            m_dots.RemoveAt(index);
            dot.Unparent();
        }

        // Ends a dot slide where it was going, and lets go of the dots that slid out of view
        private void LandDotSlide ()
        {
            if (m_isDotSliding)
            {
                m_isDotSliding = false;
                m_dotScroll = m_dotScrollTo;
                this.RefreshDots();
            }
        }

        private void RedrawDotStrip ()
        {
            m_pageCount.QueueDraw();
            foreach (PageStackDot dot in m_dots)
            {
                dot.QueueDraw();
            }
        }

        // Fills the page count from PageCountFormat for the shown page, split for the orientation
        private void RefreshPageCount ()
        {
            bool isShown = PageStackRules.IsPageCountShown(m_showPageCount, m_hosts.Count);
            int shownPage = this.EffectiveSelectedIndex;
            m_pageCount.SetParts(
                isShown ? PageStackRules.SplitPageCount(m_pageCountFormat, shownPage, m_hosts.Count, isVertical: !this.IsHorizontal) : default,
                isVertical: !this.IsHorizontal,
                isShown ? PageStackRules.PageCountText(m_pageCountFormat, shownPage, m_hosts.Count) : null
            );
            this.QueueResize();
        }

        // Hands the progression button properties to the two buttons, and lays the stack out again, since the padding, chevron size and
        //  pictures set each button's length
        private void ApplyProgressionButtonLook ()
        {
            m_backButton.Content = m_backButtonContent;
            m_forwardButton.Content = m_forwardButtonContent;
            foreach (PageStackButton button in new[] { m_backButton, m_forwardButton })
            {
                button.GlyphSize = m_progressionButtonFontSize;
                button.Padding = m_progressionButtonPadding;
                button.CornerRadius = m_progressionButtonCornerRadius;
                button.IsGhost = m_progressionButtonIsGhost;
                button.PropagatedAccentColor = m_progressionButtonPropagatedAccentColor;
            }

            this.QueueResize();
        }

        // The rest look colors go on only when their key is set: an AJutButton counts a slot holding a color as set by hand, and a slot
        //  set by hand keeps the theme and the accent off it, so an unset key leaves the slot null, which hands it back to them. A
        //  color is a plain value, so this runs again whenever the colors in effect change.
        private void ApplyProgressionButtonColors ()
        {
            foreach (PageStackButton button in new[] { m_backButton, m_forwardButton })
            {
                button.NormalBackground = _ColorFor(m_progressionButtonBackgroundColorKey);
                button.NormalForeground = _ColorFor(m_progressionButtonForegroundColorKey);
                button.NormalBorder = _ColorFor(m_progressionButtonBorderColorKey);
            }

            ColorArgb? _ColorFor (string key) => String.IsNullOrEmpty(key) ? null : ThemedColors.Get(key);
        }

        private AJutButton.ButtonPadding MakeDefaultPadding (double gap, bool isGapOnBothSides)
        {
            double farGap = isGapOnBothSides ? gap : 0.0;
            return this.IsHorizontal ? new AJutButton.ButtonPadding(0.0, gap, 0.0, farGap) : new AJutButton.ButtonPadding(gap, 0.0, farGap, 0.0);
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>The room the dots and the page count take: along the stack all together, and each on its own. One that isn't shown is zero.</summary>
        private readonly record struct StripSize (double Length, double DotsLength, double CountLength, double CountThickness);
    }
}
