namespace AJut.UX
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Windows;
    using System.Windows.Input;
    using System.Windows.Interop;
    using AJut.Storage;

    public static class WindowXT
    {
        private static readonly APUtilsRegistrationHelper APUtils = new APUtilsRegistrationHelper(typeof(WindowXT));

        // Set from MinimizeToTray until the window next shows, whatever shows it
        private static readonly DependencyProperty IsMarkedInTrayProperty = APUtils.Register(GetIsMarkedInTray, SetIsMarkedInTray);
        private static bool GetIsMarkedInTray (DependencyObject obj) => (bool)obj.GetValue(IsMarkedInTrayProperty);
        private static void SetIsMarkedInTray (DependencyObject obj, bool value) => obj.SetValue(IsMarkedInTrayProperty, value);

        /// <summary>
        /// Hides the window and its taskbar button, leaving the app running. The child windows of a <see cref="WindowManager"/>
        /// built around it go with it. Does nothing to a window that isn't shown.
        /// </summary>
        /// <remarks>
        /// To bring it back, such as when a <see cref="TrayIcon"/> is clicked, call <see cref="Window.Show"/> and then
        /// <see cref="Window.Activate"/>. A maximized window is still maximized. Don't use
        /// <see cref="SystemCommands.RestoreWindow"/>: WPF doesn't hear of it for a hidden window, and the window comes up empty.
        /// </remarks>
        public static void MinimizeToTray (this Window window)
        {
            if (!window.IsVisible)
            {
                return;
            }

            SetIsMarkedInTray(window, true);
            window.IsVisibleChanged -= TrayWindow_OnIsVisibleChanged;
            window.IsVisibleChanged += TrayWindow_OnIsVisibleChanged;
            window.Hide();
        }

        /// <summary>Whether the window is minimized to the tray: hidden by <see cref="MinimizeToTray"/>, and not shown since</summary>
        public static bool IsMinimizedToTray (this Window window) => GetIsMarkedInTray(window) && !window.IsVisible;

        private static void TrayWindow_OnIsVisibleChanged (object sender, DependencyPropertyChangedEventArgs e)
        {
            if ((bool)e.NewValue)
            {
                var window = (Window)sender;
                window.IsVisibleChanged -= TrayWindow_OnIsVisibleChanged;
                SetIsMarkedInTray(window, false);

                // It can go to the tray while it is minimized, by Close in the taskbar's menu, and WPF shows it again as it
                //  was. Nobody brings a window back to see it minimized. Setting WindowState would lose whether it was
                //  maximized before that.
                if (window.WindowState == WindowState.Minimized)
                {
                    SystemCommands.RestoreWindow(window);
                }
            }
        }

        public static IntPtr GetHwnd (this DependencyObject src)
        {
            try
            {
                Window w = Window.GetWindow(src);
                if (w == null)
                {
                    return IntPtr.Zero;
                }

                var wih = new WindowInteropHelper(w);
                return wih.Handle;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        public static async Task<bool> AsyncDragMove (this Window window, eCoreMouseButton dragMouseButton = eCoreMouseButton.Primary, Action onMove = null)
        {
            return await window.AsyncDragMove(CancellationToken.None, dragMouseButton, onMove).ConfigureAwait(false);
        }

        public static async Task<bool> AsyncDragMove (this Window window, CancellationToken cancellor, eCoreMouseButton dragMouseButton = eCoreMouseButton.Primary, Action onMove = null)
        {
            TaskCompletionSource taskCompletion = new TaskCompletionSource();

            if (MouseXT.GetButtonState(dragMouseButton) == MouseButtonState.Released)
            {
                return false;
            }

            Result<InputDeviceCaptureTracker> result = Mouse.PrimaryDevice.EngageSelfReleasingCaptureFor(window);
            if (!result)
            {
                Logger.LogError(result.GetErrorReport());
                return false;
            }
            result.Value.RegisterActionWhenCaptureIsComplete(() => taskCompletion.TrySetResult());

            Vector startOffset = (Vector)Mouse.PrimaryDevice.GetPosition(window);
            window.MouseMove += _OnMouseMove;

            try
            {
                cancellor.Register(() => taskCompletion.TrySetCanceled());
                await taskCompletion.Task;
            }
            finally
            {
                window.MouseMove -= _OnMouseMove;
                result.Value.Dispose();
            }

            return true;

            void _OnMouseMove (object _sender, MouseEventArgs _e)
            {
                // Unfortunately, if a new window pops up while dragging and takes focus, or the user iniates
                //  window's interactive screenshotting (windowskey + shift + s)
                if (Mouse.PrimaryDevice.Captured == null)
                {
                    taskCompletion.TrySetResult();
                    return;
                }

                var offset = (Vector)Mouse.PrimaryDevice.GetPosition(window) - startOffset;
                window.Left += offset.X;
                window.Top += offset.Y;
                onMove?.Invoke();
            }
        }

        public static async Task<bool> AsyncDragMoveWindow (this DependencyObject src, eCoreMouseButton dragMouseButton = eCoreMouseButton.Primary, Action onMove = null)
        {
            return await src.AsyncDragMoveWindow(CancellationToken.None, dragMouseButton, onMove).ConfigureAwait(false);
        }

        public static async Task<bool> AsyncDragMoveWindow (this DependencyObject src, CancellationToken cancellor, eCoreMouseButton dragMouseButton = eCoreMouseButton.Primary, Action onMove = null)
        {
            var window = Window.GetWindow(src);
            if (window != null)
            {
                return await window.AsyncDragMove(cancellor, dragMouseButton, onMove).ConfigureAwait(false);
            }

            return false;
        }
    }
}