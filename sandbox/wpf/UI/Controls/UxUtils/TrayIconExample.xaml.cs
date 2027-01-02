namespace TheAJutShowRoom.UI.Controls.UxUtils
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using AJut;
    using AJut.UX;
    using AJut.UX.AttachedProperties;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    /// <summary>
    /// A tray icon to show, hide and change, with a menu to build, and its events listed as they come
    /// </summary>
    public partial class TrayIconExample : UserControl
    {
        // A notification icon at 100%, 125%, 150%, 200% and 300%
        private static readonly int[] kIconSizes = { 16, 20, 24, 32, 48 };

        private readonly PopupMenuItem m_openItem = new PopupMenuItem("Open");
        private readonly PopupMenuItem m_quitItem = new PopupMenuItem("Quit");
        private TrayIcon? m_trayIcon;
        private WindowManager? m_windows;
        private int m_addedItems;

        // ===========[ Setup/Construction/Teardown ]===========================
        public TrayIconExample ()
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
            m_windows?.CloseAllChildWindows();
            m_windows?.Dispose();
            m_windows = null;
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

// Draw your own at any time, at each size it may be shown at
var bitmap = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
bitmap.Render(visual);
byte[] pixels = new byte[16 * 16 * 4];
bitmap.CopyPixels(pixels, 16 * 4, 0);
m_trayIcon.SetImage(new TrayIconImage(16, 16, pixels, isPremultiplied: true));

// Closing the window leaves the app running with its icon. Or in the window's XAML: ajutap:WindowXTA.CloseMinimizesToTray=""True""
WindowXTA.SetCloseMinimizesToTray(window, true);
window.Show();                      // when the icon is clicked
window.Activate();
Application.Current.Shutdown();     // from the menu's Quit

// A button for it in the window's own button strip
<ajut:WindowChromeButtonStrip AllowMinimizeToTray=""True""/>

m_trayIcon.Dispose(); // before the app exits";

        // ===========[ Events ]================================================
        private void Show_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.Show();

        // The button stays in the strip, disabled until the icon is shown again
        private void Hide_OnClick (object? sender, RoutedEventArgs e)
        {
            this.CloseToTrayCheck.IsChecked = false;
            WindowXTA.SetCloseMinimizesToTray(Application.Current.MainWindow, false);
            m_trayIcon?.Hide();
        }

        private void TrayCheck_OnClick (object? sender, RoutedEventArgs e)
        {
            bool closeToTray = this.CloseToTrayCheck.IsChecked == true;
            bool showButton = this.TrayButtonCheck.IsChecked == true;
            if (closeToTray || showButton)
            {
                m_trayIcon?.Show();
            }

            WindowXTA.SetCloseMinimizesToTray(Application.Current.MainWindow, closeToTray);
            ((App)Application.Current).ShowMinimizeToTrayButton = showButton;
        }

        private void MinimizeToTrayNow_OnClick (object? sender, RoutedEventArgs e)
        {
            m_trayIcon?.Show();
            Application.Current.MainWindow.MinimizeToTray();
        }

        private void OpenToolWindow_OnClick (object? sender, RoutedEventArgs e)
        {
            m_windows ??= new WindowManager(Application.Current.MainWindow);
            m_windows.Track(new Window
            {
                Title = "Tool window",
                Width = 360,
                Height = 200,
                Content = new TextBlock { Text = "Minimize the main window to the tray and this goes with it. Bring it back and this comes back too.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16) },
            });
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

        private void DrawnImage_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.SetImage(kIconSizes.Select(DrawLetter).ToArray());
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
                Application.Current.Shutdown();
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void ShowMainWindow ()
        {
            Application.Current.MainWindow.Show();
            Application.Current.MainWindow.Activate();
        }

        private void StopMinimizingToTray ()
        {
            this.CloseToTrayCheck.IsChecked = false;
            this.TrayButtonCheck.IsChecked = false;

            // Either can be gone when the page unloads because the app is closing
            if (Application.Current is App app)
            {
                app.ShowMinimizeToTrayButton = false;
                if (app.MainWindow is Window window)
                {
                    WindowXTA.SetCloseMinimizesToTray(window, false);
                }
            }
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

        private static TrayIconImage DrawLetter (int size)
        {
            const double kDefaultDpi = 96.0;
            const double kTextHeight = 0.7;
            const int kBytesPerPixel = 4;

            var text = new FormattedText(
                "A",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                size * kTextHeight,
                Brushes.White,
                1.0
            );

            var visual = new DrawingVisual();
            using (DrawingContext drawing = visual.RenderOpen())
            {
                double radius = size / 2.0;
                drawing.DrawEllipse(Brushes.SteelBlue, null, new Point(radius, radius), radius, radius);
                drawing.DrawText(text, new Point(radius - (text.Width / 2.0), radius - (text.Height / 2.0)));
            }

            var bitmap = new RenderTargetBitmap(size, size, kDefaultDpi, kDefaultDpi, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var pixels = new byte[size * size * kBytesPerPixel];
            bitmap.CopyPixels(pixels, size * kBytesPerPixel, 0);
            return new TrayIconImage(size, size, pixels, isPremultiplied: true);
        }
    }
}
