namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut.UX.Controls;

    // Three docks that start and stop together, and an overlay over a button it blocks while busy
    public sealed class BusyWaitPage : ShowroomPage
    {
        private readonly BusyWait m_right = MakeBusyWait("Loading, spinner on the right", eBusyWaitSpinnerDock.Right);
        private readonly BusyWait m_left = MakeBusyWait("Spinner on the left", eBusyWaitSpinnerDock.Left);
        private readonly BusyWait m_top = MakeBusyWait("Spinner on top, a size up", eBusyWaitSpinnerDock.Top);
        private readonly BusyWait m_overlay = MakeBusyWait("Saving...", eBusyWaitSpinnerDock.Right);
        private readonly AJutToggleButton m_spinningToggle = AJutToggleButton.New();
        private readonly AJutToggleButton m_busyToggle = AJutToggleButton.New();
        private readonly AJutButton m_pressMe = AJutButton.New();
        private readonly Gtk.Label m_pressCount = ShowroomStyle.Body("Pressed 0 times");
        private int m_presses;

        // ===========[ Setup/Construction/Teardown ]===========================
        public BusyWaitPage ()
            : base("BusyWait", "GTK's own spinner beside a line of text. SpinnerDock puts the spinner on any side, and stopped, the spinner hides but keeps its room.")
        {
            const double kLargeSpinner = 40.0;

            // 1. Inline
            m_spinningToggle.Title = "Spinning";
            m_spinningToggle.IsChecked = true;
            m_spinningToggle.IsCheckedChanged += this.OnSpinningChanged;
            this.AddDemo(m_spinningToggle);
            m_top.SpinnerSize = kLargeSpinner;
            this.AddLabeledDemo("Right (the default)", m_right);
            this.AddLabeledDemo("Left", m_left);
            this.AddLabeledDemo("Top, SpinnerSize 40", m_top);

            this.AddCode(
@"BusyWait busy = BusyWait.New();
busy.Text = ""Loading"";
busy.SpinnerDock = eBusyWaitSpinnerDock.Left;

busy.IsSpinning = false;"
            );

            // 2. Over a panel
            this.AddHeading("As an overlay");
            this.AddText("IsOverlay lays it over what it covers. While busy it covers the panel and takes every click and scroll, so the button under it can't be pressed. Stopped, it draws nothing and the button works.");
            m_busyToggle.Title = "Busy";
            m_busyToggle.IsCheckedChanged += this.OnBusyChanged;
            this.AddDemo(m_busyToggle);
            m_pressMe.Title = "Press me";
            m_pressMe.Clicked += this.OnPressMeClicked;
            this.AddDemo(this.MakeOverlayPanel(), Gtk.Align.Fill);

            this.AddCode(
@"// Laid over the page for good, and turned on while it is busy
BusyWait saving = BusyWait.New();
saving.Text = ""Saving..."";
saving.IsOverlay = true;
saving.IsSpinning = false;

Gtk.Overlay overlay = Gtk.Overlay.New();
overlay.SetChild(page);
overlay.AddOverlay(saving);

saving.IsSpinning = true;"
            );
        }

        protected override void OnTeardown ()
        {
            m_spinningToggle.IsCheckedChanged -= this.OnSpinningChanged;
            m_busyToggle.IsCheckedChanged -= this.OnBusyChanged;
            m_pressMe.Clicked -= this.OnPressMeClicked;
        }

        // ===========[ Events ]================================================
        private void OnSpinningChanged (object sender, EventArgs e)
        {
            m_right.IsSpinning = m_spinningToggle.IsChecked;
            m_left.IsSpinning = m_spinningToggle.IsChecked;
            m_top.IsSpinning = m_spinningToggle.IsChecked;
        }

        private void OnBusyChanged (object sender, EventArgs e) => m_overlay.IsSpinning = m_busyToggle.IsChecked;

        private void OnPressMeClicked (object sender, EventArgs e) => m_pressCount.SetText($"Pressed {++m_presses} times");

        // ===========[ Helper Methods ]========================================
        private static BusyWait MakeBusyWait (string text, eBusyWaitSpinnerDock dock)
        {
            BusyWait busy = BusyWait.New();
            busy.Text = text;
            busy.SpinnerDock = dock;
            return busy;
        }

        // The button and its count in the middle of a panel, with the overlay laid over the whole panel
        private Gtk.Widget MakeOverlayPanel ()
        {
            const int kPanelHeight = 160;
            const int kSpaceBetween = 8;

            Gtk.Box content = Gtk.Box.New(Gtk.Orientation.Vertical, kSpaceBetween);
            content.SetHalign(Gtk.Align.Center);
            content.SetValign(Gtk.Align.Center);
            m_pressMe.SetHalign(Gtk.Align.Center);
            content.Append(m_pressMe);
            content.Append(m_pressCount);

            m_overlay.IsOverlay = true;
            m_overlay.IsSpinning = false;
            Gtk.Overlay overlay = Gtk.Overlay.New();
            overlay.SetChild(content);
            overlay.AddOverlay(m_overlay);
            overlay.SetSizeRequest(-1, kPanelHeight);
            return ShowroomStyle.Surface(ShowroomStyle.SidebarBackground, overlay);
        }
    }
}
