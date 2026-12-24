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
    using AJut.UX.Controls;

    /// <summary>
    /// A tray icon to show, hide and change, with a menu to build, and its events listed as they come
    /// </summary>
    public partial class TrayIconExample : UserControl
    {
        // A notification icon at 100%, 125%, 150%, 200% and 300%
        private static readonly int[] kIconSizes = { 16, 20, 24, 32, 48 };

        private TrayIcon? m_trayIcon;
        private int m_count;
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

            m_count = 0;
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

// Draw your own at any time, at each size it may be shown at
var bitmap = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
bitmap.Render(visual);
byte[] pixels = new byte[16 * 16 * 4];
bitmap.CopyPixels(pixels, 16 * 4, 0);
m_trayIcon.SetImage(new TrayIconImage(16, 16, pixels, isPremultiplied: true));

m_trayIcon.Dispose(); // before the app exits";

        // ===========[ Events ]================================================
        private void Show_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.Show();
        private void Hide_OnClick (object? sender, RoutedEventArgs e) => m_trayIcon?.Hide();

        private void CountOneMore_OnClick (object? sender, RoutedEventArgs e)
        {
            ++m_count;
            m_trayIcon?.SetImage(kIconSizes.Select(size => DrawCount(m_count, size)).ToArray());
        }

        private void AppIcon_OnClick (object? sender, RoutedEventArgs e)
        {
            m_count = 0;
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

        private static TrayIconImage DrawCount (int count, int size)
        {
            const double kDefaultDpi = 96.0;
            const double kTextHeight = 0.7;
            const int kBytesPerPixel = 4;

            var text = new FormattedText(
                count.ToString(CultureInfo.CurrentCulture),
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
                drawing.DrawEllipse(Brushes.Crimson, null, new Point(radius, radius), radius, radius);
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
