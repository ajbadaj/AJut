namespace AJut.UX
{
    using System;
    using System.Runtime.ExceptionServices;
    using System.Runtime.Versioning;
    using System.Threading;
    using AJut.UX.Controls;

    /// <summary>
    /// What WPF's and WinUI3's TrayIcon share: the icon in the Windows notification area. See the top of the class for how
    /// it works and why.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public abstract class WindowsTrayIconBase : TrayIconBase
    {
        // ------ How a notification icon works, and what each part here is for
        //
        // * Shell_NotifyIcon puts an icon in the taskbar, and the taskbar sends that icon's events, as a message the app
        //   picks, to a window the app names. So there is a hidden window here. It is made on the UI thread, and WPF's and
        //   WinUI3's message loops hand every window of their thread its messages, so the events come in on the UI thread
        //   with no toolkit involved.
        // * The window is a hidden top level one, never a message-only one (HWND_MESSAGE), which "does not receive broadcast
        //   messages". When Explorer restarts, the new taskbar is empty, and Windows broadcasts "TaskbarCreated" for apps to
        //   put their icons back. Windows 10 and later broadcast it on a change of the primary display's scale as well, when
        //   the icon may still be there, so an add that fails is tried as a change.
        // * The events asked for are NOTIFYICON_VERSION_4's, which say mouse, keyboard or menu, and where. Windows forgets
        //   the version when the icon goes, so it is set again after every add.
        // * The icon is known by its window and a number rather than by a GUID. Windows ties a GUID to the path of the exe
        //   that first used it, and a packaged app's path changes with every update.
        // * An event is posted to the window again and acted on when that comes round. The taskbar sends some of its
        //   messages rather than posting them, and while a sent message is being handled COM refuses calls out to other
        //   processes, which an app opening a window may well make.
        // * Nothing may be thrown back across into Windows, so what an app's handler throws is caught, and thrown again from
        //   the UI thread's SynchronizationContext, where it goes the way of any other exception in the app's code.
        //
        // https://learn.microsoft.com/windows/win32/api/shellapi/nf-shellapi-shell_notifyiconw
        // https://learn.microsoft.com/windows/win32/shell/taskbar (Taskbar creation notification)
        // https://learn.microsoft.com/windows/win32/winmsg/window-features (Message-only windows)

        internal const uint kWmClose = 0x0010;
        internal const uint kWmContextMenu = 0x007B;
        internal const uint kWmDpiChanged = 0x02E0;
        internal const uint kNinSelect = 0x0400;
        internal const uint kNinKeySelect = 0x0401;

        // Both in the range Windows leaves to an app for its own windows, from WM_APP (0x8000)
        internal const uint kIconEventMessage = 0x8001;
        internal const uint kPostedEventMessage = 0x8002;

        /// <summary>The most characters Windows keeps of a tooltip: its 128, less the null at the end</summary>
        internal const int kLongestToolTip = 127;

        // Each icon has a window of its own, so they can all have the same number
        private const uint kIconId = 1;

        private readonly IWindowsTrayShell m_shell;
        private nint m_window;
        private nint m_icon;
        private int m_iconSize;
        private bool m_isInTray;
        private bool m_isMenuOpen;
        private long? m_lastKeySelect;

        // ===========[ Setup/Construction/Teardown ]===========================
        protected WindowsTrayIconBase () : this(new WindowsTrayShell())
        {
        }

        internal WindowsTrayIconBase (IWindowsTrayShell shell)
        {
            m_shell = shell;
        }

        protected override void OnDispose ()
        {
            this.TakeOut();
            if (m_window != IntPtr.Zero)
            {
                m_shell.DestroyMessageWindow(m_window);
                m_window = IntPtr.Zero;
            }

            this.ReplaceIcon(IntPtr.Zero);
        }

        // ===========[ TrayIconBase Implementations ]==========================
        protected override void OnShow () => this.PutIn();
        protected override void OnHide () => this.TakeOut();
        protected override void OnToolTipChanged () => this.Update();

        protected override void OnImageChanged ()
        {
            // The next time the icon goes in or changes, it is made from the new image
            m_iconSize = 0;
            this.Update();
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>What the hidden window hands each message to</summary>
        internal bool HandleMessage (uint message, nint wParam, nint lParam)
        {
            // A new taskbar has none of the icons the old one had
            if (message == m_shell.TaskbarCreatedMessage)
            {
                m_isInTray = false;
                if (this.IsShown)
                {
                    this.PutIn();
                }

                return true;
            }

            switch (message)
            {
                case kIconEventMessage:
                    this.QueueEvent(wParam, lParam);
                    return true;

                case kPostedEventMessage:
                    this.ActOnEvent((uint)lParam, LowWordSigned(wParam), HighWordSigned(wParam));
                    return true;

                case kWmDpiChanged:
                    this.Update();
                    return true;

                // Closing an app from outside sends this to all its top level windows. Only Dispose takes this one away.
                case kWmClose:
                    return true;

                default:
                    return false;
            }
        }

        // Under version 4, lParam holds the event in its low word and the icon's number in its high one, and wParam is where
        //  on the screen it happened
        private void QueueEvent (nint wParam, nint lParam)
        {
            const long kKeySelectRepeatWindow = 50;

            uint trayEvent = (uint)(lParam & 0xFFFF);
            switch (trayEvent)
            {
                case kNinSelect:
                case kWmContextMenu:
                    break;

                // Enter sends this twice, back to back, where Space sends it once. OpenJDK's tray icon drops the repeat the
                //  same way (awt_TrayIcon.cpp, WmKeySelect). Nobody presses Enter twice this close together.
                case kNinKeySelect:
                    long now = m_shell.TickCount;
                    bool isRepeat = (m_lastKeySelect != null) && (now - m_lastKeySelect < kKeySelectRepeatWindow);
                    m_lastKeySelect = now;
                    if (isRepeat)
                    {
                        return;
                    }

                    break;

                default:
                    return;
            }

            m_shell.PostToWindow(m_window, kPostedEventMessage, wParam, (nint)trayEvent);
        }

        private void ActOnEvent (uint trayEvent, int x, int y)
        {
            // Hidden since the event was posted
            if (!this.IsShown)
            {
                return;
            }

            try
            {
                switch (trayEvent)
                {
                    case kNinSelect:
                        this.RaiseActivated(eTrayIconActivation.Mouse);
                        break;

                    case kNinKeySelect:
                        this.RaiseActivated(eTrayIconActivation.Keyboard);
                        break;

                    case kWmContextMenu:
                        this.OpenMenu(x, y);
                        break;
                }
            }
            catch (Exception exc)
            {
                ThrowOnUIContext(exc);
            }
        }

        private void OpenMenu (int x, int y)
        {
            // The open menu runs its own message loop, so asking for the menu again while it is open comes in here
            if (m_isMenuOpen)
            {
                return;
            }

            PopupMenuItem? picked;
            m_isMenuOpen = true;
            try
            {
                if (!this.RequestMenu())
                {
                    return;
                }

                var menu = new WindowsTrayMenu(this.MenuItems);
                picked = menu.FindPicked(m_shell.ShowMenu(m_window, menu.Entries, x, y));
            }
            finally
            {
                m_isMenuOpen = false;
            }

            // After the menu has gone, so an item that opens a dialog doesn't open it under its own menu
            picked?.Invoke();
        }

        private static void ThrowOnUIContext (Exception exc)
        {
            SynchronizationContext? uiContext = SynchronizationContext.Current;
            if (uiContext == null)
            {
                Logger.LogError("[TRAY-ICON] A tray icon's event handler threw, and its thread has no SynchronizationContext to throw it on", exc);
                return;
            }

            uiContext.Post(static state => ((ExceptionDispatchInfo)state!).Throw(), ExceptionDispatchInfo.Capture(exc));
        }

        private void PutIn ()
        {
            if (m_window == IntPtr.Zero)
            {
                m_window = m_shell.CreateMessageWindow(this.HandleMessage);
                if (m_window == IntPtr.Zero)
                {
                    return;
                }
            }

            this.RefreshIcon();
            WindowsTrayIconEntry entry = this.BuildEntry();

            // A taskbar that kept the icon through a change of scale refuses the add. So does a busy one that ran out of time
            //  to answer though it did add it, which happens at login. Changing the icon tells those from a real failure.
            m_isInTray = m_shell.Add(entry) || m_shell.Modify(entry);
            if (!m_isInTray)
            {
                Logger.LogInfo("[TRAY-ICON] The taskbar didn't take the icon. It is tried again when the taskbar is next made, or the icon next changes.");
                return;
            }

            if (!m_shell.SetVersion(entry))
            {
                Logger.LogError("[TRAY-ICON] The taskbar didn't take the event version, so the icon's clicks won't be understood");
            }
        }

        private void TakeOut ()
        {
            if (m_isInTray)
            {
                m_shell.Delete(this.BuildEntry());
                m_isInTray = false;
            }
        }

        // Brings the icon in the tray up to date, or tries again to put in one that should be there and isn't
        private void Update ()
        {
            if (!this.IsShown)
            {
                return;
            }

            if (!m_isInTray)
            {
                this.PutIn();
                return;
            }

            this.RefreshIcon();
            if (!m_shell.Modify(this.BuildEntry()))
            {
                Logger.LogInfo("[TRAY-ICON] The taskbar didn't take a change to the icon");
            }
        }

        // Makes the HICON again when the image, or the size the tray draws at, is not what the one held was made for
        private void RefreshIcon ()
        {
            int size = m_shell.GetIconSize();
            if ((m_icon != IntPtr.Zero) && (m_iconSize == size))
            {
                return;
            }

            TrayIconImage? image = TrayIconImage.ChooseFor(this.Images, size);
            nint icon = (image != null) ? m_shell.CreateIcon(image) : IntPtr.Zero;
            if (icon == IntPtr.Zero)
            {
                icon = m_shell.LoadAppIcon(size);
            }

            if (this.BadgeText.Length > 0)
            {
                var badge = new WindowsTrayBadge(this.BadgeText, this.BadgeColor ?? TrayBadge.kDefaultColor, this.BadgeTextColor);
                nint badged = m_shell.CreateBadgedIcon(icon, size, badge);
                if (badged != IntPtr.Zero)
                {
                    m_shell.DestroyIcon(icon);
                    icon = badged;
                }
            }

            this.ReplaceIcon(icon);
            m_iconSize = size;
        }

        // The taskbar keeps a copy of its own, so the one it was given can go as soon as there is another
        private void ReplaceIcon (nint icon)
        {
            if (m_icon != IntPtr.Zero)
            {
                m_shell.DestroyIcon(m_icon);
            }

            m_icon = icon;
        }

        private WindowsTrayIconEntry BuildEntry ()
        {
            string toolTip = this.ToolTip;
            if (toolTip.Length > kLongestToolTip)
            {
                // Never half of a character that takes two
                int length = Char.IsHighSurrogate(toolTip[kLongestToolTip - 1]) ? kLongestToolTip - 1 : kLongestToolTip;
                toolTip = toolTip.Substring(0, length);
            }

            return new WindowsTrayIconEntry(m_window, kIconId, kIconEventMessage, m_icon, toolTip);
        }

        // Screen coordinates are signed: a monitor left of or above the primary one has negative ones
        private static int LowWordSigned (nint value) => unchecked((short)(value & 0xFFFF));
        private static int HighWordSigned (nint value) => unchecked((short)((value >> 16) & 0xFFFF));
    }
}
