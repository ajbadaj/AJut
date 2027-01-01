namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Globalization;
    using System.Threading;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    // ===========[ TrayIconBase ]===============================================
    // An icon in the Windows notification area, or in the Mac's menu bar. Each stack that has one has a TrayIcon class
    // deriving from this (WPF, WinUI3 and AppKit), all with these members, so code that is the same on every stack can hold
    // a TrayIconBase. iOS, Android and Linux have no TrayIcon.
    //
    // It needs no window of the app's, so an app can start with nothing but its icon. Keeping the app running with no window
    // open is the app's side of it: WPF's ShutdownMode, WinUI3's DispatcherShutdownMode, and the Mac app delegate's
    // ApplicationShouldTerminateAfterLastWindowClosed.
    /// <summary>
    /// An icon in the system tray: the notification area on Windows, the menu bar on the Mac. Make it, use it and dispose it
    /// on the UI thread, which is also where its events are raised. Dispose it before the app exits, or Windows leaves the
    /// icon there until the mouse next passes over it.
    /// </summary>
    public abstract class TrayIconBase : IDisposable
    {
        // An app can have a UI thread for each of its windows, each with icons of its own
        private static int g_shownCount;

        private readonly int m_ownerThreadId = Environment.CurrentManagedThreadId;
        private TrayIconImage[] m_images = Array.Empty<TrayIconImage>();
        private string m_toolTip = String.Empty;
        private int m_badgeCount;
        private ColorArgb? m_badgeColor;
        private bool m_isShown;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Takes the icon out of the tray for good. Safe to call more than once.</summary>
        public void Dispose ()
        {
            this.ThrowIfNotOwnerThread();
            if (this.IsDisposed)
            {
                return;
            }

            this.IsShown = false;
            this.IsDisposed = true;
            this.OnDispose();
            GC.SuppressFinalize(this);
        }

        // ===========[ Events ]================================================
        /// <summary>
        /// Raised when the icon is clicked, or picked from the keyboard. Each click of a double click raises it.
        /// </summary>
        public event EventHandler<EventArgs<eTrayIconActivation>>? Activated;

        /// <summary>
        /// Raised when the user asks for the icon's menu (a right click, or the menu key), before <see cref="MenuItems"/> is
        /// read, so this is the place to bring the items up to date
        /// </summary>
        public event EventHandler<EventArgs>? MenuRequested;

        // ===========[ Properties ]============================================
        /// <summary>Whether the app has a tray icon shown (see <see cref="IsShown"/>), whichever it is. Safe from any thread.</summary>
        public static bool IsAnyShown => Volatile.Read(ref g_shownCount) > 0;

        /// <summary>
        /// Whether the icon is meant to be in the tray: true from <see cref="Show"/> to <see cref="Hide"/>. The taskbar may not
        /// be there yet for an app started at login, or for a moment while Windows restarts it, and the icon goes in when it is.
        /// </summary>
        public bool IsShown
        {
            get => m_isShown;
            private set
            {
                if (m_isShown != value)
                {
                    m_isShown = value;
                    Interlocked.Add(ref g_shownCount, value ? 1 : -1);
                }
            }
        }

        /// <summary>
        /// The text shown when the mouse rests on the icon, and what a screen reader calls it. Windows keeps the first 127
        /// characters.
        /// </summary>
        public string ToolTip
        {
            get => m_toolTip;
            set
            {
                this.ThrowIfUnusable();
                string toolTip = value ?? String.Empty;
                if (m_toolTip != toolTip)
                {
                    m_toolTip = toolTip;
                    this.OnToolTipChanged();
                }
            }
        }

        /// <summary>
        /// A count in a small badge over the icon, such as how many messages are unread. Zero, the default, has no badge, and
        /// any more than 9 reads "9+". It is drawn over whichever image the icon has.
        /// </summary>
        public int BadgeCount
        {
            get => m_badgeCount;
            set
            {
                this.ThrowIfUnusable();
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                string before = this.BadgeText;
                m_badgeCount = value;
                if (this.BadgeText != before)
                {
                    this.OnImageChanged();
                }
            }
        }

        /// <summary>
        /// The color of the badge, or null, the default, for red. The count on it is white, or black on a color too light to
        /// read white on.
        /// </summary>
        public ColorArgb? BadgeColor
        {
            get => m_badgeColor;
            set
            {
                this.ThrowIfUnusable();
                if (m_badgeColor != value)
                {
                    m_badgeColor = value;
                    if (m_badgeCount > 0)
                    {
                        this.OnImageChanged();
                    }
                }
            }
        }

        /// <summary>
        /// The icon's menu, shown as the system's own menu, and read each time it opens. With nothing in it no menu opens,
        /// and <see cref="MenuRequested"/> is still raised. On Windows the items' icons are not shown.
        /// </summary>
        public ObservableCollection<PopupMenuItem> MenuItems { get; } = new ObservableCollection<PopupMenuItem>();

        protected bool IsDisposed { get; private set; }

        /// <summary>The color of the count on the badge, which goes by <see cref="BadgeColor"/></summary>
        protected ColorArgb BadgeTextColor
        {
            get
            {
                // The least contrast that large or bold text reads at
                // https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html
                const double kLeastContrast = 3.0;
                ColorArgb white = ColorArgb.FromRgb(Byte.MaxValue, Byte.MaxValue, Byte.MaxValue);
                return ((m_badgeColor == null) || (AJutColorHelper.GetContrastRatio(white, m_badgeColor.Value) >= kLeastContrast))
                    ? white
                    : ColorArgb.FromRgb(0, 0, 0);
            }
        }

        /// <summary>What the badge reads, or empty for no badge</summary>
        protected string BadgeText
        {
            get
            {
                const int kHighestCountShown = 9;
                if (m_badgeCount == 0)
                {
                    return String.Empty;
                }

                return (m_badgeCount > kHighestCountShown) ? $"{kHighestCountShown}+" : m_badgeCount.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>The image at each size it was given in; empty for the app's own icon</summary>
        protected IReadOnlyList<TrayIconImage> Images => m_images;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Puts the icon in the tray. Does nothing when it is already shown.</summary>
        public void Show ()
        {
            this.ThrowIfUnusable();
            if (!this.IsShown)
            {
                this.IsShown = true;
                this.OnShow();
            }
        }

        /// <summary>Takes the icon out of the tray, to be shown again later. Does nothing when it isn't shown.</summary>
        public void Hide ()
        {
            this.ThrowIfUnusable();
            if (this.IsShown)
            {
                this.IsShown = false;
                this.OnHide();
            }
        }

        /// <summary>
        /// Sets the icon's image, at any time. Give the same picture at several sizes and the one nearest the size the tray
        /// draws at is used, chosen again when the display's scale changes: 16 pixels at 100% on Windows, and 32 at 200%. With
        /// none, the app's own icon is shown.
        /// </summary>
        public void SetImage (params TrayIconImage[] sizes)
        {
            this.ThrowIfUnusable();
            ArgumentNullException.ThrowIfNull(sizes);
            if (Array.IndexOf(sizes, null) != -1)
            {
                throw new ArgumentException("An image can't be null", nameof(sizes));
            }

            m_images = (TrayIconImage[])sizes.Clone();
            this.OnImageChanged();
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>Puts the icon in the tray, with the image and tooltip there are now</summary>
        protected abstract void OnShow ();

        /// <summary>Takes the icon out of the tray, keeping whatever showing it again needs</summary>
        protected abstract void OnHide ();

        /// <summary>The tooltip changed. Called whether the icon is shown or not.</summary>
        protected abstract void OnToolTipChanged ();

        /// <summary>The image, or the badge over it, changed. Called whether the icon is shown or not.</summary>
        protected abstract void OnImageChanged ();

        /// <summary>Takes the icon out of the tray if it is in, and lets go of everything. Called once.</summary>
        protected abstract void OnDispose ();

        protected void RaiseActivated (eTrayIconActivation activation)
        {
            this.Activated?.Invoke(this, new EventArgs<eTrayIconActivation>(activation));
        }

        /// <summary>
        /// Raises <see cref="MenuRequested"/>, and says whether there is then a menu to open: the handler can empty the items,
        /// or hide or dispose the icon
        /// </summary>
        protected bool RequestMenu ()
        {
            this.MenuRequested?.Invoke(this, EventArgs.Empty);
            return this.IsShown && (this.MenuItems.Count > 0);
        }

        protected void ThrowIfUnusable ()
        {
            this.ThrowIfNotOwnerThread();
            ObjectDisposedException.ThrowIf(this.IsDisposed, this);
        }

        private void ThrowIfNotOwnerThread ()
        {
            if (Environment.CurrentManagedThreadId != m_ownerThreadId)
            {
                throw new InvalidOperationException("A tray icon can only be used on the thread that made it, which is the UI thread");
            }
        }
    }
}
