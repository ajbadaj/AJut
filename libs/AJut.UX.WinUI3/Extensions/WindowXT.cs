namespace AJut.UX
{
    using Microsoft.UI;
    using Microsoft.UI.Windowing;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Window extensions
    /// </summary>
    public static class WindowXT
    {

        // Weak keys on purpose. The removal below happens in Window_OnClosed, which races the very
        // close that this tracking exists to observe - so with a plain Dictionary every window that
        // ever tracked activation stays pinned for the life of the process any time that removal is
        // missed. The delegates themselves target static methods, so they pin nothing.
        private static readonly ConditionalWeakTable<Window, StrongBox<bool>> g_isActivatedTracker = new ConditionalWeakTable<Window, StrongBox<bool>>();

        // Set from MinimizeToTray until the window next shows, whatever shows it. Weak keys for the same reason as above.
        private static readonly ConditionalWeakTable<Window, StrongBox<bool>> g_markedInTray = new ConditionalWeakTable<Window, StrongBox<bool>>();

        private static readonly ConditionalWeakTable<Window, StrongBox<eCloseWithNoTrayIcon>> g_closeWithNoTrayIcon = new ConditionalWeakTable<Window, StrongBox<eCloseWithNoTrayIcon>>();

        // Every one of these three tolerates a null window instead of throwing, and that is
        // deliberate rather than defensive habit. They are extension methods, so a call site reads
        // as `m_owner.IsActivated()` and looks like an ordinary instance call with nothing
        // suggesting a null check is wanted - but the window a control caches is routinely nulled
        // out at close, and input events keep arriving through that teardown. A null key handed to
        // the ConditionalWeakTable throws ArgumentNullException, and when the caller is a WinRT
        // pointer callback that throw takes the whole process down. A window that is not being
        // tracked is not activated, so answering false costs nothing and is the honest answer.

        /// <summary>
        /// Initiates activation tracking if not already active, or updates state if tracking is already active.
        /// A null window is a no-op.
        /// </summary>
        public static void TrackActivation(this Window window, bool isActivated = false)
        {
            if (window == null)
            {
                return;
            }

            if (g_isActivatedTracker.TryGetValue(window, out StrongBox<bool> tracked))
            {
                tracked.Value = isActivated;
                return;
            }

            g_isActivatedTracker.Add(window, new StrongBox<bool>(isActivated));
            window.Activated -= Window_OnActivationChanged;
            window.Activated += Window_OnActivationChanged;
            window.Closed -= Window_OnClosed;
            window.Closed += Window_OnClosed;
        }

        /// <summary>
        /// Is the window currently activated - false for a window that was never tracked, and false for a null window.
        /// </summary>
        public static bool IsActivated(this Window window) => window != null && g_isActivatedTracker.TryGetValue(window, out StrongBox<bool> tracked) && tracked.Value;

        /// <summary>
        /// Is the window currently deactivated - true for a window that was never tracked, and true for a null window.
        /// </summary>
        public static bool IsDeactivated(this Window window) => !window.IsActivated();

        private static void Window_OnClosed (object sender, WindowEventArgs args)
        {
            if (sender is Window window)
            {
                g_isActivatedTracker.Remove(window);
                window.Activated -= Window_OnActivationChanged;
                window.Closed -= Window_OnClosed;
            }
        }

        private static void Window_OnActivationChanged (object sender, WindowActivatedEventArgs args)
        {
            if (sender is not Window window)
            {
                return;
            }

            bool isActivated = args.WindowActivationState != WindowActivationState.Deactivated;
            window.TrackActivation(isActivated);

            // Content has to be null-guarded. Nulling Window.Content is the standard way to release
            // a closing window's page graph, and the window raises Activated (deactivating) on its
            // way out - so this handler routinely runs with Content already gone. Dereferencing it
            // there throws a NullReferenceException inside a WinRT callback, which does not surface
            // as a managed exception: it comes back as E_POINTER (0x80004003) and fails fast the
            // whole process from native windowing code, with nothing in the log.
            if (window.Content?.GetFirstChildOf<Control>() is not Control control)
            {
                return;
            }

            VisualStateManager.GoToState(control, isActivated ? "Normal" : "Inactive", true);
        }

        public static int DetermineActiveDPI(this Window window)
        {
            try
            {
                return NativeMethods.GetDpiForWindow(window.GetHWND());
            }
            catch (Exception ex)
            {
                // Handle the case where the DPI cannot be determined
                Logger.LogError($"Error determining DPI for window: {ex.Message}");
                return 96; // Default DPI value
            }
        }

        public static double DetermineActiveDPIScale(this Window window)
        {
            return window.DetermineActiveDPI() / 96.0; // Assuming 96 DPI is the base scale 
        }

        /// <summary>
        /// The window's state, read from its presenter. A closed window reports <see cref="eWindowState.Unknown"/>.
        /// </summary>
        public static eWindowState GetWindowState (this Window window)
        {
            // AppWindow is null once the window has closed, and anything still holding the window (a deferred
            //  refresh, a consumer's own handler) can ask after that
            AppWindowPresenter windowPresenter = window.AppWindow?.Presenter;
            if (windowPresenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    return eWindowState.Maximized;
                }
                else if (presenter.State == OverlappedPresenterState.Minimized)
                {
                    return eWindowState.Minimized;
                }
                else if (presenter.State == OverlappedPresenterState.Restored)
                {
                    return eWindowState.Restored;
                }
            }
            else if (windowPresenter is FullScreenPresenter)
            {
                return eWindowState.FullScreened;
            }

            return eWindowState.Unknown;
        }

        /// <summary>
        /// Whether the window is using a <see cref="FullScreenPresenter"/>. A closed window reports false.
        /// </summary>
        public static bool IsFullScreened(this Window window)
        {
            // AppWindow is null once the window has closed, same as in GetWindowState
            return window.AppWindow?.Presenter is FullScreenPresenter;
        }

        public static bool EnterFullscreen (this Window window)
        {
            return window.PerformPresenterTask<OverlappedPresenter>((presenter) =>
            {
                window.AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            });
        }

        public static bool ExitFullscreen (this Window window, int? minimmumWidth = null, int? minimumHeight = null)
        {
            window.AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
            return true;
        }

        public static void BringToFront(this Window window)
        {
            window.AppWindow.MoveInZOrderAtTop();
        }

        public static void Hide(this Window window)
        {
            if (window.AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.Minimize();
            }
            else
            {
                window.AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
                if (window.AppWindow.Presenter is OverlappedPresenter newPresenter)
                {
                    newPresenter.Minimize();
                }
            }
        }

        public static void Show(this Window window)
        {
            // Get the AppWindow from a WinUI Window
            if (window.AppWindow.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Minimized)
                {
                    presenter.Restore();
                }    
            }

            window.AppWindow.Show(true);
            window.BringToFront();
        }

        /// <summary>
        /// Whether the user closing the window minimizes it to the tray instead (see <see cref="MinimizeToTray"/>), false by
        /// default. That is its close button, Alt+F4, and Close in its title bar or taskbar menu. The window isn't closing
        /// then, so <see cref="AppWindow.Closing"/> is not raised.
        /// </summary>
        /// <remarks>
        /// The app needs to show a <see cref="TrayIcon"/> first, or the window closes after all (see
        /// <see cref="SetCloseWithNoTrayIcon"/>), and to give a way to quit, which is <see cref="Application.Exit"/>.
        /// <see cref="Window.Close"/>, signing out of Windows, and an installer asking the app to close all still close the
        /// window.
        /// </remarks>
        public static void SetCloseMinimizesToTray (this Window window, bool value)
        {
            if (value)
            {
                UserCloseWatcher.Watch(window);
            }
            else
            {
                UserCloseWatcher.StopWatching(window);
            }
        }

        /// <summary>Whether the user closing the window minimizes it to the tray, as set by <see cref="SetCloseMinimizesToTray"/></summary>
        public static bool GetCloseMinimizesToTray (this Window window) => UserCloseWatcher.IsWatching(window);

        /// <summary>
        /// What the user closing the window does when <see cref="SetCloseMinimizesToTray"/> is on and the app has no
        /// <see cref="TrayIcon"/> shown. The window really closes by default.
        /// </summary>
        public static void SetCloseWithNoTrayIcon (this Window window, eCloseWithNoTrayIcon value)
        {
            g_closeWithNoTrayIcon.AddOrUpdate(window, new StrongBox<eCloseWithNoTrayIcon>(value));
        }

        /// <summary>What closing the window does with no tray icon shown, as set by <see cref="SetCloseWithNoTrayIcon"/></summary>
        public static eCloseWithNoTrayIcon GetCloseWithNoTrayIcon (this Window window)
        {
            return g_closeWithNoTrayIcon.TryGetValue(window, out StrongBox<eCloseWithNoTrayIcon> value) ? value.Value : eCloseWithNoTrayIcon.ClosesWindow;
        }

        /// <summary>
        /// Hides the window and its taskbar button, leaving the app running. The child windows of a <see cref="WindowManager"/>
        /// built around it go with it. Does nothing to a window that isn't shown. (<see cref="Hide"/> is different: it minimizes
        /// the window.)
        /// </summary>
        /// <remarks>
        /// To bring it back, such as when a <see cref="TrayIcon"/> is clicked, call <see cref="AppWindow.Show()"/> and then
        /// <see cref="Window.Activate"/>. A maximized window is still maximized, which OverlappedPresenter.Restore would undo.
        /// </remarks>
        public static void MinimizeToTray (this Window window)
        {
            if (!window.AppWindow.IsVisible)
            {
                return;
            }

            g_markedInTray.AddOrUpdate(window, new StrongBox<bool>(true));
            window.VisibilityChanged -= TrayWindow_OnVisibilityChanged;
            window.VisibilityChanged += TrayWindow_OnVisibilityChanged;
            window.AppWindow.Hide();
        }

        /// <summary>
        /// Whether the window is minimized to the tray: hidden by <see cref="MinimizeToTray"/>, and not shown since. A closed window reports false.
        /// </summary>
        public static bool IsMinimizedToTray (this Window window)
        {
            // AppWindow is null once the window has closed, same as in GetWindowState
            return g_markedInTray.TryGetValue(window, out _) && (window.AppWindow?.IsVisible == false);
        }

        private static void TrayWindow_OnVisibilityChanged (object sender, WindowVisibilityChangedEventArgs args)
        {
            if (args.Visible && (sender is Window window))
            {
                window.VisibilityChanged -= TrayWindow_OnVisibilityChanged;
                g_markedInTray.Remove(window);
            }
        }

        public static nint GetHWND(this Window window)
        {
            return WinRT.Interop.WindowNative.GetWindowHandle(window);
        }
        public static WindowId GetWindowId(this Window window)
        {
            return Win32Interop.GetWindowIdFromWindow(window.GetHWND());
        }

        public static bool PerformPresenterTask<TPresenter> (this Window window, Action<TPresenter> presenterTask)
            where TPresenter : AppWindowPresenter
        {
            if (window.AppWindow.Presenter is TPresenter found)
            {
                presenterTask(found);
                return true;
            }

            return false;
        }

        public static int GetWindowLong (this Window window, int nIndex)
        {
            return NativeMethods.GetWindowLong(window.GetHWND(), nIndex);
        }

        public static void SetWindowLong (this Window window, int nIndex, int dwNewLong)
        {
            NativeMethods.SetWindowLong(window.GetHWND(), nIndex, dwNewLong);
        }

        public static void SetWindowAsFrameless(this Window window)
        {
            window.SetWindowLong(NativeMethods.GWL_STYLE, window.GetWindowLong(NativeMethods.GWL_STYLE) & ~NativeMethods.WS_CAPTION);
        }

        /// <summary>
        /// Sets how see-through the whole window is, from 0 (invisible) to 1 (opaque), clamped. The counterpart to WPF's
        /// Window.Opacity, which WinUI3 does not have: lowering the content's Opacity only dims it against the window's
        /// own opaque background.
        /// </summary>
        public static void SetOpacity (this Window window, double opacity)
        {
            // A whole window fades through the layered window style: once WS_EX_LAYERED is on, the system composes the
            // window with the alpha given to SetLayeredWindowAttributes, whatever drew its content. The style is added
            // once and left on, and going back to 1 is an alpha of 255, which spares the window a restyle each time.
            // https://learn.microsoft.com/windows/win32/winmsg/window-features#layered-windows
            const double kMaxAlpha = 255.0;

            if (window == null)
            {
                return;
            }

            int exStyle = window.GetWindowLong(NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_LAYERED) == 0)
            {
                window.SetWindowLong(NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_LAYERED);
            }

            byte alpha = (byte)Math.Round(Math.Clamp(opacity, 0.0, 1.0) * kMaxAlpha);
            if (!NativeMethods.SetLayeredWindowAttributes(window.GetHWND(), 0, alpha, NativeMethods.LWA_ALPHA))
            {
                Logger.LogInfo($"[WINDOW] Could not set a window's opacity (error {Marshal.GetLastPInvokeError()})");
            }
        }

        /// <summary>Minimizes a window to the tray when the user closes it</summary>
        private sealed class UserCloseWatcher
        {
            // ------ Telling the user's close from everyone else's
            //
            // The close button, Alt+F4, and Close in the title bar and taskbar menus all send the window WM_SYSCOMMAND with
            // SC_CLOSE, and Windows' own handling of that is what then sends WM_CLOSE. Only SC_CLOSE is taken over here.
            //
            // WM_CLOSE is left alone because it is also how another program closes a window. An installer updating the app
            // (the Restart Manager) sends WM_QUERYENDSESSION and WM_ENDSESSION, and then WM_CLOSE if the app is still
            // there. Signing out sends the first two. Hiding on any of those would hold up the update, or the sign out.
            // AppWindow.Closing can't be used for the same reason: it doesn't say which kind of close it was raised for.
            //
            // WinUI3 doesn't pass on a window's messages, so this reads them as a subclass of the window. Windows calls
            // the subclass through a function pointer, so the delegate behind it has to stay alive for as long as the window
            // does, which is what the dictionary is for.
            //
            // https://learn.microsoft.com/windows/win32/menurc/wm-syscommand
            // https://learn.microsoft.com/windows/win32/rstmgr/guidelines-for-applications
            // https://learn.microsoft.com/windows/win32/controls/subclassing-overview
            private const uint kWmNcDestroy = 0x0082;
            private const uint kWmSysCommand = 0x0112;
            private const int kScClose = 0xF060;

            // Windows uses the low four bits of the command for itself
            private const int kSystemCommandMask = 0xFFF0;

            // A window can have several subclasses, told apart by this number and the function
            private const nuint kSubclassId = 1;

            // Only used from the UI threads of the windows in it, and an app can have more than one
            private static readonly Dictionary<Window, UserCloseWatcher> g_watchers = new Dictionary<Window, UserCloseWatcher>();

            private readonly Window m_target;
            private readonly nint m_hwnd;
            private readonly NativeMethods.SubclassProc m_onMessage;

            private UserCloseWatcher (Window target)
            {
                m_target = target;
                m_hwnd = target.GetHWND();
                m_onMessage = this.OnWindowMessage;
            }

            public static bool IsWatching (Window window)
            {
                lock (g_watchers)
                {
                    return g_watchers.ContainsKey(window);
                }
            }

            public static void Watch (Window window)
            {
                lock (g_watchers)
                {
                    if (g_watchers.ContainsKey(window))
                    {
                        return;
                    }

                    var watcher = new UserCloseWatcher(window);
                    if (!NativeMethods.SetWindowSubclass(watcher.m_hwnd, watcher.m_onMessage, kSubclassId, 0))
                    {
                        Logger.LogError("[WINDOW] Could not watch for the user closing a window, so closing it won't minimize it to the tray");
                        return;
                    }

                    g_watchers.Add(window, watcher);
                }
            }

            public static void StopWatching (Window window)
            {
                lock (g_watchers)
                {
                    if (g_watchers.Remove(window, out UserCloseWatcher watcher))
                    {
                        NativeMethods.RemoveWindowSubclass(watcher.m_hwnd, watcher.m_onMessage, kSubclassId);
                    }
                }
            }

            private bool CanMinimizeToTray ()
            {
                if (TrayIconBase.IsAnyShown || (m_target.GetCloseWithNoTrayIcon() == eCloseWithNoTrayIcon.MinimizesToTrayAnyway))
                {
                    return true;
                }

                Logger.LogInfo("[WARNING] A window that minimizes to the tray when closed is really closing, since the app has no tray icon shown. CloseWithNoTrayIcon can change that.");
                return false;
            }

            private nint OnWindowMessage (nint hwnd, uint message, nint wParam, nint lParam, nuint subclassId, nuint data)
            {
                if ((message == kWmSysCommand)
                    && ((wParam & kSystemCommandMask) == kScClose)
                    && this.CanMinimizeToTray())
                {
                    // Nothing may be thrown back across into Windows
                    try
                    {
                        m_target.MinimizeToTray();
                    }
                    catch (Exception exc)
                    {
                        Logger.LogError("[WINDOW] Could not minimize a window to the tray when it was closed", exc);
                    }

                    return 0;
                }

                // The last message a window gets
                if (message == kWmNcDestroy)
                {
                    StopWatching(m_target);
                }

                return NativeMethods.DefSubclassProc(hwnd, message, wParam, lParam);
            }
        }

        internal class NativeMethods
        {
            public const int GWL_STYLE = -16;
            public const int GWL_EXSTYLE = -20;
            public const int WS_CAPTION = 0x00C00000;
            public const int WS_EX_LAYERED = 0x00080000;
            public const uint LWA_ALPHA = 0x00000002;

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetLayeredWindowAttributes (IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);

            [DllImport("user32.dll")]
            public static extern int GetWindowLong (IntPtr hWnd, int nIndex);

            [DllImport("user32.dll")]
            public static extern int SetWindowLong (IntPtr hWnd, int nIndex, int dwNewLong);

            [DllImport("User32.dll")]
            public static extern int GetDpiForWindow (IntPtr hwnd);

            public delegate nint SubclassProc (nint hWnd, uint uMsg, nint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData);

            [DllImport("comctl32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetWindowSubclass (nint hWnd, SubclassProc pfnSubclass, nuint uIdSubclass, nuint dwRefData);

            [DllImport("comctl32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool RemoveWindowSubclass (nint hWnd, SubclassProc pfnSubclass, nuint uIdSubclass);

            [DllImport("comctl32.dll")]
            public static extern nint DefSubclassProc (nint hWnd, uint uMsg, nint wParam, nint lParam);
        }
    }
}
