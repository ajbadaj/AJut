namespace AJutShowRoomWinUI.UI.UxUtils
{
    using System;
    using System.Runtime.InteropServices.WindowsRuntime;
    using AJut;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media.Imaging;
    using Windows.Graphics;

    /// <summary>
    /// A tray icon to show, hide and change, with a menu to build, and its events listed as they come
    /// </summary>
    public sealed partial class TrayIconPage : Page
    {
        private readonly PopupMenuItem m_openItem = new PopupMenuItem("Open");
        private readonly PopupMenuItem m_quitItem = new PopupMenuItem("Quit");
        private TrayIcon? m_trayIcon;
        private int m_addedItems;

        // ===========[ Setup/Construction/Teardown ]===========================
        public TrayIconPage ()
        {
            this.InitializeComponent();
            this.Loaded += this.OnLoaded;
            this.Unloaded += this.OnUnloaded;
        }

        private void OnLoaded (object? sender, RoutedEventArgs e)
        {
            if (m_trayIcon != null)
            {
                return;
            }

            m_trayIcon = new TrayIcon { ToolTip = this.ToolTipText.Text };
            m_trayIcon.Activated += this.TrayIcon_OnActivated;
            m_trayIcon.MenuRequested += this.TrayIcon_OnMenuRequested;

            this.AddMenuItem(m_openItem);
            this.AddMenuItem(new PopupMenuItem("Nothing new") { IsEnabled = false });
            m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            this.AddMenuItem(new PopupMenuItem("Sound") { IsCheckable = true, IsChecked = true });

            var snooze = new PopupMenuItem("Snooze");
            snooze.Items.Add(this.Listen(new PopupMenuItem("For an hour")));
            snooze.Items.Add(this.Listen(new PopupMenuItem("Until tomorrow")));
            m_trayIcon.MenuItems.Add(snooze);
            m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            this.AddMenuItem(m_quitItem);
        }

        private void OnUnloaded (object? sender, RoutedEventArgs e) => this.TakeIconAway();

        // The window can't be left closing to an icon that is gone, so that goes back to normal too
        private void TakeIconAway ()
        {
            this.StopMinimizingToTray();
            App.Instance!.Windows.CloseAllChildWindows();
            if (m_trayIcon == null)
            {
                return;
            }

            this.EmptyMenu();
            m_trayIcon.Activated -= this.TrayIcon_OnActivated;
            m_trayIcon.MenuRequested -= this.TrayIcon_OnMenuRequested;
            m_trayIcon.Dispose();
            m_trayIcon = null;
        }

        // ===========[ Properties ]============================================
        public string TrayIconCode { get; } =
@"m_trayIcon = new TrayIcon { ToolTip = ""AJut Showroom"" };
m_trayIcon.Activated += this.TrayIcon_OnActivated;         // a click, Space or Enter
m_trayIcon.MenuRequested += this.TrayIcon_OnMenuRequested; // just before the menu opens

var quit = new PopupMenuItem(""Quit"");
quit.Click += this.Quit_OnClick;
m_trayIcon.MenuItems.Add(quit);
m_trayIcon.Show();

// A small count over the icon. 0 takes it off.
m_trayIcon.BadgeCount = 3;
m_trayIcon.BadgeColor = ColorArgb.FromRgb(0x1F, 0x6F, 0xD6); // red unless you say

// Draw your own at any time
var bitmap = new RenderTargetBitmap();
await bitmap.RenderAsync(this.DrawnImage);
byte[] pixels = (await bitmap.GetPixelsAsync()).ToArray();
m_trayIcon.SetImage(new TrayIconImage(bitmap.PixelWidth, bitmap.PixelHeight, pixels, isPremultiplied: true));

// Closing the window leaves the app running with its icon
window.SetCloseMinimizesToTray(true);
window.AppWindow.Show();    // when the icon is clicked
window.Activate();
Application.Current.Exit(); // from the menu's Quit

m_trayIcon.Dispose(); // before the app exits";

        // ===========[ Events ]================================================
        private void Show_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.Show();

        private void Hide_OnClick (object? sender, RoutedEventArgs e)
        {
            this.StopMinimizingToTray();
            m_trayIcon?.Hide();
        }

        private void CloseToTrayCheck_OnClick (object? sender, RoutedEventArgs e)
        {
            bool closeToTray = this.CloseToTrayCheck.IsChecked == true;
            if (closeToTray)
            {
                m_trayIcon?.Show();
            }

            App.Instance!.MainWindow.SetCloseMinimizesToTray(closeToTray);
        }

        private void MinimizeToTrayNow_OnClick (object? sender, RoutedEventArgs e)
        {
            m_trayIcon?.Show();
            App.Instance!.MainWindow.MinimizeToTray();
        }

        private void OpenToolWindow_OnClick (object? sender, RoutedEventArgs e)
        {
            const int kToolWindowWidth = 480;
            const int kToolWindowHeight = 240;
            var toolWindow = new Window
            {
                Title = "Tool window",
                Content = new TextBlock { Text = "Minimize the main window to the tray and this goes with it. Bring it back and this comes back too.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16) },
            };

            toolWindow.AppWindow.Resize(new SizeInt32(kToolWindowWidth, kToolWindowHeight));
            App.Instance!.Windows.Track(toolWindow);
        }

        private void CountOneMore_OnClick (object? sender, RoutedEventArgs e)
        {
            if (m_trayIcon != null)
            {
                ++m_trayIcon.BadgeCount;
            }
        }

        private void ClearCount_OnClick (object? sender, RoutedEventArgs e)
        {
            if (m_trayIcon != null)
            {
                m_trayIcon.BadgeCount = 0;
            }
        }

        private void OtherColor_OnClick (object? sender, RoutedEventArgs e)
        {
            if (m_trayIcon != null)
            {
                m_trayIcon.BadgeColor = (m_trayIcon.BadgeColor == null) ? ColorArgb.FromRgb(0x1F, 0x6F, 0xD6) : null;
            }
        }

        private async void DrawnImage_OnClick (object? sender, RoutedEventArgs e)
        {
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(this.DrawnImage);
            byte[] pixels = (await bitmap.GetPixelsAsync()).ToArray();

            // Gone if the page was left while it drew
            m_trayIcon?.SetImage(new TrayIconImage(bitmap.PixelWidth, bitmap.PixelHeight, pixels, isPremultiplied: true));
        }

        private void AppIcon_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.SetImage();

        private void ToolTipText_OnTextChanged (object? sender, TextChangedEventArgs e)
        {
            if (m_trayIcon != null)
            {
                m_trayIcon.ToolTip = this.ToolTipText.Text;
            }
        }

        private void AddItem_OnClick (object? sender, RoutedEventArgs e) => this.AddMenuItem(new PopupMenuItem($"Added item {++m_addedItems}"));
        private void AddSeparator_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.MenuItems.Add(PopupMenuItem.CreateSeparator());
        private void EmptyMenu_OnClick (object? sender, RoutedEventArgs e) => this.EmptyMenu();

        private void TrayIcon_OnActivated (object? sender, EventArgs<eTrayIconActivation> e)
        {
            this.Report($"Activated, by {e.Value}");
            ShowMainWindow();
        }

        private void TrayIcon_OnMenuRequested (object? sender, EventArgs e) => this.Report("Menu requested");

        private void MenuItem_OnClick (object? sender, EventArgs e)
        {
            var item = (PopupMenuItem)sender!;
            this.Report(item.IsCheckable ? $"Picked '{item.Text}', now {(item.IsChecked ? "checked" : "unchecked")}" : $"Picked '{item.Text}'");

            if (item == m_openItem)
            {
                ShowMainWindow();
            }
            else if (item == m_quitItem)
            {
                this.TakeIconAway();
                App.Instance!.Exit();
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void ShowMainWindow ()
        {
            App.Instance!.MainWindow.AppWindow.Show();
            App.Instance!.MainWindow.Activate();
        }

        private void StopMinimizingToTray ()
        {
            this.CloseToTrayCheck.IsChecked = false;
            App.Instance!.MainWindow.SetCloseMinimizesToTray(false);
        }

        private void Report (string what)
        {
            const int kMostEventsListed = 50;
            this.EventList.Items.Insert(0, $"{DateTime.Now:HH:mm:ss.fff}  {what}");
            if (this.EventList.Items.Count > kMostEventsListed)
            {
                this.EventList.Items.RemoveAt(kMostEventsListed);
            }
        }

        private void AddMenuItem (PopupMenuItem item) => m_trayIcon?.MenuItems.Add(this.Listen(item));

        private PopupMenuItem Listen (PopupMenuItem item)
        {
            item.Click += this.MenuItem_OnClick;
            return item;
        }

        private void EmptyMenu ()
        {
            if (m_trayIcon == null)
            {
                return;
            }

            foreach (PopupMenuItem item in m_trayIcon.MenuItems)
            {
                item.Click -= this.MenuItem_OnClick;
                foreach (PopupMenuItem inner in item.Items)
                {
                    inner.Click -= this.MenuItem_OnClick;
                }
            }

            m_trayIcon.MenuItems.Clear();
        }
    }
}
