namespace AJut.UX
{
    using Microsoft.UI;
    using Microsoft.UI.Windowing;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using System;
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
        }
    }
}
