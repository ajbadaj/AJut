namespace AJut.UX.Controls
{
    using System;
    using System.ComponentModel;

    // ===========[ ThemedWindow ]===============================================
    // The GTK sibling of ThemedWindowRootControl: a window with AJut's own title bar, which has the
    // title, room for content of the app's, and the caption buttons. Its border tells you whether
    // the window is the active one, and turns the close warning color while the pointer is over the
    // close button.
    //
    // GTK draws the caption buttons (Gtk.WindowControls), on whichever side and in whichever order
    // the desktop has them, and it draws the window's edge and shadow and handles the resizing
    // there. The bar itself is a Gtk.WindowHandle, so dragging it moves the window, a double click
    // maximizes it, and a right click opens the desktop's window menu, all as the user has them set.
    //
    // Everything about the look is CSS, in StockWidgetTheme: themed, the window and its bar take the
    // AJut palette. Unthemed they are the desktop's own, since the bar's content is laid out in a
    // box that answers to the name of GTK's own header bar.
    //
    // Chrome state is decided by AJut.UX's WindowChromeStateTracker, the same tracker the other
    // stacks use. This window only feeds it: whether it is active, maximized or fullscreen, and
    // which caption button the pointer is over. GTK doesn't say when one is held down, or whether
    // the window is minimized, so the tracker never has a pressed button here and never says
    // Minimized.
    //
    // Make one with New(), or derive from it as from any AJut control ([GObject.Subclass<ThemedWindow>],
    // and ThemedWindow again after the colon). GTK holds a window from when it is made until it
    // closes, so the app does not have to.
    [GObject.Subclass<Gtk.Window>]
    public partial class ThemedWindow : Gtk.Window
    {
        private const int kDefaultTitleBarHeight = 32;
        private const int kTitleBarSpacing = 8;

        // The names StockWidgetTheme's rules find the parts by
        private const string kWindowClass = "ajut-window";
        private const string kTitleBarClass = "ajut-titlebar";
        private const string kGtkTitleBarClass = "titlebar";
        private const string kCloseHoverClass = "ajut-close-hover";

        private readonly WindowChromeStateTracker m_chrome = new WindowChromeStateTracker();
        private readonly Gtk.WindowHandle m_titleBar = Gtk.WindowHandle.New();
        private readonly Gtk.Label m_titleLabel = Gtk.Label.New(null);
        private readonly Gtk.Box m_titleBarContentHost = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        private Gtk.Widget m_titleBarContent;
        private int m_titleBarHeight = kDefaultTitleBarHeight;
        private bool m_isClosed;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a window with AJut's title bar. Size it with SetDefaultSize, and show it with Present.</summary>
        public static new ThemedWindow New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AddCssClass(kWindowClass);

            // 1. The title, cut short with dots when there is no room rather than holding the window wide
            m_titleLabel.SetEllipsize(Pango.EllipsizeMode.End);
            m_titleLabel.AddCssClass("title");

            // 2. What fills the rest of the bar
            m_titleBarContentHost.SetHexpand(true);

            // 3. The bar: a row between the caption buttons of each side. A desktop usually has them all on one, and the other is
            //     then empty and takes no room. Named headerbar so a desktop's theme styles it as it does GTK's own.
            using var headerBarName = new GObject.Value("headerbar");
            Gtk.Box row = Gtk.Box.NewWithProperties(new[] { new GObject.ConstructArgument("css-name", headerBarName) });
            row.SetSpacing(kTitleBarSpacing);
            row.Append(Gtk.WindowControls.New(Gtk.PackType.Start));
            row.Append(m_titleLabel);
            row.Append(m_titleBarContentHost);
            row.Append(Gtk.WindowControls.New(Gtk.PackType.End));

            m_titleBar.AddCssClass(kTitleBarClass);
            m_titleBar.SetSizeRequest(-1, m_titleBarHeight);
            m_titleBar.SetChild(row);
            this.SetTitlebar(m_titleBar);

            // GTK styles whatever is handed to it there as a header bar of its own, and the row in it is one already. With no
            //  compositor that one shows, as a strip of another color at each end of the bar.
            m_titleBar.RemoveCssClass(kGtkTitleBarClass);

            // 4. Where the pointer is on the bar. The buttons themselves come and go as the desktop's settings change, so the bar is
            //     watched and not them.
            Gtk.EventControllerMotion pointer = Gtk.EventControllerMotion.New();
            pointer.OnEnter += WeakRelay.For<ThemedWindow, Gtk.EventControllerMotion, Gtk.EventControllerMotion.EnterSignalArgs>(this, OnTitleBarPointerEntered);
            pointer.OnMotion += WeakRelay.For<ThemedWindow, Gtk.EventControllerMotion, Gtk.EventControllerMotion.MotionSignalArgs>(this, OnTitleBarPointerMoved);
            pointer.OnLeave += WeakRelay.For<ThemedWindow, Gtk.EventControllerMotion>(this, OnTitleBarPointerLeft);
            m_titleBar.AddController(pointer);

            // 5. Chrome state: this window feeds the tracker, the tracker decides the look
            m_chrome.PropertyChanged += this.OnChromePropertyChanged;
            m_chrome.IsActivated = this.GetIsActive();
            this.RefreshWindowState();

            // The window's own signals, which live exactly as long as it does
            this.OnNotify += this.OnOwnPropertyChanged;
            this.OnCloseRequest += this.OnOwnCloseRequest;
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        /// <summary>
        /// Raised when the user (or <see cref="RequestClose"/>) asks the window to close. Set Cancel to keep it open. Text still
        /// being typed, in an entry that writes it when the keyboard leaves, has been written by then. To confirm
        /// asynchronously, cancel, ask, and call Destroy() once the answer is yes: Destroy() closes without asking again, where
        /// GTK's own Close() asks.
        /// </summary>
        public event EventHandler<CancelEventArgs> Closing;

        /// <summary>
        /// Raised after every handler of <see cref="Closing"/> has let the window close, for what must not start until it is known that
        /// it will. Cancel still keeps the window open.
        /// </summary>
        internal event EventHandler<CancelEventArgs> ClosingAgreed;

        /// <summary>Raised once, as the window closes. Hiding it is not closing it, and neither is destroying one that was never shown.</summary>
        public event EventHandler<EventArgs> Closed;

        /// <summary>Raised when the window becomes or stops being the one the keyboard types into</summary>
        public event EventHandler<EventArgs> KeyStateChanged;

        private void OnOwnPropertyChanged (GObject.Object sender, NotifySignalArgs e)
        {
            switch (e.Pspec.GetName())
            {
                case "title":
                    m_titleLabel.SetText(this.GetTitle() ?? String.Empty);
                    break;

                case "is-active":
                    m_chrome.IsActivated = this.GetIsActive();
                    this.KeyStateChanged?.Invoke(this, EventArgs.Empty);
                    break;

                case "maximized":
                case "fullscreened":
                    this.RefreshWindowState();
                    break;
            }
        }

        // GTK closes the window when nothing here answers true
        private bool OnOwnCloseRequest (Gtk.Window sender, EventArgs e)
        {
            PendingText.Write(this);

            var args = new CancelEventArgs();
            this.Closing?.Invoke(this, args);
            if (!args.Cancel)
            {
                this.ClosingAgreed?.Invoke(this, args);
            }

            return args.Cancel;
        }

        // A window gives up its surface when it closes, however it was closed, and not when it is only hidden. GTK's destroy signal
        //  says less than its name: it waits for the last hold on the window to go, and whoever is listening has one.
        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e)
        {
            if (!m_isClosed)
            {
                m_isClosed = true;
                this.Closed?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnChromePropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WindowChromeStateTracker.State))
            {
                // Active and inactive are GTK's own :backdrop to a style sheet. Only this one has to be said.
                if (m_chrome.State == eWindowChromeState.CloseHover)
                {
                    this.AddCssClass(kCloseHoverClass);
                }
                else
                {
                    this.RemoveCssClass(kCloseHoverClass);
                }
            }
        }

        private static void OnTitleBarPointerEntered (ThemedWindow self, Gtk.EventControllerMotion sender, Gtk.EventControllerMotion.EnterSignalArgs e)
        {
            self.m_chrome.SetSystemCaptionButtonPointer(self.FindCaptionButtonAt(e.X, e.Y), null);
        }

        private static void OnTitleBarPointerMoved (ThemedWindow self, Gtk.EventControllerMotion sender, Gtk.EventControllerMotion.MotionSignalArgs e)
        {
            self.m_chrome.SetSystemCaptionButtonPointer(self.FindCaptionButtonAt(e.X, e.Y), null);
        }

        private static void OnTitleBarPointerLeft (ThemedWindow self, Gtk.EventControllerMotion sender)
        {
            self.m_chrome.SetSystemCaptionButtonPointer(null, null);
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The chrome state tracker this window feeds. Read it to follow the window's chrome state (active, inactive, hovering
        /// close), the same way on every AJut stack.
        /// </summary>
        public WindowChromeStateTracker Chrome => m_chrome;

        /// <summary>The window's contents, shown below the title bar and filling the rest of the window. This is GTK's Child.</summary>
        public Gtk.Widget WindowContents
        {
            get => this.GetChild();
            set => this.SetChild(value);
        }

        /// <summary>
        /// Custom title bar content, shown right of the title. It has the rest of the title bar to itself: it fills it if it
        /// expands (SetHexpand), and otherwise sits at its start at the size it asks for.
        /// </summary>
        public Gtk.Widget TitleBarContent
        {
            get => m_titleBarContent;
            set
            {
                if (m_titleBarContent == value)
                {
                    return;
                }

                if (m_titleBarContent != null)
                {
                    m_titleBarContentHost.Remove(m_titleBarContent);
                }

                m_titleBarContent = value;
                if (value != null)
                {
                    m_titleBarContentHost.Append(value);
                }
            }
        }

        /// <summary>
        /// The least height of the title bar, in pixels: 32 to begin with. It is taller when what is in it is. Unthemed it is
        /// also at least as tall as the desktop's theme makes a header bar, which is 46 in GTK's own.
        /// </summary>
        public int TitleBarHeight
        {
            get => m_titleBarHeight;
            set
            {
                m_titleBarHeight = value;
                m_titleBar.SetSizeRequest(-1, value);
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Asks the window to close the way its close button does, raising <see cref="Closing"/> first</summary>
        public void RequestClose () => this.Close();

        // ===========[ Helper Methods ]========================================
        private void RefreshWindowState ()
        {
            if (this.IsFullscreen())
            {
                m_chrome.WindowState = eWindowState.FullScreened;
            }
            else if (this.IsMaximized())
            {
                m_chrome.WindowState = eWindowState.Maximized;
            }
            else
            {
                m_chrome.WindowState = eWindowState.Restored;
            }
        }

        // GTK names each caption button with a CSS class, which its themes depend on
        private eCaptionButton? FindCaptionButtonAt (double x, double y)
        {
            for (Gtk.Widget widget = m_titleBar.Pick(x, y, Gtk.PickFlags.Default); widget != null && widget != m_titleBar; widget = widget.GetParent())
            {
                if (widget.GetParent() is Gtk.WindowControls)
                {
                    return widget.HasCssClass("close") ? eCaptionButton.Close
                        : widget.HasCssClass("minimize") ? eCaptionButton.Minimize
                        : widget.HasCssClass("maximize") ? eCaptionButton.Maximize
                        : null;
                }
            }

            return null;
        }
    }
}
