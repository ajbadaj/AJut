namespace AJutShowRoomAppKit.UI.Utilities
{
    using System;
    using System.Collections.Generic;
    using AJut;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AppKit;
    using CoreGraphics;
    using Foundation;

    // A menu bar icon to show, hide and change, with a menu to build, and its events listed as they come. Leaving the page
    // takes the icon away.
    public sealed class TrayIconPage : ShowroomPage
    {
        private readonly List<string> m_events = new List<string>();
        private readonly NSTextField m_eventList = ShowroomStyle.Understated("(nothing yet)");
        private readonly PopupMenuItem m_openItem = new PopupMenuItem("Open");
        private readonly PopupMenuItem m_quitItem = new PopupMenuItem("Quit");
        private readonly TrayIcon m_trayIcon;
        private readonly AJutButton m_show;
        private readonly AJutButton m_hide;
        private readonly NSButton m_closeToTray;
        private readonly AJutButton m_minimizeToTrayNow;
        private readonly AJutButton m_openToolWindow;
        private readonly AJutButton m_countOneMore;
        private readonly AJutButton m_clearCount;
        private readonly AJutButton m_otherColor;
        private readonly NSButton m_countBeside;
        private readonly AJutButton m_templateImage;
        private readonly AJutButton m_appIcon;
        private readonly AJutButton m_addItem;
        private readonly AJutButton m_addSeparator;
        private readonly AJutButton m_emptyMenu;
        private WindowManager m_windows;
        private int m_addedItems;

        // ===========[ Setup/Construction/Teardown ]===========================
        public TrayIconPage ()
            : base("TrayIcon", "An icon in the Mac's menu bar. It needs no window, so an app can start with only its icon. Show it, then click it, right click it, or click it with Control held. The icon goes when you leave this page.")
        {
            m_trayIcon = new TrayIcon { ToolTip = "AJut Showroom" };
            m_trayIcon.Activated += this.OnTrayIconActivated;
            m_trayIcon.MenuRequested += this.OnTrayIconMenuRequested;
            this.FillMenu();

            m_show = new AJutButton { Title = "Show" };
            m_show.Activated += this.OnShowActivated;
            m_hide = new AJutButton { Title = "Hide" };
            m_hide.Activated += this.OnHideActivated;
            this.AddDemo(MakeRow(m_show, m_hide), eFillStackCrossAlignment.Start);

            this.AddHeading("Minimizing this window to the tray");
            this.AddText("A window that is minimized to the tray leaves the screen, and the app keeps running. Click the icon or the Dock icon to bring it back, or pick Quit in the icon's menu to end the app. Each of these shows the icon first.");
            m_closeToTray = new NSButton { Title = "Closing this window minimizes it to the tray (the red button, and Close Window in the File menu)" };
            m_closeToTray.SetButtonType(NSButtonType.Switch);
            m_closeToTray.Activated += this.OnCloseToTrayActivated;
            m_minimizeToTrayNow = new AJutButton { Title = "Minimize to the tray now" };
            m_minimizeToTrayNow.Activated += this.OnMinimizeToTrayNowActivated;
            this.AddDemo(m_closeToTray, eFillStackCrossAlignment.Start);
            m_openToolWindow = new AJutButton { Title = "Open a tool window, to go with it" };
            m_openToolWindow.Activated += this.OnOpenToolWindowActivated;
            this.AddDemo(MakeRow(m_minimizeToTrayNow, m_openToolWindow), eFillStackCrossAlignment.Start);

            this.AddHeading("Count badge");
            this.AddText("A small count over the icon, whichever image it has. More than 9 reads 9+.");
            m_countOneMore = new AJutButton { Title = "Count one more" };
            m_countOneMore.Activated += this.OnCountOneMoreActivated;
            m_clearCount = new AJutButton { Title = "Clear the count" };
            m_clearCount.Activated += this.OnClearCountActivated;
            m_otherColor = new AJutButton { Title = "Blue or red" };
            m_otherColor.Activated += this.OnOtherColorActivated;
            this.AddDemo(MakeRow(m_countOneMore, m_clearCount, m_otherColor), eFillStackCrossAlignment.Start);
            m_countBeside = new NSButton { Title = "Show the count beside the icon, in the menu bar's own color" };
            m_countBeside.SetButtonType(NSButtonType.Switch);
            m_countBeside.Activated += this.OnCountBesideActivated;
            this.AddDemo(m_countBeside, eFillStackCrossAlignment.Start);

            this.AddHeading("Image");
            this.AddText("A template is one shape with no color of its own. The menu bar draws it in its own color: black when it is light, white when it is dark.");
            m_templateImage = new AJutButton { Title = "Use a template image" };
            m_templateImage.Activated += this.OnTemplateImageActivated;
            m_appIcon = new AJutButton { Title = "Back to the app's icon" };
            m_appIcon.Activated += this.OnAppIconActivated;
            this.AddDemo(MakeRow(m_templateImage, m_appIcon), eFillStackCrossAlignment.Start);

            this.AddHeading("Menu");
            this.AddText("The menu starts with an item, a disabled one, a check and a submenu.");
            m_addItem = new AJutButton { Title = "Add an item" };
            m_addItem.Activated += this.OnAddItemActivated;
            m_addSeparator = new AJutButton { Title = "Add a separator" };
            m_addSeparator.Activated += this.OnAddSeparatorActivated;
            m_emptyMenu = new AJutButton { Title = "Empty the menu" };
            m_emptyMenu.Activated += this.OnEmptyMenuActivated;
            this.AddDemo(MakeRow(m_addItem, m_addSeparator, m_emptyMenu), eFillStackCrossAlignment.Start);

            this.AddHeading("Events, newest first");
            this.AddDemo(m_eventList);

            this.AddCode(
@"m_trayIcon = new TrayIcon { ToolTip = ""AJut Showroom"" };
m_trayIcon.Activated += this.OnTrayIconActivated;         // a click, or VoiceOver's press
m_trayIcon.MenuRequested += this.OnTrayIconMenuRequested; // just before the menu opens

var quit = new PopupMenuItem(""Quit"");
quit.Click += this.OnQuitClick;
m_trayIcon.MenuItems.Add(quit);
m_trayIcon.Show();

// A small count over the icon. 0 takes it off.
m_trayIcon.BadgeCount = 3;
m_trayIcon.BadgeColor = ColorArgb.FromRgb(0x1F, 0x6F, 0xD6); // red unless you say
m_trayIcon.BadgePlacement = eTrayBadgePlacement.BesideIcon;  // or as text beside it

// SetImage takes pixels, the same as on Windows. An NSImage can be a template too, which the menu bar colors.
string path = NSBundle.MainBundle.PathForResource(""MenuBarPenguin"", ""svg"");
m_trayIcon.NativeImage = new NSImage(path) { Template = true };

// Closing a ThemedWindow leaves the app running with its icon
window.CloseMinimizesToTray = true;
NSApplication.SharedApplication.Activate();        // when the icon is clicked
window.MakeKeyAndOrderFront(null);
NSApplication.SharedApplication.Terminate(window); // from the menu's Quit

m_trayIcon.Dispose();"
            );
        }

        protected override void OnTeardown ()
        {
            m_show.Activated -= this.OnShowActivated;
            m_hide.Activated -= this.OnHideActivated;
            m_closeToTray.Activated -= this.OnCloseToTrayActivated;
            m_minimizeToTrayNow.Activated -= this.OnMinimizeToTrayNowActivated;
            m_openToolWindow.Activated -= this.OnOpenToolWindowActivated;
            m_countOneMore.Activated -= this.OnCountOneMoreActivated;
            m_clearCount.Activated -= this.OnClearCountActivated;
            m_otherColor.Activated -= this.OnOtherColorActivated;
            m_countBeside.Activated -= this.OnCountBesideActivated;
            m_templateImage.Activated -= this.OnTemplateImageActivated;
            m_appIcon.Activated -= this.OnAppIconActivated;
            m_addItem.Activated -= this.OnAddItemActivated;
            m_addSeparator.Activated -= this.OnAddSeparatorActivated;
            m_emptyMenu.Activated -= this.OnEmptyMenuActivated;

            // The window can't be left closing to an icon that is gone
            this.StopMinimizingToTray();
            m_windows?.CloseAllChildWindows();
            m_windows?.Dispose();
            m_windows = null;

            this.EmptyMenu();
            m_trayIcon.Activated -= this.OnTrayIconActivated;
            m_trayIcon.MenuRequested -= this.OnTrayIconMenuRequested;
            m_trayIcon.Dispose();
        }

        // ===========[ Events ]================================================
        private void OnShowActivated (object sender, EventArgs e) => m_trayIcon.Show();

        private void OnHideActivated (object sender, EventArgs e)
        {
            this.StopMinimizingToTray();
            m_trayIcon.Hide();
        }

        private void OnCloseToTrayActivated (object sender, EventArgs e)
        {
            bool closeToTray = m_closeToTray.State == NSCellStateValue.On;
            if (closeToTray)
            {
                m_trayIcon.Show();
            }

            AppDelegate.MainWindow.CloseMinimizesToTray = closeToTray;
        }

        private void OnMinimizeToTrayNowActivated (object sender, EventArgs e)
        {
            m_trayIcon.Show();
            AppDelegate.MainWindow.MinimizeToTray();
        }

        private void OnOpenToolWindowActivated (object sender, EventArgs e)
        {
            const double kToolWindowWidth = 360.0;
            const double kToolWindowHeight = 160.0;
            var toolWindow = new ThemedWindow(new CGRect(0, 0, (nfloat)kToolWindowWidth, (nfloat)kToolWindowHeight)) { Title = "Tool window" };

            // A window made from C# is owned by its managed object; letting AppKit release it on close as well would free
            //  it twice
            toolWindow.ReleaseWhenClosed(false);
            toolWindow.WindowContents = ShowroomStyle.Body("Minimize the main window to the tray and this goes with it. Bring it back and this comes back too.");
            toolWindow.Center();

            m_windows ??= new WindowManager(AppDelegate.MainWindow);
            m_windows.Track(toolWindow);
        }

        private void OnCountOneMoreActivated (object sender, EventArgs e) => ++m_trayIcon.BadgeCount;
        private void OnClearCountActivated (object sender, EventArgs e) => m_trayIcon.BadgeCount = 0;

        private void OnOtherColorActivated (object sender, EventArgs e)
        {
            m_trayIcon.BadgeColor = (m_trayIcon.BadgeColor == null) ? ColorArgb.FromRgb(0x1F, 0x6F, 0xD6) : null;
        }

        private void OnCountBesideActivated (object sender, EventArgs e)
        {
            m_trayIcon.BadgePlacement = (m_countBeside.State == NSCellStateValue.On) ? eTrayBadgePlacement.BesideIcon : eTrayBadgePlacement.OverIcon;
        }

        private void OnTemplateImageActivated (object sender, EventArgs e) => m_trayIcon.NativeImage = LoadMenuBarPenguin();
        private void OnAppIconActivated (object sender, EventArgs e) => m_trayIcon.NativeImage = null;

        private void OnAddItemActivated (object sender, EventArgs e) => m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem($"Added item {++m_addedItems}")));
        private void OnAddSeparatorActivated (object sender, EventArgs e) => m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
        private void OnEmptyMenuActivated (object sender, EventArgs e) => this.EmptyMenu();

        private void OnTrayIconActivated (object sender, EventArgs<eTrayIconActivation> e)
        {
            this.Report($"Activated, by {e.Value}");
            ShowMainWindow();
        }

        private void OnTrayIconMenuRequested (object sender, EventArgs e) => this.Report("Menu requested");

        private void OnMenuItemClick (object sender, EventArgs e)
        {
            var item = (PopupMenuItem)sender;
            this.Report(item.IsCheckable ? $"Picked '{item.Text}', now {(item.IsChecked ? "checked" : "unchecked")}" : $"Picked '{item.Text}'");

            if (item == m_openItem)
            {
                ShowMainWindow();
            }
            else if (item == m_quitItem)
            {
                NSApplication.SharedApplication.Terminate(AppDelegate.MainWindow);
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void ShowMainWindow ()
        {
            NSApplication.SharedApplication.Activate();
            AppDelegate.MainWindow.MakeKeyAndOrderFront(null);
        }

        private void StopMinimizingToTray ()
        {
            m_closeToTray.State = NSCellStateValue.Off;
            AppDelegate.MainWindow.CloseMinimizesToTray = false;
        }

        private void FillMenu ()
        {
            var snooze = new PopupMenuItem("Snooze");
            snooze.Items.Add(this.Listen(new PopupMenuItem("For an hour")));
            snooze.Items.Add(this.Listen(new PopupMenuItem("Until tomorrow")));

            m_trayIcon.MenuItems.Add(this.Listen(m_openItem));
            m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem("Nothing new") { IsEnabled = false }));
            m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem("Sound") { IsCheckable = true, IsChecked = true }));
            m_trayIcon.MenuItems.Add(snooze);
            m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            m_trayIcon.MenuItems.Add(this.Listen(m_quitItem));
        }

        private PopupMenuItem Listen (PopupMenuItem item)
        {
            item.Click += this.OnMenuItemClick;
            return item;
        }

        private void EmptyMenu ()
        {
            foreach (PopupMenuItem item in m_trayIcon.MenuItems)
            {
                item.Click -= this.OnMenuItemClick;
                foreach (PopupMenuItem inner in item.Items)
                {
                    inner.Click -= this.OnMenuItemClick;
                }
            }

            m_trayIcon.MenuItems.Clear();
        }

        private void Report (string what)
        {
            const int kMostEventsListed = 12;
            m_events.Insert(0, $"{DateTime.Now:HH:mm:ss.fff}  {what}");
            if (m_events.Count > kMostEventsListed)
            {
                m_events.RemoveAt(kMostEventsListed);
            }

            m_eventList.StringValue = String.Join("\n", m_events);
        }

        // A template is only its outline, so it takes a shape drawn for the purpose. The app's own icon wouldn't do: a Mac app
        //  icon is a picture on a rounded tile, and would come out as the tile.
        private static NSImage LoadMenuBarPenguin ()
        {
            string path = NSBundle.MainBundle.PathForResource("MenuBarPenguin", "svg");
            return new NSImage(path) { Template = true };
        }

        private static FillStack MakeRow (params NSView[] views)
        {
            var row = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: 8.0);
            foreach (NSView view in views)
            {
                row.Add(view, alignment: eFillStackCrossAlignment.Center);
            }

            return row;
        }
    }
}
