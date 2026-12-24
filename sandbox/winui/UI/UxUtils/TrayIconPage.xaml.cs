namespace AJutShowRoomWinUI.UI.UxUtils
{
    using System;
    using System.Runtime.InteropServices.WindowsRuntime;
    using AJut;
    using AJut.UX;
    using AJut.UX.Controls;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media.Imaging;

    /// <summary>
    /// A tray icon to show, hide and change, with a menu to build, and its events listed as they come
    /// </summary>
    public sealed partial class TrayIconPage : Page
    {
        private TrayIcon? m_trayIcon;
        private int m_count;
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

            this.AddMenuItem(new PopupMenuItem("Open"));
            this.AddMenuItem(new PopupMenuItem("Nothing new") { IsEnabled = false });
            m_trayIcon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            this.AddMenuItem(new PopupMenuItem("Sound") { IsCheckable = true, IsChecked = true });

            var snooze = new PopupMenuItem("Snooze");
            snooze.Items.Add(this.Listen(new PopupMenuItem("For an hour")));
            snooze.Items.Add(this.Listen(new PopupMenuItem("Until tomorrow")));
            m_trayIcon.MenuItems.Add(snooze);
        }

        private void OnUnloaded (object? sender, RoutedEventArgs e)
        {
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

// Draw your own at any time
var bitmap = new RenderTargetBitmap();
await bitmap.RenderAsync(this.CountBadge);
byte[] pixels = (await bitmap.GetPixelsAsync()).ToArray();
m_trayIcon.SetImage(new TrayIconImage(bitmap.PixelWidth, bitmap.PixelHeight, pixels, isPremultiplied: true));

m_trayIcon.Dispose(); // before the app exits";

        // ===========[ Events ]================================================
        private void Show_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.Show();
        private void Hide_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.Hide();

        private async void CountOneMore_OnClick (object? sender, RoutedEventArgs e)
        {
            this.CountText.Text = (++m_count).ToString();
            this.CountBadge.UpdateLayout();

            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(this.CountBadge);
            byte[] pixels = (await bitmap.GetPixelsAsync()).ToArray();

            // Gone if the page was left while it drew
            m_trayIcon?.SetImage(new TrayIconImage(bitmap.PixelWidth, bitmap.PixelHeight, pixels, isPremultiplied: true));
        }

        private void AppIcon_OnClick (object? sender, RoutedEventArgs e)
        {
            m_count = 0;
            this.CountText.Text = "0";
            m_trayIcon?.SetImage();
        }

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

        private void TrayIcon_OnActivated (object? sender, EventArgs<eTrayIconActivation> e) => this.Report($"Activated, by {e.Value}");
        private void TrayIcon_OnMenuRequested (object? sender, EventArgs e) => this.Report("Menu requested");

        private void MenuItem_OnClick (object? sender, EventArgs e)
        {
            var item = (PopupMenuItem)sender!;
            this.Report(item.IsCheckable ? $"Picked '{item.Text}', now {(item.IsChecked ? "checked" : "unchecked")}" : $"Picked '{item.Text}'");
        }

        // ===========[ Helper Methods ]========================================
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
