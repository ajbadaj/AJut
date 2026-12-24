namespace AJutShowRoomGtk.UI.Utilities
{
    using System;
    using System.Collections.Specialized;
    using System.Linq;
    using AJut.UX;
    using AJut.UX.Controls;

    // A WindowManager built around the showroom's window while this page is up, with tool windows it opens and tracks. The list
    // picks how the tool windows show and hide with the showroom window, and the readout keeps the activation order, front to
    // back. Leaving the page closes the tool windows and disposes the manager.
    public sealed class WindowManagerPage : ShowroomPage
    {
        private static readonly eChildWindowDisplayCoordinationStyle[] kStyles = Enum.GetValues<eChildWindowDisplayCoordinationStyle>();

        private readonly Gtk.DropDown m_coordination = Gtk.DropDown.NewFromStrings(kStyles.Select(s => s.ToString()).ToArray());
        private readonly AJutButton m_openToolWindow = MakeButton("Open a tool window");
        private readonly AJutButton m_hideToolWindows = MakeButton("Hide all tool windows");
        private readonly AJutButton m_showToolWindows = MakeButton("Show all tool windows");
        private readonly AJutButton m_closeToolWindows = MakeButton("Close all tool windows");
        private readonly Gtk.Label m_order = ShowroomStyle.Understated(String.Empty);
        private WindowManager m_manager;
        private int m_toolWindowCount;

        // ===========[ Setup/Construction/Teardown ]===========================
        public WindowManagerPage ()
            : base("WindowManager", "Tracks a root window and its child windows: the order they were last active in, front to back, and whether the children show and hide with the root. Here it is built around this window while the page is up.")
        {
            m_coordination.SetSelected((uint)Array.IndexOf(kStyles, eChildWindowDisplayCoordinationStyle.Manually));
            m_coordination.OnNotify += this.OnCoordinationChanged;
            this.AddLabeledDemo("ShowHideChildrenWhen", m_coordination);
            this.AddText("RootActivationDeactivation: switch to another app and the tool windows go; come back to this window and they return. RootMinimizationRestoration: minimize this window and they go with it, restore it and they return.");

            m_openToolWindow.Clicked += this.OnOpenToolWindowClicked;
            this.AddDemo(m_openToolWindow);
            m_hideToolWindows.Clicked += this.OnHideToolWindowsClicked;
            this.AddDemo(m_hideToolWindows);
            m_showToolWindows.Clicked += this.OnShowToolWindowsClicked;
            this.AddDemo(m_showToolWindows);
            m_closeToolWindows.Clicked += this.OnCloseToolWindowsClicked;
            this.AddDemo(m_closeToolWindows);

            this.AddLabeledDemo("Front to back", m_order);
            this.RefreshOrder();

            this.AddCode(
@"var windows = new WindowManager(mainWindow)
{
    ShowHideChildrenWhen = eChildWindowDisplayCoordinationStyle.RootActivationDeactivation,
};
windows.Track(toolWindow);   // shows it, brings it to the front, and keeps it above the root
windows.ForEach(false, w => ...); // the children, most recently active first
windows.Dispose();           // when the app is done with it"
            );
        }

        protected override void OnTeardown ()
        {
            m_coordination.OnNotify -= this.OnCoordinationChanged;
            m_openToolWindow.Clicked -= this.OnOpenToolWindowClicked;
            m_hideToolWindows.Clicked -= this.OnHideToolWindowsClicked;
            m_showToolWindows.Clicked -= this.OnShowToolWindowsClicked;
            m_closeToolWindows.Clicked -= this.OnCloseToolWindowsClicked;
            this.ReleaseManager();
        }

        // ===========[ Events ]================================================
        private void OnCoordinationChanged (GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            if (m_manager != null && e.Pspec.GetName() == "selected")
            {
                m_manager.ShowHideChildrenWhen = this.ReadCoordination();
            }
        }

        private void OnOpenToolWindowClicked (object sender, EventArgs e)
        {
            const int kToolWindowWidth = 260;
            const int kToolWindowHeight = 120;
            const int kTextMargin = 12;

            // Built on first use rather than up front, since the page is in no window until it is shown
            if (m_manager == null)
            {
                if (this.View.GetRoot() is not Gtk.Window root)
                {
                    return;
                }

                m_manager = new WindowManager(root) { ShowHideChildrenWhen = this.ReadCoordination() };
                ((INotifyCollectionChanged)m_manager).CollectionChanged += this.OnOrderChanged;
            }

            ++m_toolWindowCount;
            Gtk.Label text = ShowroomStyle.Body($"Tool window {m_toolWindowCount}. Click between it and the showroom: the order on the page follows.");
            ThemedWindow toolWindow = ThemedWindow.New();
            toolWindow.SetTitle($"Tool window {m_toolWindowCount}");
            toolWindow.SetDefaultSize(kToolWindowWidth, kToolWindowHeight);
            toolWindow.WindowContents = text.WithMargin(kTextMargin);
            m_manager.Track(toolWindow);
        }

        private void OnHideToolWindowsClicked (object sender, EventArgs e) => m_manager?.HideAllWindows();
        private void OnShowToolWindowsClicked (object sender, EventArgs e) => m_manager?.ShowAllWindows();
        private void OnCloseToolWindowsClicked (object sender, EventArgs e) => m_manager?.CloseAllChildWindows();
        private void OnOrderChanged (object sender, NotifyCollectionChangedEventArgs e) => this.RefreshOrder();

        // ===========[ Helper Methods ]========================================
        private eChildWindowDisplayCoordinationStyle ReadCoordination () => kStyles[m_coordination.GetSelected()];

        private void ReleaseManager ()
        {
            if (m_manager != null)
            {
                ((INotifyCollectionChanged)m_manager).CollectionChanged -= this.OnOrderChanged;
                m_manager.CloseAllChildWindows();
                m_manager.Dispose();
                m_manager = null;
            }
        }

        private void RefreshOrder ()
        {
            m_order.SetText((m_manager == null)
                ? "(no tool windows yet)"
                : String.Join(", ", m_manager.Select(w => (w == m_manager.Root) ? "Showroom" : w.GetTitle()))
            );
        }

        private static AJutButton MakeButton (string title)
        {
            AJutButton button = AJutButton.New();
            button.Title = title;
            return button;
        }
    }
}
