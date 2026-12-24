namespace AJutShowRoomGtk.UI.Diagnostics
{
    using System;
    using System.ComponentModel;
    using AJut.UX;
    using AJut.UX.Controls;

    // What the window's chrome tracker says, live, and a second ThemedWindow to click back and forth with
    public sealed class WindowChromePage : ShowroomPage
    {
        private readonly Gtk.Label m_stateText = ShowroomStyle.Body(String.Empty);
        private readonly AJutButton m_openSecondWindow = AJutButton.New();
        private WindowChromeStateTracker m_trackedChrome;
        private ThemedWindow m_secondWindow;

        // ===========[ Setup/Construction/Teardown ]===========================
        public WindowChromePage ()
            : base("Window Chrome", "What this window's chrome tracker says right now. With the AJut theme on, hover the close button and the border should turn the close warning color; click another window and it should go to the inactive color.")
        {
            this.AddDemo(m_stateText);

            m_openSecondWindow.Title = "Open a second ThemedWindow";
            m_openSecondWindow.Clicked += this.OpenSecondWindow_Clicked;
            this.AddDemo(m_openSecondWindow);

            this.AddCode(
"""
ThemedWindow window = ThemedWindow.New();
window.Title = "A themed window";
window.WindowContents = contents;
window.SetDefaultSize(600, 400);
window.Closing += this.Window_Closing;   // set e.Cancel to keep it open
window.Present();
"""
            );

            // The page is in no window yet while it is being made
            this.View.OnMap += this.View_OnMap;
        }

        protected override void OnTeardown ()
        {
            this.View.OnMap -= this.View_OnMap;
            m_openSecondWindow.Clicked -= this.OpenSecondWindow_Clicked;
            this.TrackChrome(null);
            m_secondWindow?.Destroy();
        }

        // ===========[ Events ]================================================
        private void View_OnMap (Gtk.Widget sender, EventArgs e) => this.TrackChrome((this.View.GetRoot() as ThemedWindow)?.Chrome);

        private void OnChromePropertyChanged (object sender, PropertyChangedEventArgs e) => this.RefreshStateText();

        private void OpenSecondWindow_Clicked (object sender, EventArgs e)
        {
            const int kRoomAround = 16;

            if (m_secondWindow == null)
            {
                // The title is longer than the window on purpose, to check that the title bar cuts it short rather than widening the
                //  window to fit it
                m_secondWindow = ThemedWindow.New();
                m_secondWindow.Title = "Second window, with a title too long for it, so it is cut short at the end instead of widening the window";
                m_secondWindow.WindowContents = ShowroomStyle.Body("Click back and forth between this and the showroom to see each border change. The title above is longer than this window on purpose: it should end in dots, and the window should stay this wide.").WithMargin(kRoomAround);
                m_secondWindow.SetDefaultSize(420, 260);
                m_secondWindow.Closed += this.SecondWindow_Closed;
            }

            m_secondWindow.Present();
        }

        private void SecondWindow_Closed (object sender, EventArgs e)
        {
            m_secondWindow.Closed -= this.SecondWindow_Closed;
            m_secondWindow = null;
        }

        // ===========[ Helper Methods ]========================================
        private void TrackChrome (WindowChromeStateTracker chrome)
        {
            if (m_trackedChrome != null)
            {
                m_trackedChrome.PropertyChanged -= this.OnChromePropertyChanged;
            }

            m_trackedChrome = chrome;
            if (m_trackedChrome != null)
            {
                m_trackedChrome.PropertyChanged += this.OnChromePropertyChanged;
                this.RefreshStateText();
            }
        }

        private void RefreshStateText () => m_stateText.SetText(
            $"State: {m_trackedChrome.State}\n"
            + $"Activated: {m_trackedChrome.IsActivated}\n"
            + $"Window state: {m_trackedChrome.WindowState}\n"
            + $"Hovered caption button: {m_trackedChrome.HoveredCaptionButton?.ToString() ?? "none"}\n"
            + $"Shows window border: {m_trackedChrome.ShowsWindowBorder}"
        );
    }
}
