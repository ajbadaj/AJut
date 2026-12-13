namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Docking;
    using Microsoft.UI.Windowing;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using Windows.Foundation;
    using DPUtils = AJut.UX.DPUtils<DockTearoffContainerPanel>;

    // ===========[ DockTearoffContainerPanel ]===================================
    // WinUI3-specific: no WPF equivalent.
    // Window content for DockingManager tearoff windows. Provides a two-row
    // layout: a custom title bar (drag handle + close/maximize buttons) in
    // row 0 and a DockZone in row 1.
    //
    // The title bar region (PART_TitleBarArea) detects pointer presses and
    // raises TitleBarDragInitiated once the cursor travels more than
    // DragThresholdPixels from the original press point. PART_CloseButton
    // handles its own pointer events before they bubble to the title bar, so
    // clicking the close button never accidentally starts a drag.
    //
    // DockingManager creates an instance of this panel, subscribes to
    // TitleBarDragInitiated and CloseRequested, sets Title and calls
    // SetupForWindow(window) after assigning the panel as window.Content.
    //
    // Template parts:
    //   PART_TitleBarArea          - FrameworkElement receiving drag pointer events
    //   PART_Icon                  - Image showing the Icon DP value, while ShowIcon is on
    //   PART_TitleText             - TextBlock showing the Title DP value
    //   PART_MaximizeRestoreButton - TitleBarCaptionButton that toggles maximize/restore
    //   PART_CloseButton           - TitleBarCaptionButton that raises CloseRequested
    //   PART_ZonePresenter         - ContentPresenter displaying DockZoneContent
    //
    // WinUI3 TemplateBinding does not backfill values set before template
    // application, so DockZoneContent is pushed to PART_ZonePresenter.Content,
    // Title to PART_TitleText.Text, and Icon and ShowIcon to PART_Icon, in both
    // OnApplyTemplate and the DP change handlers.

    [TemplatePart(Name = nameof(PART_TitleBarArea),          Type = typeof(FrameworkElement))]
    [TemplatePart(Name = nameof(PART_Icon),                  Type = typeof(Image))]
    [TemplatePart(Name = nameof(PART_TitleText),             Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_MaximizeRestoreButton), Type = typeof(TitleBarCaptionButton))]
    [TemplatePart(Name = nameof(PART_CloseButton),           Type = typeof(TitleBarCaptionButton))]
    [TemplatePart(Name = nameof(PART_ZonePresenter),         Type = typeof(ContentPresenter))]
    public sealed class DockTearoffContainerPanel : Control
    {
        // ===========[ Constants ]============================================
        private const string kGlyphMaximize = "\uE922";
        private const string kGlyphRestore  = "\uE923";

        // ===========[ Fields ]===============================================
        private FrameworkElement m_titleBarArea;
        private TitleBarCaptionButton m_maximizeRestoreButton;
        private TitleBarCaptionButton m_closeButton;
        private bool m_dragPending;
        private Point m_localPressPt;
        private AppWindow m_appWindow;

        // ===========[ Construction ]=========================================
        public DockTearoffContainerPanel()
        {
            this.DefaultStyleKey = typeof(DockTearoffContainerPanel);
            this.DragThresholdPixels = DockDragRules.kDefaultDragThreshold;
        }

        // ===========[ Events ]===============================================

        // Raised when the user drags the title bar past DragThresholdPixels.
        // The Point argument is the cursor position within the title bar at
        // the time of the original press (i.e. the cursor-in-window offset).
        public event EventHandler<Point> TitleBarDragInitiated;

        // Raised when PART_CloseButton is clicked.
        public event EventHandler CloseRequested;

        // ===========[ Template Parts ]=======================================

        public FrameworkElement PART_TitleBarArea { get; private set; }
        public Image PART_Icon { get; private set; }
        public TextBlock PART_TitleText { get; private set; }
        public TitleBarCaptionButton PART_MaximizeRestoreButton { get; private set; }
        public TitleBarCaptionButton PART_CloseButton { get; private set; }
        public ContentPresenter PART_ZonePresenter { get; private set; }

        // ===========[ Dependency Properties ]================================

        public static readonly DependencyProperty DockZoneContentProperty = DPUtils.Register(_ => _.DockZoneContent, (d, e) => d.ApplyDockZoneContent());
        public DockZone DockZoneContent
        {
            get => (DockZone)this.GetValue(DockZoneContentProperty);
            set => this.SetValue(DockZoneContentProperty, value);
        }

        public static readonly DependencyProperty TitleProperty = DPUtils.Register(_ => _.Title, (d, e) => d.ApplyTitle());
        public string Title
        {
            get => (string)this.GetValue(TitleProperty);
            set => this.SetValue(TitleProperty, value);
        }

        /// <summary>The window's icon, drawn in the title bar beside the title while <see cref="ShowIcon"/> is on</summary>
        public static readonly DependencyProperty IconProperty = DPUtils.Register(_ => _.Icon, (d, e) => d.ApplyIcon());
        public ImageSource Icon
        {
            get => (ImageSource)this.GetValue(IconProperty);
            set => this.SetValue(IconProperty, value);
        }

        /// <summary>
        /// Whether the title bar draws <see cref="Icon"/> (true, the default). The docking manager sets it from
        /// <see cref="DockingManager.ShowTearoffWindowIconInTitleBar"/>.
        /// </summary>
        public static readonly DependencyProperty ShowIconProperty = DPUtils.Register(_ => _.ShowIcon, true, (d, e) => d.ApplyIcon());
        public bool ShowIcon
        {
            get => (bool)this.GetValue(ShowIconProperty);
            set => this.SetValue(ShowIconProperty, value);
        }

        public static readonly DependencyProperty TitleBarBackgroundProperty = DPUtils.Register(_ => _.TitleBarBackground);
        public Brush TitleBarBackground
        {
            get => (Brush)this.GetValue(TitleBarBackgroundProperty);
            set => this.SetValue(TitleBarBackgroundProperty, value);
        }

        public static readonly DependencyProperty TitleBarForegroundProperty = DPUtils.Register(_ => _.TitleBarForeground);
        public Brush TitleBarForeground
        {
            get => (Brush)this.GetValue(TitleBarForegroundProperty);
            set => this.SetValue(TitleBarForegroundProperty, value);
        }

        public static readonly DependencyProperty TitleBarHeightProperty = DPUtils.Register(_ => _.TitleBarHeight);
        public double TitleBarHeight
        {
            get => (double)this.GetValue(TitleBarHeightProperty);
            set => this.SetValue(TitleBarHeightProperty, value);
        }

        // ===========[ Properties ]============================================

        // Pixels the pointer must travel before TitleBarDragInitiated is raised.
        // Set from DockingManager.DragThresholdPixels after construction.
        public double DragThresholdPixels { get; set; }

        // ===========[ Setup/Construction/Teardown ]===========================

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            // Unhook previous parts
            if (m_titleBarArea != null)
            {
                m_titleBarArea.PointerPressed    -= this.OnTitleBarPointerPressed;
                m_titleBarArea.PointerMoved      -= this.OnTitleBarPointerMoved;
                m_titleBarArea.PointerReleased   -= this.OnTitleBarPointerReleased;
                m_titleBarArea.PointerCaptureLost -= this.OnTitleBarPointerCaptureLost;
            }

            if (m_closeButton != null)
            {
                m_closeButton.Click -= this.OnCloseButtonClicked;
            }

            if (m_maximizeRestoreButton != null)
            {
                m_maximizeRestoreButton.Click -= this.OnMaximizeRestoreClicked;
            }

            // Resolve new parts
            this.PART_TitleBarArea          = m_titleBarArea          = this.GetTemplateChild(nameof(PART_TitleBarArea))          as FrameworkElement;
            this.PART_Icon                  =                            this.GetTemplateChild(nameof(PART_Icon))                  as Image;
            this.PART_TitleText             =                            this.GetTemplateChild(nameof(PART_TitleText))             as TextBlock;
            this.PART_MaximizeRestoreButton = m_maximizeRestoreButton  = this.GetTemplateChild(nameof(PART_MaximizeRestoreButton)) as TitleBarCaptionButton;
            this.PART_CloseButton           = m_closeButton            = this.GetTemplateChild(nameof(PART_CloseButton))           as TitleBarCaptionButton;
            this.PART_ZonePresenter         =                            this.GetTemplateChild(nameof(PART_ZonePresenter))         as ContentPresenter;

            // Hook new parts
            if (m_titleBarArea != null)
            {
                m_titleBarArea.PointerPressed     += this.OnTitleBarPointerPressed;
                m_titleBarArea.PointerMoved       += this.OnTitleBarPointerMoved;
                m_titleBarArea.PointerReleased    += this.OnTitleBarPointerReleased;
                m_titleBarArea.PointerCaptureLost += this.OnTitleBarPointerCaptureLost;
            }

            if (m_closeButton != null)
            {
                m_closeButton.Click += this.OnCloseButtonClicked;
            }

            if (m_maximizeRestoreButton != null)
            {
                m_maximizeRestoreButton.Click += this.OnMaximizeRestoreClicked;
            }

            this.ApplyDockZoneContent();
            this.ApplyIcon();
            this.ApplyTitle();
            this.UpdateMaximizeRestoreGlyph();
        }

        // Called by DockingManager after window.Content = panel so that template
        // parts are already resolved. Sets up window-activation tracking on the
        // caption buttons and subscribes to AppWindow.Changed for maximize-glyph updates.
        public void SetupForWindow(Window window)
        {
            if (m_appWindow != null)
            {
                m_appWindow.Changed -= this.OnAppWindowChanged;
            }

            m_appWindow = window?.AppWindow;

            if (m_appWindow != null)
            {
                m_appWindow.Changed += this.OnAppWindowChanged;
            }

            m_maximizeRestoreButton?.SetupFor(window);
            m_closeButton?.SetupFor(window);

            this.UpdateMaximizeRestoreGlyph();
        }

        // Drops the window-level subscriptions this panel and its caption buttons wired in
        // SetupForWindow. SetupForWindow only ever removes them on a re-setup, which never happens for
        // a tearoff, so without this the closed window's AppWindow.Changed / Window.Activated invocation
        // lists keep this panel (and the DockZone graph it hosts) rooted. Called from
        // DockingManager.DetachTearoffSubscriptions on every tearoff close.
        public void TeardownWindowHooks()
        {
            if (m_appWindow != null)
            {
                m_appWindow.Changed -= this.OnAppWindowChanged;
                m_appWindow = null;
            }

            // SetupFor(null) unsubscribes each caption button's Window.Activated handler.
            m_maximizeRestoreButton?.SetupFor(null);
            m_closeButton?.SetupFor(null);
        }

        // ===========[ Event Handlers ]=======================================

        private void OnTitleBarPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
            m_dragPending = true;
            m_localPressPt = e.GetCurrentPoint(m_titleBarArea).Position;
            m_titleBarArea.CapturePointer(e.Pointer);
        }

        private void OnTitleBarPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!m_dragPending)
            {
                return;
            }

            var cur = e.GetCurrentPoint(m_titleBarArea).Position;
            double dx = cur.X - m_localPressPt.X;
            double dy = cur.Y - m_localPressPt.Y;
            double threshold = this.DragThresholdPixels;

            if (DockDragRules.HasMovedPastThreshold(dx, dy, threshold))
            {
                m_dragPending = false;
                m_titleBarArea.ReleasePointerCapture(e.Pointer);
                e.Handled = true;
                this.TitleBarDragInitiated?.Invoke(this, m_localPressPt);
            }
        }

        private void OnTitleBarPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            m_dragPending = false;
            m_titleBarArea.ReleasePointerCapture(e.Pointer);
        }

        private void OnTitleBarPointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            m_dragPending = false;
        }

        private void OnCloseButtonClicked(object sender, RoutedEventArgs e)
        {
            this.CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnMaximizeRestoreClicked(object sender, RoutedEventArgs e)
        {
            if (m_appWindow?.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    presenter.Restore();
                }
                else
                {
                    presenter.Maximize();
                }
            }
        }

        private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
        {
            this.UpdateMaximizeRestoreGlyph();
        }

        // ===========[ Private Helpers ]======================================

        private void ApplyDockZoneContent()
        {
            if (this.PART_ZonePresenter != null)
            {
                this.PART_ZonePresenter.Content = this.DockZoneContent;
            }
        }

        private void ApplyIcon()
        {
            if (this.PART_Icon != null)
            {
                this.PART_Icon.Source = this.Icon;
                // Collapsed with no icon too, so its column takes no room beside the glyph
                this.PART_Icon.Visibility = (this.ShowIcon && this.Icon != null) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ApplyTitle()
        {
            if (this.PART_TitleText != null)
            {
                bool hasTitle = !string.IsNullOrEmpty(this.Title);
                this.PART_TitleText.Text       = this.Title ?? string.Empty;
                // Collapse when empty so the Grid column shrinks to zero-width and the
                // left and right decorative-line StackPanels stretch to meet each other.
                this.PART_TitleText.Visibility = hasTitle ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void UpdateMaximizeRestoreGlyph()
        {
            if (m_maximizeRestoreButton == null)
            {
                return;
            }

            bool isMaximized = (m_appWindow?.Presenter as OverlappedPresenter)?.State
                == OverlappedPresenterState.Maximized;
            m_maximizeRestoreButton.Content = isMaximized ? kGlyphRestore : kGlyphMaximize;
        }
    }
}
