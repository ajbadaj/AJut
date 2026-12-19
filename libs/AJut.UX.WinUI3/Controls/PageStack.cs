namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Diagnostics;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Markup;
    using Microsoft.UI.Xaml.Media;
    using Windows.Foundation;
    using Windows.System;
    using Windows.UI;
    using DPUtils = AJut.UX.DPUtils<PageStack>;

    // ===========[ PageStack ]==================================================
    // BumpStack's sibling for paging: one child (a page) shows at a time, with a page button at each end and, optionally,
    // a strip of dots. A click on a page button or a dot runs an animated transition to that page; the buttons are plain
    // single click buttons, not repeat buttons. The neighbor pages sit just past the shown one, faded and mostly clipped
    // away, so a sliver of each shows past its page button as a hint that there is more. Which page shows, where each page
    // sits, how faded it is, how a transition eases, and which dots the strip shows are AJut.UX's PageStackRules and
    // PageStackDotRange, which WPF's and AppKit's PageStacks follow too.
    //
    // The page buttons (the progression buttons) are AJutButtons, so they take its look, ghosting and accent. They run along
    // their side of the stack up to ProgressionButtonMaxLength, centered on the pages, or the stack's full length past the
    // dot strip when it is zero, and sit ProgressionButtonEdgeMargin off the edge they are against.
    // ApplyProgressionButtonPlacement says why that is code. Each shows its arrow glyph unless it is given content of its
    // own (BackButtonContent, ForwardButtonContent, each with a template), and the pages are inset by the longer of the two.
    // The first and last pages slide to sit ProgressionButtonContentMargin past their button (PageStackRules.EndPageShift).
    //
    // Each child goes in a page host the stack owns (a ContentControl), so the stack can move, fade and disable a page
    // without writing to the consumer's own element. The hosts are stacked in one grid cell, so the stack sizes across
    // itself to its largest page, and each is moved along the stack by a render transform. A page that is not the shown
    // one is disabled and takes no hits, so its peek can't be clicked or tabbed into.
    //
    // A transition runs on CompositionTarget.Rendering, rather than a storyboard, so all three stacks step through the
    // same shared position math. The stack subscribes only while a transition runs, and unsubscribes when it lands or the
    // stack unloads: Rendering is static, so a subscription left behind would pin the stack.
    //
    // The dot strip slides with the pages: a pick turns its dot current at once, and the strip then shifts by however many
    // dots the pick was away, on the same clock and easing as the page transition, so the current dot settles back where
    // the range puts it. While it slides the strip holds the dots of both ranges, so the ones leaving slide out of view
    // rather than vanish. Each dot stays with its page through a slide, so only a dot whose kind changes animates its
    // size. A jump too far for the two strips to share a dot takes its new place at once.
    //
    // Template parts:
    //   PART_PagesClip     - the area the pages and page buttons share, clipped to its bounds
    //   PART_PageViewport  - the shown page's area, inset from both ends; holds the page hosts
    //   PART_BackButton    - left/top progression button (an AJutButton)
    //   PART_ForwardButton - right/bottom progression button (an AJutButton)
    //   PART_DotsHost      - the dot strip, padded by DotStripPadding
    //   PART_DotsClip      - a canvas sized and clipped to the strip's dots
    //   PART_DotsPanel     - holds the dots, and slides along the canvas
    //   PART_PageCount     - the page count ("3 of 7"), after the dots, in five slots: PART_PageCountLeadingWords,
    //                        PART_PageCountFirstCount, PART_PageCountMiddleWords, PART_PageCountSecondCount and
    //                        PART_PageCountTrailingWords (TextBlocks), so the format's words can draw apart from the counts
    /// <summary>
    /// Shows one of its children at a time as a page, with a page button at each end and an optional dot strip, and runs an
    /// animated transition to whichever page is picked. The neighbor pages peek in, faded, past the page buttons.
    /// </summary>
    [ContentProperty(Name = nameof(Children))]
    [TemplatePart(Name = nameof(PART_PagesClip), Type = typeof(Grid))]
    [TemplatePart(Name = nameof(PART_PageViewport), Type = typeof(Grid))]
    [TemplatePart(Name = nameof(PART_BackButton), Type = typeof(AJutButton))]
    [TemplatePart(Name = nameof(PART_ForwardButton), Type = typeof(AJutButton))]
    [TemplatePart(Name = nameof(PART_DotsHost), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_DotsClip), Type = typeof(Canvas))]
    [TemplatePart(Name = nameof(PART_DotsPanel), Type = typeof(StackPanel))]
    [TemplatePart(Name = nameof(PART_PageCount), Type = typeof(StackPanel))]
    [TemplatePart(Name = nameof(PART_PageCountLeadingWords), Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_PageCountFirstCount), Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_PageCountMiddleWords), Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_PageCountSecondCount), Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_PageCountTrailingWords), Type = typeof(TextBlock))]
    [TemplateVisualState(GroupName = "OrientationStates", Name = kOrientationStateHorizontal)]
    [TemplateVisualState(GroupName = "OrientationStates", Name = kOrientationStateVertical)]
    [TemplateVisualState(GroupName = "BackButtonContentStates", Name = kBackGlyphState)]
    [TemplateVisualState(GroupName = "BackButtonContentStates", Name = kBackContentState)]
    [TemplateVisualState(GroupName = "ForwardButtonContentStates", Name = kForwardGlyphState)]
    [TemplateVisualState(GroupName = "ForwardButtonContentStates", Name = kForwardContentState)]
    public class PageStack : Control
    {
        private const string kOrientationStateHorizontal = "Horizontal";
        private const string kOrientationStateVertical = "Vertical";
        private const string kBackGlyphState = "BackGlyphShown";
        private const string kBackContentState = "BackContentShown";
        private const string kForwardGlyphState = "ForwardGlyphShown";
        private const string kForwardContentState = "ForwardContentShown";
        private const double kFallbackButtonLength = 24.0;
        private const double kDefaultDotStripGap = 4.0;
        private const double kDefaultPageGap = 5.0;
        private const double kFallbackDotPadding = 3.0;

        private readonly List<ContentControl> m_pageHosts = new List<ContentControl>();
        private readonly List<PageStackDot> m_dots = new List<PageStackDot>();
        private bool m_isHorizontal = true;
        private bool m_isAdjustingSelection;
        private double m_position;
        private double m_transitionFrom;
        private double m_transitionTo;
        private long m_transitionStartTimestamp;
        private bool m_isTransitioning;
        private int m_dotSpanFirstPage;
        private double m_dotCellLength;
        private double m_dotScroll;
        private double m_dotScrollFrom;
        private int m_dotScrollTo;
        private bool m_isDotSliding;

        // ===========[ Setup/Construction/Teardown ]===========================
        public PageStack ()
        {
            this.DefaultStyleKey = typeof(PageStack);
            this.Children = new ObservableCollection<UIElement>();
            this.Children.CollectionChanged += this.OnChildrenChanged;
            this.Unloaded += this.OnUnloaded;
        }

        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            // 1. Unwire the old parts, and take the page hosts and dots out of them, since an element can only have one parent
            if (this.PART_PagesClip != null)
            {
                this.PART_PagesClip.SizeChanged -= this.OnPagesClipSizeChanged;
            }

            if (this.PART_PageViewport != null)
            {
                this.PART_PageViewport.SizeChanged -= this.OnPageViewportSizeChanged;
                this.PART_PageViewport.Children.Clear();
            }

            if (this.PART_BackButton != null)
            {
                this.PART_BackButton.Click -= this.OnBackClick;
                this.PART_BackButton.SizeChanged -= this.OnPageButtonSizeChanged;
            }

            if (this.PART_ForwardButton != null)
            {
                this.PART_ForwardButton.Click -= this.OnForwardClick;
                this.PART_ForwardButton.SizeChanged -= this.OnPageButtonSizeChanged;
            }

            this.PART_DotsPanel?.Children.Clear();

            // 2. Acquire the new parts
            this.PART_PagesClip = this.GetTemplateChild(nameof(PART_PagesClip)) as Grid;
            this.PART_PageViewport = this.GetTemplateChild(nameof(PART_PageViewport)) as Grid;
            this.PART_BackButton = this.GetTemplateChild(nameof(PART_BackButton)) as Button;
            this.PART_ForwardButton = this.GetTemplateChild(nameof(PART_ForwardButton)) as Button;
            this.PART_DotsHost = this.GetTemplateChild(nameof(PART_DotsHost)) as Border;
            this.PART_DotsClip = this.GetTemplateChild(nameof(PART_DotsClip)) as Canvas;
            this.PART_DotsPanel = this.GetTemplateChild(nameof(PART_DotsPanel)) as StackPanel;
            this.PART_PageCount = this.GetTemplateChild(nameof(PART_PageCount)) as StackPanel;
            this.PART_PageCountLeadingWords = this.GetTemplateChild(nameof(PART_PageCountLeadingWords)) as TextBlock;
            this.PART_PageCountFirstCount = this.GetTemplateChild(nameof(PART_PageCountFirstCount)) as TextBlock;
            this.PART_PageCountMiddleWords = this.GetTemplateChild(nameof(PART_PageCountMiddleWords)) as TextBlock;
            this.PART_PageCountSecondCount = this.GetTemplateChild(nameof(PART_PageCountSecondCount)) as TextBlock;
            this.PART_PageCountTrailingWords = this.GetTemplateChild(nameof(PART_PageCountTrailingWords)) as TextBlock;

            // 3. Wire them, and put the page hosts and dots back in
            if (this.PART_PagesClip != null)
            {
                this.PART_PagesClip.SizeChanged += this.OnPagesClipSizeChanged;
            }

            if (this.PART_PageViewport != null)
            {
                this.PART_PageViewport.SizeChanged += this.OnPageViewportSizeChanged;
                foreach (ContentControl host in m_pageHosts)
                {
                    this.PART_PageViewport.Children.Add(host);
                }
            }

            if (this.PART_BackButton != null)
            {
                this.PART_BackButton.Click += this.OnBackClick;
                this.PART_BackButton.SizeChanged += this.OnPageButtonSizeChanged;
            }

            if (this.PART_ForwardButton != null)
            {
                this.PART_ForwardButton.Click += this.OnForwardClick;
                this.PART_ForwardButton.SizeChanged += this.OnPageButtonSizeChanged;
            }

            if (this.PART_DotsPanel != null)
            {
                foreach (PageStackDot dot in m_dots)
                {
                    this.PART_DotsPanel.Children.Add(dot);
                }
            }

            this.ApplyOrientation(useTransitions: false);
            this.ApplyButtonContentStates();
            this.ApplyProgressionButtonBrushes();
            this.JumpTo(this.EffectiveSelectedIndex);
            this.RefreshPageGeometry();
            this.RefreshButtonsAndDots();
        }

        // ===========[ Events ]================================================
        private void OnChildrenChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            int oldPageCount = m_pageHosts.Count;
            int selectedIndex = this.SelectedIndex;
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add:
                    for (int i = 0; i < e.NewItems.Count; ++i)
                    {
                        this.InsertPageHost(e.NewStartingIndex + i, (UIElement)e.NewItems[i]);
                    }

                    selectedIndex = PageStackRules.SelectedIndexAfterInsert(selectedIndex, oldPageCount, e.NewStartingIndex, e.NewItems.Count);
                    break;

                case NotifyCollectionChangedAction.Remove:
                    for (int i = 0; i < e.OldItems.Count; ++i)
                    {
                        this.RemovePageHostAt(e.OldStartingIndex);
                    }

                    selectedIndex = PageStackRules.SelectedIndexAfterRemoval(selectedIndex, oldPageCount, e.OldStartingIndex, e.OldItems.Count);
                    break;

                case NotifyCollectionChangedAction.Replace:
                    for (int i = 0; i < e.NewItems.Count; ++i)
                    {
                        m_pageHosts[e.NewStartingIndex + i].Content = e.NewItems[i];
                    }

                    break;

                default:
                    this.SyncPageHosts();
                    break;
            }

            // A page added or removed moves the shown page at once: only a pick runs a transition
            if (selectedIndex != this.SelectedIndex)
            {
                m_isAdjustingSelection = true;
                try
                {
                    this.SelectedIndex = selectedIndex;
                }
                finally
                {
                    m_isAdjustingSelection = false;
                }
            }

            this.JumpTo(this.EffectiveSelectedIndex);
            this.RefreshPageGeometry();
            this.RefreshButtonsAndDots();
        }

        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            // Lands any running transition, which lets go of CompositionTarget.Rendering
            if (m_isTransitioning)
            {
                this.JumpTo((int)m_transitionTo);
            }
        }

        private void OnPagesClipSizeChanged (object sender, SizeChangedEventArgs e)
        {
            // WinUI3 has no ClipToBounds, and the neighbor pages are moved past the area by render transforms, which layout
            //  never clips, so the area is clipped to its own bounds here
            this.PART_PagesClip.Clip = new RectangleGeometry { Rect = new Rect(0.0, 0.0, e.NewSize.Width, e.NewSize.Height) };
        }

        private void OnPageViewportSizeChanged (object sender, SizeChangedEventArgs e) => this.RefreshPageLayout();

        // Custom button content can change size after it is set (an image loading, text changing), and the pages' inset
        //  follows the buttons' length along the stack. Only that length matters: the length across follows the stack.
        private void OnPageButtonSizeChanged (object sender, SizeChangedEventArgs e)
        {
            bool didLengthChange = m_isHorizontal
                ? (e.NewSize.Width != e.PreviousSize.Width)
                : (e.NewSize.Height != e.PreviousSize.Height);
            if (didLengthChange)
            {
                this.RefreshPageGeometry();
            }
        }

        private void OnBackClick (object sender, RoutedEventArgs e) => this.GoTo(this.EffectiveSelectedIndex - 1);
        private void OnForwardClick (object sender, RoutedEventArgs e) => this.GoTo(this.EffectiveSelectedIndex + 1);

        private void OnDotClick (object sender, RoutedEventArgs e)
        {
            if (sender is PageStackDot dot)
            {
                this.GoTo(dot.PageIndex);
            }
        }

        private void OnRendering (object sender, object e)
        {
            TimeSpan elapsed = Stopwatch.GetElapsedTime(m_transitionStartTimestamp);
            m_position = PageStackRules.TransitionPosition(m_transitionFrom, m_transitionTo, elapsed, this.TransitionDuration);
            if (m_isDotSliding)
            {
                m_dotScroll = PageStackRules.TransitionPosition(m_dotScrollFrom, m_dotScrollTo, elapsed, this.TransitionDuration);
                this.ApplyDotScroll();
            }

            if (PageStackRules.IsTransitionDone(elapsed, this.TransitionDuration))
            {
                this.StopTransition();
                this.LandDotSlide();
            }

            this.RefreshPageLayout();
        }

        protected override void OnKeyDown (KeyRoutedEventArgs e)
        {
            base.OnKeyDown(e);

            // Only with the stack itself focused: arrow keys inside a page belong to that page
            if (e.Handled || !ReferenceEquals(e.OriginalSource, this))
            {
                return;
            }

            int target;
            switch (e.Key)
            {
                case VirtualKey.Left when m_isHorizontal:
                case VirtualKey.Up when !m_isHorizontal:
                    target = this.EffectiveSelectedIndex - 1;
                    break;

                case VirtualKey.Right when m_isHorizontal:
                case VirtualKey.Down when !m_isHorizontal:
                    target = this.EffectiveSelectedIndex + 1;
                    break;

                case VirtualKey.Home:
                    target = 0;
                    break;

                case VirtualKey.End:
                    target = this.Children.Count - 1;
                    break;

                default:
                    return;
            }

            e.Handled = this.GoTo(target);
        }

        // ===========[ Dependency Properties ]=================================
        public static readonly DependencyProperty OrientationProperty = DPUtils.Register(_ => _.Orientation, Orientation.Horizontal, (d, e) => d.OnOrientationChanged());
        /// <summary>Which way the pages run: Horizontal (the default) or Vertical</summary>
        public Orientation Orientation
        {
            get => (Orientation)this.GetValue(OrientationProperty);
            set => this.SetValue(OrientationProperty, value);
        }

        public static readonly DependencyProperty SelectedIndexProperty = DPUtils.Register(_ => _.SelectedIndex, 0, (d, e) => d.OnSelectedIndexChanged());
        /// <summary>
        /// The index of the page shown. An index past either end shows the page at that end, and is kept as given, so one
        /// set before the pages are added still lands once they are. Setting it runs a transition to that page.
        /// </summary>
        public int SelectedIndex
        {
            get => (int)this.GetValue(SelectedIndexProperty);
            set => this.SetValue(SelectedIndexProperty, value);
        }

        private void OnSelectedIndexChanged ()
        {
            if (m_isAdjustingSelection)
            {
                return;
            }

            this.BeginTransitionTo(this.EffectiveSelectedIndex);
            this.RefreshButtonsAndDots(slideDots: m_isTransitioning);
        }

        public static readonly DependencyProperty ShowDotsProperty = DPUtils.Register(_ => _.ShowDots, false, (d, e) => d.OnDotStripContentChanged());
        /// <summary>Whether a strip of dots shows under the pages (beside them when vertical), one per page in the dot range</summary>
        public bool ShowDots
        {
            get => (bool)this.GetValue(ShowDotsProperty);
            set => this.SetValue(ShowDotsProperty, value);
        }

        public static readonly DependencyProperty DotReachProperty = DPUtils.Register(_ => _.DotReach, 5, (d, e) => d.RefreshButtonsAndDots());
        /// <summary>
        /// How many dots show behind and ahead of the current page's dot: 5 shows 11 dots, plus a smaller, faded dot at
        /// each end while there are more pages past them. Clicking one of those goes to the page just past the range.
        /// </summary>
        public int DotReach
        {
            get => (int)this.GetValue(DotReachProperty);
            set => this.SetValue(DotReachProperty, value);
        }

        public static readonly DependencyProperty TransitionDurationProperty = DPUtils.Register(_ => _.TransitionDuration, TimeSpan.FromMilliseconds(600));
        /// <summary>How long a transition from one page to another takes, eased out; zero jumps straight there</summary>
        public TimeSpan TransitionDuration
        {
            get => (TimeSpan)this.GetValue(TransitionDurationProperty);
            set => this.SetValue(TransitionDurationProperty, value);
        }

        public static readonly DependencyProperty PageSpacingProperty = DPUtils.Register(_ => _.PageSpacing, 8.0, (d, e) => d.RefreshPageGeometry());
        /// <summary>The gap between one page and the next</summary>
        public double PageSpacing
        {
            get => (double)this.GetValue(PageSpacingProperty);
            set => this.SetValue(PageSpacingProperty, value);
        }

        public static readonly DependencyProperty PagePeekProperty = DPUtils.Register(_ => _.PagePeek, 16.0, (d, e) => d.RefreshPageGeometry());
        /// <summary>How much of each neighbor page shows past its page button, as a hint that there is more</summary>
        public double PagePeek
        {
            get => (double)this.GetValue(PagePeekProperty);
            set => this.SetValue(PagePeekProperty, value);
        }

        public static readonly DependencyProperty InactivePageOpacityProperty = DPUtils.Register(_ => _.InactivePageOpacity, 0.25, (d, e) => d.RefreshPageLayout());
        /// <summary>How opaque the pages that are not shown draw, so their peeks read as hints rather than content</summary>
        public double InactivePageOpacity
        {
            get => (double)this.GetValue(InactivePageOpacityProperty);
            set => this.SetValue(InactivePageOpacityProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonBackgroundProperty = DPUtils.Register(_ => _.ProgressionButtonBackground, (d, e) => d.ApplyProgressionButtonBrushes());
        /// <summary>
        /// The progression buttons' background at rest. Left unset, it is the AJutButton look (or the accent's, with
        /// ProgressionButtonPropagatedAccentColor set). The buttons sit over the neighbor pages' peeks, so a see-through
        /// background shows the peek through them.
        /// </summary>
        public Brush ProgressionButtonBackground
        {
            get => (Brush)this.GetValue(ProgressionButtonBackgroundProperty);
            set => this.SetValue(ProgressionButtonBackgroundProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonForegroundProperty = DPUtils.Register(_ => _.ProgressionButtonForeground, (d, e) => d.ApplyProgressionButtonBrushes());
        /// <summary>The progression buttons' glyph and text at rest. Left unset, it is the AJutButton look (or the accent's).</summary>
        public Brush ProgressionButtonForeground
        {
            get => (Brush)this.GetValue(ProgressionButtonForegroundProperty);
            set => this.SetValue(ProgressionButtonForegroundProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonBorderBrushProperty = DPUtils.Register(_ => _.ProgressionButtonBorderBrush, (d, e) => d.ApplyProgressionButtonBrushes());
        /// <summary>The progression buttons' border at rest. Left unset, it is the AJutButton look (or the accent's).</summary>
        public Brush ProgressionButtonBorderBrush
        {
            get => (Brush)this.GetValue(ProgressionButtonBorderBrushProperty);
            set => this.SetValue(ProgressionButtonBorderBrushProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonIsGhostProperty = DPUtils.Register(_ => _.ProgressionButtonIsGhost, true);
        /// <summary>
        /// When true (the default), the progression buttons draw no background or border at rest, as an AJutButton's
        /// IsGhost does, so the neighbor pages' peeks show through them until they are pointed at
        /// </summary>
        public bool ProgressionButtonIsGhost
        {
            get => (bool)this.GetValue(ProgressionButtonIsGhostProperty);
            set => this.SetValue(ProgressionButtonIsGhostProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonPropagatedAccentColorProperty = DPUtils.Register(_ => _.ProgressionButtonPropagatedAccentColor);
        /// <summary>
        /// An optional accent the progression buttons take every state's colors from, as an AJutButton's
        /// PropagatedAccentColor does. Left at its default, a color with no alpha, there is none.
        /// </summary>
        public Color ProgressionButtonPropagatedAccentColor
        {
            get => (Color)this.GetValue(ProgressionButtonPropagatedAccentColorProperty);
            set => this.SetValue(ProgressionButtonPropagatedAccentColorProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonFontSizeProperty = DPUtils.Register(_ => _.ProgressionButtonFontSize, 12.0, (d, e) => d.RefreshPageGeometry());
        /// <summary>The size of the progression buttons' arrow glyphs</summary>
        public double ProgressionButtonFontSize
        {
            get => (double)this.GetValue(ProgressionButtonFontSizeProperty);
            set => this.SetValue(ProgressionButtonFontSizeProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonPaddingProperty = DPUtils.Register(_ => _.ProgressionButtonPadding, new Thickness(9, 7, 9, 7), (d, e) => d.RefreshPageGeometry());
        /// <summary>The space inside each progression button, around its glyph or content</summary>
        public Thickness ProgressionButtonPadding
        {
            get => (Thickness)this.GetValue(ProgressionButtonPaddingProperty);
            set => this.SetValue(ProgressionButtonPaddingProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonMaxLengthProperty = DPUtils.Register(_ => _.ProgressionButtonMaxLength, 90.0, (d, e) => d.RefreshPageGeometry());
        /// <summary>
        /// How far each progression button may run along the side it sits on: up and down when horizontal, side to side
        /// when vertical. A capped button centers on the pages. Zero (or NaN) runs it the stack's full length, past the dot
        /// strip.
        /// </summary>
        public double ProgressionButtonMaxLength
        {
            get => (double)this.GetValue(ProgressionButtonMaxLengthProperty);
            set => this.SetValue(ProgressionButtonMaxLengthProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonEdgeMarginProperty = DPUtils.Register(_ => _.ProgressionButtonEdgeMargin, 3.0, (d, e) => d.RefreshPageGeometry());
        /// <summary>
        /// The space between each progression button and the edge of the stack it sits against: the left and right ends
        /// when horizontal, the top and bottom when vertical. The pages are inset by it too, so the peeks keep their size.
        /// </summary>
        public double ProgressionButtonEdgeMargin
        {
            get => (double)this.GetValue(ProgressionButtonEdgeMarginProperty);
            set => this.SetValue(ProgressionButtonEdgeMarginProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonContentMarginProperty = DPUtils.Register(_ => _.ProgressionButtonContentMargin, 3.0, (d, e) => d.RefreshPageLayout());
        /// <summary>
        /// How far the first page sits past the back progression button, and the last page past the forward one. A page
        /// in the middle leaves room for its neighbors' peeks (PagePeek and PageSpacing) on both sides; an end page has no
        /// neighbor on its far side, so the pages slide to bring it this close, and the neighbor on the other side peeks
        /// in wider by as much. Moving off an end page eases the slide out with the transition.
        /// </summary>
        public double ProgressionButtonContentMargin
        {
            get => (double)this.GetValue(ProgressionButtonContentMarginProperty);
            set => this.SetValue(ProgressionButtonContentMarginProperty, value);
        }

        public static readonly DependencyProperty ProgressionButtonCornerRadiusProperty = DPUtils.Register(_ => _.ProgressionButtonCornerRadius);
        /// <summary>The corner radius of each progression button</summary>
        public CornerRadius ProgressionButtonCornerRadius
        {
            get => (CornerRadius)this.GetValue(ProgressionButtonCornerRadiusProperty);
            set => this.SetValue(ProgressionButtonCornerRadiusProperty, value);
        }

        public static readonly DependencyProperty BackButtonContentProperty = DPUtils.Register(_ => _.BackButtonContent, (d, e) => d.OnButtonContentChanged());
        /// <summary>
        /// What the back progression button shows, through BackButtonContentTemplate if there is one. With none, it is the back
        /// arrow glyph.
        /// </summary>
        public object BackButtonContent
        {
            get => this.GetValue(BackButtonContentProperty);
            set => this.SetValue(BackButtonContentProperty, value);
        }

        public static readonly DependencyProperty BackButtonContentTemplateProperty = DPUtils.Register(_ => _.BackButtonContentTemplate, (d, e) => d.RefreshPageGeometry());
        /// <summary>The template BackButtonContent shows through</summary>
        public DataTemplate BackButtonContentTemplate
        {
            get => (DataTemplate)this.GetValue(BackButtonContentTemplateProperty);
            set => this.SetValue(BackButtonContentTemplateProperty, value);
        }

        public static readonly DependencyProperty ForwardButtonContentProperty = DPUtils.Register(_ => _.ForwardButtonContent, (d, e) => d.OnButtonContentChanged());
        /// <summary>
        /// What the forward progression button shows, through ForwardButtonContentTemplate if there is one. With none, it is the
        /// forward arrow glyph.
        /// </summary>
        public object ForwardButtonContent
        {
            get => this.GetValue(ForwardButtonContentProperty);
            set => this.SetValue(ForwardButtonContentProperty, value);
        }

        public static readonly DependencyProperty ForwardButtonContentTemplateProperty = DPUtils.Register(_ => _.ForwardButtonContentTemplate, (d, e) => d.RefreshPageGeometry());
        /// <summary>The template ForwardButtonContent shows through</summary>
        public DataTemplate ForwardButtonContentTemplate
        {
            get => (DataTemplate)this.GetValue(ForwardButtonContentTemplateProperty);
            set => this.SetValue(ForwardButtonContentTemplateProperty, value);
        }

        // A progression button's content sets its length along the stack, so the pages' inset follows it
        private void OnButtonContentChanged ()
        {
            this.ApplyButtonContentStates();
            this.RefreshPageGeometry();
        }

        public static readonly DependencyProperty DotBrushProperty = DPUtils.Register(_ => _.DotBrush, (d, e) => d.RefreshButtonsAndDots());
        /// <summary>The fill of every dot but the current page's, and the page count's text</summary>
        public Brush DotBrush
        {
            get => (Brush)this.GetValue(DotBrushProperty);
            set => this.SetValue(DotBrushProperty, value);
        }

        public static readonly DependencyProperty CurrentDotBrushProperty = DPUtils.Register(_ => _.CurrentDotBrush, (d, e) => d.RefreshButtonsAndDots());
        /// <summary>The fill of the current page's dot</summary>
        public Brush CurrentDotBrush
        {
            get => (Brush)this.GetValue(CurrentDotBrushProperty);
            set => this.SetValue(CurrentDotBrushProperty, value);
        }

        public static readonly DependencyProperty DotSizeProperty = DPUtils.Register(_ => _.DotSize, 8.0, (d, e) => d.RefreshButtonsAndDots());
        /// <summary>The diameter of a full size dot; the edge dots draw smaller</summary>
        public double DotSize
        {
            get => (double)this.GetValue(DotSizeProperty);
            set => this.SetValue(DotSizeProperty, value);
        }

        public static readonly DependencyProperty DotStripPaddingProperty = DPUtils.Register(_ => _.DotStripPadding, new Thickness(double.NaN), (d, e) => d.RefreshButtonsAndDots());
        /// <summary>
        /// The space around the dot strip. Left unset, it is 4 on the side facing the pages: the top when horizontal, the
        /// left when vertical. When vertical with no dots, the right gets 4 as well, so the page count stays off the edge.
        /// </summary>
        public Thickness DotStripPadding
        {
            get => (Thickness)this.GetValue(DotStripPaddingProperty);
            set => this.SetValue(DotStripPaddingProperty, value);
        }

        public static readonly DependencyProperty ShowPageCountProperty = DPUtils.Register(_ => _.ShowPageCount, false, (d, e) => d.OnDotStripContentChanged());
        /// <summary>Whether the page count ("3 of 7") shows after the dots, or on its own where the dots would be when they are off</summary>
        public bool ShowPageCount
        {
            get => (bool)this.GetValue(ShowPageCountProperty);
            set => this.SetValue(ShowPageCountProperty, value);
        }

        // Whether the strip shows decides the pages' default padding on its side too
        private void OnDotStripContentChanged ()
        {
            this.RefreshButtonsAndDots();
            this.RefreshPageGeometry();
        }

        public static readonly DependencyProperty PageCountFormatProperty = DPUtils.Register(_ => _.PageCountFormat, PageStackRules.kDefaultPageCountFormat, (d, e) => d.RefreshButtonsAndDots());
        /// <summary>
        /// The page count's text, with {0} for the shown page's number from one and {1} for the page count: "{0} of {1}"
        /// by default. The format's own words draw smaller and fainter than the counts, and when vertical, each word goes
        /// on a line of its own.
        /// </summary>
        public string PageCountFormat
        {
            get => (string)this.GetValue(PageCountFormatProperty);
            set => this.SetValue(PageCountFormatProperty, value);
        }

        public static readonly DependencyProperty PagePaddingProperty = DPUtils.Register(_ => _.PagePadding, new Thickness(double.NaN), (d, e) => d.RefreshPageGeometry());
        /// <summary>
        /// The space around the pages, inside the page buttons. Left unset, it is 5 on the side the pages would otherwise
        /// crowd: the top when horizontal, the left when vertical. When neither the dots nor the page count shows, the
        /// bottom (or right) gets 5 as well, since no strip sits there.
        /// </summary>
        public Thickness PagePadding
        {
            get => (Thickness)this.GetValue(PagePaddingProperty);
            set => this.SetValue(PagePaddingProperty, value);
        }

        // ===========[ Properties ]============================================
        /// <summary>The pages, in order. In XAML, nest them directly inside the PageStack.</summary>
        public ObservableCollection<UIElement> Children { get; }

        private Grid PART_PagesClip { get; set; }
        private Grid PART_PageViewport { get; set; }
        private Button PART_BackButton { get; set; }
        private Button PART_ForwardButton { get; set; }
        private Border PART_DotsHost { get; set; }
        private Canvas PART_DotsClip { get; set; }
        private StackPanel PART_DotsPanel { get; set; }
        private StackPanel PART_PageCount { get; set; }
        private TextBlock PART_PageCountLeadingWords { get; set; }
        private TextBlock PART_PageCountFirstCount { get; set; }
        private TextBlock PART_PageCountMiddleWords { get; set; }
        private TextBlock PART_PageCountSecondCount { get; set; }
        private TextBlock PART_PageCountTrailingWords { get; set; }

        private int EffectiveSelectedIndex => PageStackRules.EffectiveSelectedIndex(this.SelectedIndex, this.Children.Count);

        // ===========[ Helper Methods ]========================================
        // Picks a page as a person does, through a page button, a dot or a key: false when there is no such page, or the
        //  stack already shows it
        private bool GoTo (int pageIndex)
        {
            if ((pageIndex < 0) || (pageIndex >= this.Children.Count) || (pageIndex == this.EffectiveSelectedIndex))
            {
                return false;
            }

            this.SelectedIndex = pageIndex;
            return true;
        }

        private void OnOrientationChanged ()
        {
            this.ApplyOrientation(useTransitions: false);
            this.RefreshPageGeometry();
            this.RefreshButtonsAndDots();
        }

        private void ApplyOrientation (bool useTransitions)
        {
            m_isHorizontal = this.Orientation == Orientation.Horizontal;
            VisualStateManager.GoToState(this, m_isHorizontal ? kOrientationStateHorizontal : kOrientationStateVertical, useTransitions);
        }

        private void InsertPageHost (int index, UIElement page)
        {
            // The host fills the page area, and its page fills the host
            var host = new ContentControl
            {
                Content = page,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                IsTabStop = false,
                RenderTransform = new TranslateTransform(),
            };

            m_pageHosts.Insert(index, host);
            this.PART_PageViewport?.Children.Insert(index, host);
        }

        private void RemovePageHostAt (int index)
        {
            ContentControl host = m_pageHosts[index];
            m_pageHosts.RemoveAt(index);
            this.PART_PageViewport?.Children.Remove(host);

            // Lets go of the page, so it can go into another parent
            host.Content = null;
        }

        private void SyncPageHosts ()
        {
            while (m_pageHosts.Count > 0)
            {
                this.RemovePageHostAt(m_pageHosts.Count - 1);
            }

            for (int i = 0; i < this.Children.Count; ++i)
            {
                this.InsertPageHost(i, this.Children[i]);
            }
        }

        private void BeginTransitionTo (int pageIndex)
        {
            if ((pageIndex < 0) || !this.IsLoaded || (this.PART_PageViewport == null) || (this.TransitionDuration <= TimeSpan.Zero))
            {
                this.JumpTo(pageIndex);
                return;
            }

            // Started from wherever the stack is now, so a pick during a transition carries on from mid way
            m_transitionFrom = m_position;
            m_transitionTo = pageIndex;
            m_transitionStartTimestamp = Stopwatch.GetTimestamp();
            if (!m_isTransitioning)
            {
                m_isTransitioning = true;
                CompositionTarget.Rendering -= this.OnRendering;
                CompositionTarget.Rendering += this.OnRendering;
            }
        }

        private void JumpTo (int pageIndex)
        {
            this.StopTransition();
            this.LandDotSlide();
            m_position = Math.Max(0, pageIndex);
            this.RefreshPageLayout();
        }

        private void StopTransition ()
        {
            if (m_isTransitioning)
            {
                CompositionTarget.Rendering -= this.OnRendering;
                m_isTransitioning = false;
            }
        }

        // Shows the page buttons while there is another page, and insets the page area from both ends by a button, the
        //  peek and the gap, so a sliver of each neighbor shows past its button
        private void RefreshPageGeometry ()
        {
            if ((this.PART_PageViewport == null) || (this.PART_BackButton == null) || (this.PART_ForwardButton == null))
            {
                return;
            }

            bool areButtonsShown = PageStackRules.ArePageButtonsShown(this.Children.Count);
            Visibility visibility = areButtonsShown ? Visibility.Visible : Visibility.Collapsed;
            if (this.PART_BackButton.Visibility != visibility)
            {
                this.PART_BackButton.Visibility = visibility;
                this.PART_ForwardButton.Visibility = visibility;
            }

            this.ApplyProgressionButtonPlacement(this.PART_BackButton, isBack: true);
            this.ApplyProgressionButtonPlacement(this.PART_ForwardButton, isBack: false);

            double clearance = PageStackRules.PageClearance(
                areButtonsShown,
                this.MeasureButtonLength(),
                this.PagePeek,
                this.PageSpacing,
                this.ProgressionButtonEdgeMargin
            );
            bool isDotStripShown = PageStackRules.IsDotStripShown(this.ShowDots, this.ShowPageCount, this.Children.Count);
            Thickness padding = EffectivePadding(
                this.PagePadding,
                m_isHorizontal,
                kDefaultPageGap,
                isGapOnBothSides: !isDotStripShown
            );
            Thickness margin = m_isHorizontal
                ? new Thickness(clearance + padding.Left, padding.Top, clearance + padding.Right, padding.Bottom)
                : new Thickness(padding.Left, clearance + padding.Top, padding.Right, clearance + padding.Bottom);
            if (!this.PART_PageViewport.Margin.Equals(margin))
            {
                this.PART_PageViewport.Margin = margin;
            }

            this.RefreshPageLayout();
        }

        // Moves and fades each page for where the stack is now, mid transition or not
        private void RefreshPageLayout ()
        {
            if (this.PART_PageViewport == null)
            {
                return;
            }

            double pageLength = m_isHorizontal ? this.PART_PageViewport.ActualWidth : this.PART_PageViewport.ActualHeight;
            int shownPage = this.EffectiveSelectedIndex;

            // An end page has no neighbor on its far side to leave a peek for, so every page slides to put it
            //  ProgressionButtonContentMargin past that side's button
            double endShift = PageStackRules.EndPageShift(
                m_position,
                m_pageHosts.Count,
                this.PagePeek,
                this.PageSpacing,
                this.ProgressionButtonContentMargin
            );
            for (int i = 0; i < m_pageHosts.Count; ++i)
            {
                ContentControl host = m_pageHosts[i];
                double offset = PageStackRules.PageOffset(i, m_position, pageLength, this.PageSpacing) + endShift;
                var transform = (TranslateTransform)host.RenderTransform;
                transform.X = m_isHorizontal ? offset : 0.0;
                transform.Y = m_isHorizontal ? 0.0 : offset;
                host.Opacity = PageStackRules.PageOpacity(i, m_position, this.InactivePageOpacity);

                bool isShown = i == shownPage;
                if (host.IsEnabled != isShown)
                {
                    host.IsEnabled = isShown;
                    host.IsHitTestVisible = isShown;
                }
            }
        }

        // Enables the page buttons for the shown page, and matches the dot strip to it. With slideDots, the strip slides to
        //  its new place on the running transition's clock rather than taking it at once.
        private void RefreshButtonsAndDots (bool slideDots = false)
        {
            int pageCount = this.Children.Count;
            int shownPage = this.EffectiveSelectedIndex;
            if (this.PART_BackButton != null)
            {
                this.PART_BackButton.IsEnabled = PageStackRules.CanGoBack(shownPage);
            }

            if (this.PART_ForwardButton != null)
            {
                this.PART_ForwardButton.IsEnabled = PageStackRules.CanGoForward(shownPage, pageCount);
            }

            if ((this.PART_DotsHost == null) || (this.PART_DotsClip == null) || (this.PART_DotsPanel == null))
            {
                return;
            }

            bool areDotsShown = PageStackRules.AreDotsShown(this.ShowDots, pageCount);
            bool isPageCountShown = PageStackRules.IsPageCountShown(this.ShowPageCount, pageCount);
            this.PART_DotsHost.Visibility = (areDotsShown || isPageCountShown) ? Visibility.Visible : Visibility.Collapsed;
            // A vertical count with no dots beside it would run to the stack's right edge, since text has no side bearing
            //  to keep it off; an unset padding gives it the gap there too
            this.PART_DotsHost.Padding = EffectivePadding(
                this.DotStripPadding,
                m_isHorizontal,
                kDefaultDotStripGap,
                isGapOnBothSides: !m_isHorizontal && !areDotsShown
            );
            this.PART_DotsClip.Visibility = areDotsShown ? Visibility.Visible : Visibility.Collapsed;
            if (this.PART_PageCount != null)
            {
                this.PART_PageCount.Visibility = isPageCountShown ? Visibility.Visible : Visibility.Collapsed;
                this.FillPageCount(isPageCountShown, shownPage, pageCount);
            }

            if (!areDotsShown)
            {
                m_isDotSliding = false;
                this.SyncDotSpan(new PageStackRules.DotSpan(0, -1));
                return;
            }

            // 1. Where the strip is going, and whether it slides there or takes its place at once
            PageStackDotRange range = PageStackDotRange.For(pageCount, shownPage, this.DotReach);
            int toFirstDotPage = range.FirstDotPage;
            m_isDotSliding = slideDots && PageStackRules.ShouldSlideDots(m_dotScroll, toFirstDotPage, range.DotCount);
            if (!m_isDotSliding)
            {
                m_dotScroll = toFirstDotPage;
            }

            m_dotScrollFrom = m_dotScroll;
            m_dotScrollTo = toFirstDotPage;

            // 2. The dots it holds: the new range's, and while sliding the old one's too
            this.SyncDotSpan(
                m_isDotSliding
                    ? PageStackRules.DotSlideSpan(m_dotScroll, toFirstDotPage, range.DotCount, pageCount)
                    : new PageStackRules.DotSpan(range.FirstDotPage, range.LastDotPage)
            );

            // 3. Fill each for its page, against the new range, so a dot sliding out of view already looks like an edge dot
            for (int i = 0; i < m_dots.Count; ++i)
            {
                int page = m_dotSpanFirstPage + i;
                PageStackDot dot = m_dots[i];
                dot.PageIndex = page;
                dot.Kind = range.KindOf(page);
                dot.DotBrush = this.DotBrush;
                dot.CurrentDotBrush = this.CurrentDotBrush;
                dot.DotSize = this.DotSize;
                AutomationProperties.SetName(dot, $"Page {page + 1} of {pageCount}");
            }

            // 4. Size and clip the canvas to the new range's dots, and place the strip along it
            m_dotCellLength = this.MeasureDotCellLength();
            double stripLength = range.DotCount * m_dotCellLength;
            double width = m_isHorizontal ? stripLength : m_dotCellLength;
            double height = m_isHorizontal ? m_dotCellLength : stripLength;
            if ((this.PART_DotsClip.Width != width) || (this.PART_DotsClip.Height != height))
            {
                this.PART_DotsClip.Width = width;
                this.PART_DotsClip.Height = height;
                this.PART_DotsClip.Clip = new RectangleGeometry { Rect = new Rect(0.0, 0.0, width, height) };
            }

            this.ApplyDotScroll();
        }

        // Keeps a dot for each page of the span, in order. The span only ever grows or shrinks at its ends, so each dot
        //  stays with its page and only the dots at the ends come and go.
        private void SyncDotSpan (PageStackRules.DotSpan span)
        {
            int currentLastPage = m_dotSpanFirstPage + m_dots.Count - 1;
            if ((span.Count == 0) || (span.LastPage < m_dotSpanFirstPage) || (span.FirstPage > currentLastPage))
            {
                while (m_dots.Count > 0)
                {
                    this.RemoveDotAt(m_dots.Count - 1);
                }
            }

            if (m_dots.Count == 0)
            {
                m_dotSpanFirstPage = span.FirstPage;
            }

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
            while ((span.Count > 0) && (m_dotSpanFirstPage > span.FirstPage))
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
            var dot = new PageStackDot();
            dot.Click += this.OnDotClick;
            m_dots.Insert(index, dot);
            this.PART_DotsPanel.Children.Insert(index, dot);
        }

        private void RemoveDotAt (int index)
        {
            PageStackDot dot = m_dots[index];
            dot.Click -= this.OnDotClick;
            m_dots.RemoveAt(index);
            this.PART_DotsPanel?.Children.Remove(dot);
        }

        // Moves the strip's dots along the canvas so the dot for the page at m_dotScroll sits at its start
        private void ApplyDotScroll ()
        {
            if (this.PART_DotsPanel?.RenderTransform is TranslateTransform transform)
            {
                double offset = (m_dotSpanFirstPage - m_dotScroll) * m_dotCellLength;
                transform.X = m_isHorizontal ? offset : 0.0;
                transform.Y = m_isHorizontal ? 0.0 : offset;
            }
        }

        // Ends a dot slide where it was going, and lets go of the dots that slid out of view
        private void LandDotSlide ()
        {
            if (m_isDotSliding)
            {
                m_isDotSliding = false;
                m_dotScroll = m_dotScrollTo;
                this.RefreshButtonsAndDots();
            }
        }

        // Fills the page count's slots from PageCountFormat, collapsing the empty ones so a vertical count has no blank
        //  lines, and names the whole count for automation, since screen readers would otherwise read it a slot at a time
        private void FillPageCount (bool isPageCountShown, int shownPage, int pageCount)
        {
            PageStackRules.PageCountParts parts = isPageCountShown
                ? PageStackRules.SplitPageCount(this.PageCountFormat, shownPage, pageCount, isVertical: !m_isHorizontal)
                : default;

            _FillSlot(this.PART_PageCountLeadingWords, parts.LeadingWords);
            _FillSlot(this.PART_PageCountFirstCount, parts.FirstCount);
            _FillSlot(this.PART_PageCountMiddleWords, parts.MiddleWords);
            _FillSlot(this.PART_PageCountSecondCount, parts.SecondCount);
            _FillSlot(this.PART_PageCountTrailingWords, parts.TrailingWords);
            AutomationProperties.SetName(
                this.PART_PageCount,
                isPageCountShown ? PageStackRules.PageCountText(this.PageCountFormat, shownPage, pageCount) : String.Empty
            );

            static void _FillSlot (TextBlock slot, string text)
            {
                if (slot == null)
                {
                    return;
                }

                slot.Text = text ?? String.Empty;
                slot.Visibility = String.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        // A padding property left unset (its NaN default) is the gap given on the top when horizontal, the left when vertical,
        //  and with isGapOnBothSides on the bottom or right as well
        private static Thickness EffectivePadding (Thickness padding, bool isHorizontal, double defaultGap, bool isGapOnBothSides = false)
        {
            if (double.IsNaN(padding.Left) || double.IsNaN(padding.Top) || double.IsNaN(padding.Right) || double.IsNaN(padding.Bottom))
            {
                double farGap = isGapOnBothSides ? defaultGap : 0.0;
                return isHorizontal ? new Thickness(0, defaultGap, 0, farGap) : new Thickness(defaultGap, 0, farGap, 0);
            }

            return padding;
        }

        // A dot's length along the strip, padding included. Every dot takes the same room whatever its kind, since an edge
        //  dot shrinks by a render transform, so one dot's measure is every dot's.
        private double MeasureDotCellLength ()
        {
            double fallback = this.DotSize + (2.0 * kFallbackDotPadding);
            if (m_dots.Count == 0)
            {
                return fallback;
            }

            PageStackDot dot = m_dots[0];
            dot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double length = m_isHorizontal ? dot.DesiredSize.Width : dot.DesiredSize.Height;
            return length > 0.0 ? length : fallback;
        }

        // The longer of the two page buttons along the stack, since custom content can make them differ, and the pages are
        //  inset the same at both ends so the shown page stays centered
        private double MeasureButtonLength ()
        {
            double length = Math.Max(
                _MeasureAlong(this.PART_BackButton, m_isHorizontal),
                _MeasureAlong(this.PART_ForwardButton, m_isHorizontal)
            );
            return length > 0.0 ? length : kFallbackButtonLength;

            static double _MeasureAlong (Button button, bool isHorizontal)
            {
                if (button == null)
                {
                    return 0.0;
                }

                button.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                // The measure takes in the button's edge margin, which PageClearance adds on its own from
                //  ProgressionButtonEdgeMargin
                Thickness margin = button.Margin;
                return isHorizontal
                    ? button.DesiredSize.Width - margin.Left - margin.Right
                    : button.DesiredSize.Height - margin.Top - margin.Bottom;
            }
        }

        // Places each progression button on its side of the stack. This is code rather than template, since every value
        //  here turns on the orientation: a VisualState setter could pick between them by orientation, but WinUI3 reads a
        //  {Binding} in a setter once, when the state is applied, so the button would keep its first margin and cap while
        //  ProgressionButtonEdgeMargin or ProgressionButtonMaxLength changed. A binding on the button's own property stays
        //  live, but one property holds only one binding, and the side it applies to changes with the orientation.
        //  * Caps how far it runs along that side. Uncapped, it spans the dot strip's row (or column) too, running the
        //    stack's full length; capped, it keeps to the pages' cell, so it centers on the pages rather than on the pages
        //    and the strip together. The strip's row (or column) is the empty Auto one in the other orientation, so one cell
        //    is the pages' either way.
        //  * Holds it ProgressionButtonEdgeMargin off the edge of the stack it sits against.
        private void ApplyProgressionButtonPlacement (Button button, bool isBack)
        {
            double limit = PageStackRules.PageButtonLengthLimit(this.ProgressionButtonMaxLength);
            int span = double.IsPositiveInfinity(limit) ? 2 : 1;
            Grid.SetRowSpan(button, span);
            Grid.SetColumnSpan(button, span);
            button.MaxHeight = m_isHorizontal ? limit : double.PositiveInfinity;
            button.MaxWidth = m_isHorizontal ? double.PositiveInfinity : limit;

            double edge = this.ProgressionButtonEdgeMargin;
            Thickness margin = m_isHorizontal
                ? new Thickness(isBack ? edge : 0.0, 0.0, isBack ? 0.0 : edge, 0.0)
                : new Thickness(0.0, isBack ? edge : 0.0, 0.0, isBack ? 0.0 : edge);
            if (!button.Margin.Equals(margin))
            {
                button.Margin = margin;
            }
        }

        // Hands the rest look brushes to the progression buttons only when they are set. An AJutButton counts any local
        //  value on a slot as set by hand, a TemplateBinding carrying null included, and a slot set by hand keeps the theme
        //  and the accent off it. So these are set from code when given and cleared when not, never TemplateBound.
        private void ApplyProgressionButtonBrushes ()
        {
            _Apply(this.PART_BackButton as AJutButton);
            _Apply(this.PART_ForwardButton as AJutButton);

            void _Apply (AJutButton button)
            {
                if (button == null)
                {
                    return;
                }

                _ApplySlot(button, AJutButton.NormalBackgroundProperty, this.ProgressionButtonBackground);
                _ApplySlot(button, AJutButton.NormalForegroundProperty, this.ProgressionButtonForeground);
                _ApplySlot(button, AJutButton.NormalBorderBrushProperty, this.ProgressionButtonBorderBrush);
            }

            static void _ApplySlot (AJutButton button, DependencyProperty slot, Brush brush)
            {
                if (brush == null)
                {
                    button.ClearValue(slot);
                }
                else
                {
                    button.SetValue(slot, brush);
                }
            }
        }

        private void ApplyButtonContentStates ()
        {
            VisualStateManager.GoToState(this, (this.BackButtonContent == null) ? kBackGlyphState : kBackContentState, false);
            VisualStateManager.GoToState(this, (this.ForwardButtonContent == null) ? kForwardGlyphState : kForwardContentState, false);
        }
    }
}
