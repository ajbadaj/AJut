namespace AJutShowRoomAppKit.UI.Utilities
{
    using System;
    using System.Collections.Generic;
    using AJut;
    using AJut.UX;
    using AJut.UX.Controls;
    using AppKit;
    using CoreGraphics;
    using Foundation;

    // A menu bar icon to show, hide and change, with a menu to build, and its events listed as they come. Leaving the page
    // takes the icon away.
    public sealed class TrayIconPage : ShowroomPage
    {
        private readonly List<string> m_events = new List<string>();
        private readonly NSTextField m_eventList = ShowroomStyle.Understated("(nothing yet)");
        private readonly TrayIcon m_trayIcon;
        private readonly AJutButton m_show;
        private readonly AJutButton m_hide;
        private readonly AJutButton m_countOneMore;
        private readonly AJutButton m_appIcon;
        private readonly AJutButton m_addItem;
        private readonly AJutButton m_addSeparator;
        private readonly AJutButton m_emptyMenu;
        private int m_count;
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

            this.AddHeading("Image");
            this.AddText("The count is a template image, so the menu bar draws it in its own color, light or dark.");
            m_countOneMore = new AJutButton { Title = "Count one more" };
            m_countOneMore.Activated += this.OnCountOneMoreActivated;
            m_appIcon = new AJutButton { Title = "Back to the app's icon" };
            m_appIcon.Activated += this.OnAppIconActivated;
            this.AddDemo(MakeRow(m_countOneMore, m_appIcon), eFillStackCrossAlignment.Start);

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

// SetImage takes pixels, the same as on Windows. An NSImage can be a template too.
m_trayIcon.NativeImage = new NSImage(...) { Template = true };

m_trayIcon.Dispose();"
            );
        }

        protected override void OnTeardown ()
        {
            m_show.Activated -= this.OnShowActivated;
            m_hide.Activated -= this.OnHideActivated;
            m_countOneMore.Activated -= this.OnCountOneMoreActivated;
            m_appIcon.Activated -= this.OnAppIconActivated;
            m_addItem.Activated -= this.OnAddItemActivated;
            m_addSeparator.Activated -= this.OnAddSeparatorActivated;
            m_emptyMenu.Activated -= this.OnEmptyMenuActivated;

            this.EmptyMenu();
            m_trayIcon.Activated -= this.OnTrayIconActivated;
            m_trayIcon.MenuRequested -= this.OnTrayIconMenuRequested;
            m_trayIcon.Dispose();
        }

        // ===========[ Events ]================================================
        private void OnShowActivated (object sender, EventArgs e) => m_trayIcon.Show();
        private void OnHideActivated (object sender, EventArgs e) => m_trayIcon.Hide();
        private void OnCountOneMoreActivated (object sender, EventArgs e) => m_trayIcon.NativeImage = DrawCount(++m_count);

        private void OnAppIconActivated (object sender, EventArgs e)
        {
            m_count = 0;
            m_trayIcon.NativeImage = null;
        }

        private void OnAddItemActivated (object sender, EventArgs e) => m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem($"Added item {++m_addedItems}")));
        private void OnAddSeparatorActivated (object sender, EventArgs e) => m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
        private void OnEmptyMenuActivated (object sender, EventArgs e) => this.EmptyMenu();

        private void OnTrayIconActivated (object sender, EventArgs<eTrayIconActivation> e) => this.Report($"Activated, by {e.Value}");
        private void OnTrayIconMenuRequested (object sender, EventArgs e) => this.Report("Menu requested");

        private void OnMenuItemClick (object sender, EventArgs e)
        {
            var item = (PopupMenuItem)sender;
            this.Report(item.IsCheckable ? $"Picked '{item.Text}', now {(item.IsChecked ? "checked" : "unchecked")}" : $"Picked '{item.Text}'");
        }

        // ===========[ Helper Methods ]========================================
        private void FillMenu ()
        {
            var snooze = new PopupMenuItem("Snooze");
            snooze.Items.Add(this.Listen(new PopupMenuItem("For an hour")));
            snooze.Items.Add(this.Listen(new PopupMenuItem("Until tomorrow")));

            m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem("Open")));
            m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem("Nothing new") { IsEnabled = false }));
            m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            m_trayIcon.MenuItems.Add(this.Listen(new PopupMenuItem("Sound") { IsCheckable = true, IsChecked = true }));
            m_trayIcon.MenuItems.Add(snooze);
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

        // Black on clear, since a template image is only its alpha
        private static NSImage DrawCount (int count)
        {
            const double kIconHeight = 18.0;
            const double kFontSize = 14.0;

            var text = new NSAttributedString(
                count.ToString(),
                new NSStringAttributes { Font = NSFont.BoldSystemFontOfSize((nfloat)kFontSize), ForegroundColor = NSColor.Black }
            );
            CGSize textSize = text.Size;
            NSImage image = NSImage.ImageWithSize(new CGSize(textSize.Width, kIconHeight), false, _Draw);
            image.Template = true;
            return image;

            bool _Draw (CGRect rect)
            {
                text.DrawAtPoint(new CGPoint(0, (rect.Height - textSize.Height) / 2));
                return true;
            }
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
