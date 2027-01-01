namespace AJut.UX.AttachedProperties
{
    using System;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Interop;

    /// <summary>
    /// Extension attached properties for windows
    /// </summary>
    public static class WindowXTA
    {
        private static readonly APUtilsRegistrationHelper APUtils = new APUtilsRegistrationHelper(typeof(WindowXTA));

        public static RoutedUICommand ToggleFullscreenCommand = new RoutedUICommand("Toggle Fullscreen", nameof(ToggleFullscreenCommand), typeof(WindowXT), new InputGestureCollection(new[] { new KeyGesture(Key.F11) }));

        /// <summary>Minimizes the window to the tray (see <see cref="WindowXT.MinimizeToTray"/>). A <see cref="Controls.WindowChromeButtonStrip"/> with AllowMinimizeToTray on handles it.</summary>
        public static RoutedUICommand MinimizeToTrayCommand = new RoutedUICommand("Minimize To Tray", nameof(MinimizeToTrayCommand), typeof(WindowXTA));

        #region IsFullscreen
        public static DependencyProperty IsFullscreenProperty = APUtils.Register(GetIsFullscreen, SetIsFullscreen, HandleIsFullscreenChanged);
        public static bool GetIsFullscreen (DependencyObject obj) => (bool)obj.GetValue(IsFullscreenProperty);
        public static void SetIsFullscreen (DependencyObject obj, bool value) => obj.SetValue(IsFullscreenProperty, value);
        public static void ToggleIsFullscreen (Window window)
        {
            SetIsFullscreen(window, !GetIsFullscreen(window));
        }

        private static void HandleIsFullscreenChanged (DependencyObject d, DependencyPropertyChangedEventArgs<bool> e)
        {
            if (!(d is Window window))
            {
                return;
            }

            if (e.NewValue)
            {
                var tracker = new FullscreenWatcher(window);
                SetFullscreenInspectorAttachment(window, tracker);

                // Normal first as maximize definitely needs to happen after windowstyle=none
                //  if it's already maximized that would break this
                window.SetCurrentValue(Window.WindowStateProperty, WindowState.Normal);
                window.SetCurrentValue(Window.WindowStyleProperty, WindowStyle.None);
                window.SetCurrentValue(Window.WindowStateProperty, WindowState.Maximized);

                // Force topmost by changing it (false first gurantees change)
                window.SetCurrentValue(Window.TopmostProperty, false);
                window.SetCurrentValue(Window.TopmostProperty, true);

                // Update the window's margin
                tracker.SetRootMargin(GetFullscreenRootElementMargin(window));
                tracker.SetRootBorderThickness(GetFullscreenRootElementBorderThickness(window));

                tracker.WatchForStateChangeAndExitFullscreen();
            }
            else
            {
                var tracker = GetFullscreenInspectorAttachment(window);

                // Check if the tracker exists, if it 
                if (tracker != null)
                {
                    tracker.Dispose();
                    SetFullscreenInspectorAttachment(window, null);
                }
            }
        }

        private static DependencyProperty FullscreenInspectorAttachmentProperty = APUtils.Register(GetFullscreenInspectorAttachment, SetFullscreenInspectorAttachment);
        private static FullscreenWatcher GetFullscreenInspectorAttachment (DependencyObject obj) => (FullscreenWatcher)obj.GetValue(FullscreenInspectorAttachmentProperty);
        private static void SetFullscreenInspectorAttachment (DependencyObject obj, FullscreenWatcher value) => obj.SetValue(FullscreenInspectorAttachmentProperty, value);

        #endregion // IsFullscreen

        #region FixMaximizeAsFullscreenIssue
        public static DependencyProperty FixMaximizeAsFullscreenIssueProperty = APUtils.Register(GetFixMaximizeAsFullscreenIssue, SetFixMaximizeAsFullscreenIssue, HandleFixMaximizeAsFullscreenIssueChanged);
        public static bool GetFixMaximizeAsFullscreenIssue (DependencyObject obj) => (bool)obj.GetValue(FixMaximizeAsFullscreenIssueProperty);
        public static void SetFixMaximizeAsFullscreenIssue (DependencyObject obj, bool value) => obj.SetValue(FixMaximizeAsFullscreenIssueProperty, value);

        private static DependencyPropertyKey WindowMaxFixerInspectorAttachmentPropertyKey = APUtils.RegisterReadOnly(GetWindowMaxFixerInspectorAttachment, SetWindowMaxFixerInspectorAttachment);
        public static DependencyProperty WindowMaxFixerInspectorAttachmentProperty = WindowMaxFixerInspectorAttachmentPropertyKey.DependencyProperty;
        private static WindowMaximizeFixerTracker GetWindowMaxFixerInspectorAttachment (DependencyObject obj) => (WindowMaximizeFixerTracker)obj.GetValue(WindowMaxFixerInspectorAttachmentProperty);
        private static void SetWindowMaxFixerInspectorAttachment (DependencyObject obj, WindowMaximizeFixerTracker value) => obj.SetValue(WindowMaxFixerInspectorAttachmentPropertyKey, value);

        private static void HandleFixMaximizeAsFullscreenIssueChanged (DependencyObject d, DependencyPropertyChangedEventArgs<bool> e)
        {
            if (!(d is Window window))
            {
                return;
            }

            if (e.NewValue)
            {
                var tracker = new WindowMaximizeFixerTracker(window);
                SetWindowMaxFixerInspectorAttachment(window, tracker);
            }
            else
            {
                var tracker = GetWindowMaxFixerInspectorAttachment(window);

                // Check if the tracker exists, if it 
                if (tracker != null)
                {
                    tracker.Dispose();
                    SetWindowMaxFixerInspectorAttachment(window, null);
                }
            }
        }
        #endregion // Fix Maximize As Fullscreen

        #region CloseMinimizesToTray
        /// <summary>
        /// Whether the user closing the window minimizes it to the tray instead (see <see cref="WindowXT.MinimizeToTray"/>),
        /// false by default. That is its close button, Alt+F4, and Close in its title bar or taskbar menu. The window isn't
        /// closing then, so <see cref="Window.Closing"/> is not raised.
        /// </summary>
        /// <remarks>
        /// The app needs to show a <see cref="TrayIcon"/> first, or the window closes after all (see
        /// <see cref="CloseWithNoTrayIconProperty"/>), and to give a way to quit, which is <see cref="Application.Shutdown()"/>.
        /// <see cref="Window.Close"/>, signing out of Windows, and an installer asking the app to close all still close the
        /// window.
        /// </remarks>
        public static DependencyProperty CloseMinimizesToTrayProperty = APUtils.Register(GetCloseMinimizesToTray, SetCloseMinimizesToTray, HandleCloseMinimizesToTrayChanged);
        public static bool GetCloseMinimizesToTray (DependencyObject obj) => (bool)obj.GetValue(CloseMinimizesToTrayProperty);
        public static void SetCloseMinimizesToTray (DependencyObject obj, bool value) => obj.SetValue(CloseMinimizesToTrayProperty, value);

        private static void HandleCloseMinimizesToTrayChanged (DependencyObject d, DependencyPropertyChangedEventArgs<bool> e)
        {
            if (!(d is Window window))
            {
                return;
            }

            GetUserCloseWatcherAttachment(window)?.Dispose();
            SetUserCloseWatcherAttachment(window, e.NewValue ? new UserCloseWatcher(window) : null);
        }

        /// <summary>Whether a window minimized to the tray could be brought back: by a tray icon, or some other way the app says it has</summary>
        internal static bool HasWayBackFromTray (Window window)
        {
            return TrayIconBase.IsAnyShown || (GetCloseWithNoTrayIcon(window) == eCloseWithNoTrayIcon.MinimizesToTrayAnyway);
        }

        /// <summary>
        /// Whether the user's close is to minimize the window to the tray now, and does so. False when the window is to close.
        /// </summary>
        internal static bool TryMinimizeToTrayOnClose (Window window)
        {
            if (!GetCloseMinimizesToTray(window))
            {
                return false;
            }

            if (!HasWayBackFromTray(window))
            {
                Logger.LogInfo("[WARNING] A window that minimizes to the tray when closed is really closing, since the app has no tray icon shown. CloseWithNoTrayIcon can change that.");
                return false;
            }

            window.MinimizeToTray();
            return true;
        }

        private static DependencyProperty UserCloseWatcherAttachmentProperty = APUtils.Register(GetUserCloseWatcherAttachment, SetUserCloseWatcherAttachment);
        private static UserCloseWatcher GetUserCloseWatcherAttachment (DependencyObject obj) => (UserCloseWatcher)obj.GetValue(UserCloseWatcherAttachmentProperty);
        private static void SetUserCloseWatcherAttachment (DependencyObject obj, UserCloseWatcher value) => obj.SetValue(UserCloseWatcherAttachmentProperty, value);
        #endregion // CloseMinimizesToTray

        #region CloseWithNoTrayIcon
        /// <summary>
        /// What the user closing the window does when <see cref="CloseMinimizesToTrayProperty"/> is on and the app has no
        /// <see cref="TrayIcon"/> shown. The window really closes by default. A <see cref="Controls.WindowChromeButtonStrip"/>'s
        /// minimize to tray button goes by it too, and is disabled with no icon shown unless this is
        /// <see cref="eCloseWithNoTrayIcon.MinimizesToTrayAnyway"/>.
        /// </summary>
        public static DependencyProperty CloseWithNoTrayIconProperty = APUtils.Register(GetCloseWithNoTrayIcon, SetCloseWithNoTrayIcon, HandleCloseWithNoTrayIconChanged);
        public static eCloseWithNoTrayIcon GetCloseWithNoTrayIcon (DependencyObject obj) => (eCloseWithNoTrayIcon)obj.GetValue(CloseWithNoTrayIconProperty);
        public static void SetCloseWithNoTrayIcon (DependencyObject obj, eCloseWithNoTrayIcon value) => obj.SetValue(CloseWithNoTrayIconProperty, value);

        // Whether the strip's minimize to tray button can be pressed goes by this, and WPF only asks again on input
        private static void HandleCloseWithNoTrayIconChanged (DependencyObject d, DependencyPropertyChangedEventArgs<eCloseWithNoTrayIcon> e)
        {
            CommandManager.InvalidateRequerySuggested();
        }
        #endregion // CloseWithNoTrayIcon

        #region Root Element Helpers
        public static DependencyProperty FullscreenRootElementMarginProperty = APUtils.Register(GetFullscreenRootElementMargin, SetFullscreenRootElementMargin, new Thickness(7));
        public static Thickness GetFullscreenRootElementMargin (DependencyObject obj) => (Thickness)obj.GetValue(FullscreenRootElementMarginProperty);
        public static void SetFullscreenRootElementMargin (DependencyObject obj, Thickness value) => obj.SetValue(FullscreenRootElementMarginProperty, value);

        public static DependencyProperty MaximizedRootElementMarginProperty = APUtils.Register(GetMaximizedRootElementMargin, SetMaximizedRootElementMargin, new Thickness(8));
        public static Thickness GetMaximizedRootElementMargin (DependencyObject obj) => (Thickness)obj.GetValue(MaximizedRootElementMarginProperty);
        public static void SetMaximizedRootElementMargin (DependencyObject obj, Thickness value) => obj.SetValue(MaximizedRootElementMarginProperty, value);

        public static DependencyProperty FullscreenRootElementBorderThicknessProperty = APUtils.Register(GetFullscreenRootElementBorderThickness, SetFullscreenRootElementBorderThickness, new Thickness(0.0));
        public static Thickness GetFullscreenRootElementBorderThickness (DependencyObject obj) => (Thickness)obj.GetValue(FullscreenRootElementBorderThicknessProperty);
        public static void SetFullscreenRootElementBorderThickness (DependencyObject obj, Thickness value) => obj.SetValue(FullscreenRootElementBorderThicknessProperty, value);

        public static DependencyProperty MaximizedRootElementBorderThicknessProperty = APUtils.Register(GetMaximizedRootElementBorderThickness, SetMaximizedRootElementBorderThickness, new Thickness(0.0));
        public static Thickness GetMaximizedRootElementBorderThickness (DependencyObject obj) => (Thickness)obj.GetValue(MaximizedRootElementBorderThicknessProperty);
        public static void SetMaximizedRootElementBorderThickness (DependencyObject obj, Thickness value) => obj.SetValue(MaximizedRootElementBorderThicknessProperty, value);
        #endregion

        /// <summary>Minimizes its window to the tray when the user closes it</summary>
        private sealed class UserCloseWatcher : IDisposable
        {
            // ------ Telling the user's close from everyone else's
            //
            // The close button, Alt+F4, and Close in the title bar and taskbar menus all send the window WM_SYSCOMMAND with
            // SC_CLOSE, and Windows' own handling of that is what then sends WM_CLOSE. Only SC_CLOSE is taken over here.
            //
            // WM_CLOSE is left alone because it is also how another program closes a window. An installer updating the app
            // (the Restart Manager) sends WM_QUERYENDSESSION and WM_ENDSESSION, and then WM_CLOSE if the app is still
            // there. Signing out sends the first two. Hiding on any of those would hold up the update, or the sign out.
            // Window.Closing can't be used for the same reason: it is raised for every kind of close, and doesn't say which.
            //
            // https://learn.microsoft.com/windows/win32/menurc/wm-syscommand
            // https://learn.microsoft.com/windows/win32/rstmgr/guidelines-for-applications
            private const int kWmSysCommand = 0x0112;
            private const int kScClose = 0xF060;

            // Windows uses the low four bits of the command for itself
            private const int kSystemCommandMask = 0xFFF0;

            private readonly Window m_target;
            private HwndSource m_source;

            public UserCloseWatcher (Window target)
            {
                m_target = target;
                if (!this.TryHook())
                {
                    m_target.SourceInitialized += this.OnTargetSourceInitialized;
                }
            }

            public void Dispose ()
            {
                m_target.SourceInitialized -= this.OnTargetSourceInitialized;
                m_source?.RemoveHook(this.OnWindowMessage);
                m_source = null;
            }

            private void OnTargetSourceInitialized (object sender, EventArgs e)
            {
                m_target.SourceInitialized -= this.OnTargetSourceInitialized;
                this.TryHook();
            }

            private bool TryHook ()
            {
                IntPtr hwnd = new WindowInteropHelper(m_target).Handle;
                if (hwnd == IntPtr.Zero)
                {
                    return false;
                }

                m_source = HwndSource.FromHwnd(hwnd);
                m_source.AddHook(this.OnWindowMessage);
                return true;
            }

            private IntPtr OnWindowMessage (IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
            {
                if ((message == kWmSysCommand) && ((wParam.ToInt64() & kSystemCommandMask) == kScClose))
                {
                    handled = TryMinimizeToTrayOnClose(m_target);
                }

                return IntPtr.Zero;
            }
        }

        private class WindowWatcher : IDisposable
        {
            private Thickness m_formerRootMargin;
            private Thickness m_formerRootBorderThickness;

            public WindowWatcher (Window target)
            {
                this.Target = target;

                if (this.Target.IsLoaded)
                {
                    _SetRootElement();
                }
                else
                {
                    this.Target.Loaded += _OnTargetLoaded;
                    void _OnTargetLoaded (object sender, RoutedEventArgs e)
                    {
                        this.Target.Loaded -= _OnTargetLoaded;
                        _SetRootElement();
                    }
                }

                void _SetRootElement ()
                {
                    this.RootElement = target.GetFirstChildOf<FrameworkElement>();
                    m_formerRootMargin = this.RootElement?.Margin ?? new Thickness();
                    if (this.RootElement is Border rootBorder)
                    {
                        m_formerRootBorderThickness = rootBorder.BorderThickness;
                    }
                }
            }

            public void Dispose()
            {
                this.Teardown();
            }

            protected virtual void Teardown()
            {
                this.RevertRootMargin();
                this.RevertRootBorderThickness();
                this.RootElement = null;
                this.Target = null;
            }

            public Window Target { get; private set; }
            public FrameworkElement RootElement { get; private set; }
            public bool IsRootMarginAltered { get; protected set; }
            public bool IsRootBorderThicknessAltered { get; protected set; }

            public void SetRootMargin (Thickness margin)
            {
                if (this.RootElement != null)
                {
                    this.RootElement.SetCurrentValue(Window.MarginProperty, margin);
                    this.IsRootMarginAltered = true;
                }
            }

            public void RevertRootMargin ()
            {
                if (this.IsRootMarginAltered)
                {
                    this.RootElement.SetCurrentValue(Window.MarginProperty, m_formerRootMargin);
                    this.IsRootMarginAltered = false;
                }
            }


            public void SetRootBorderThickness (Thickness borderThickness)
            {
                if (this.RootElement is Border)
                {
                    this.RootElement.SetCurrentValue(Border.BorderThicknessProperty, borderThickness);
                    this.IsRootBorderThicknessAltered = true;
                }
            }

            public void RevertRootBorderThickness ()
            {
                if (this.IsRootBorderThicknessAltered)
                {
                    this.RootElement.SetCurrentValue(Border.BorderThicknessProperty, m_formerRootBorderThickness);
                    this.IsRootBorderThicknessAltered = false;
                }
            }
        }

        private class FullscreenWatcher : WindowWatcher
        {
            public FullscreenWatcher (Window target) : base(target)
            {
                this.FormerWindowState = this.Target.WindowState;
                this.FormerWindowStyle = this.Target.WindowStyle;
                this.WasTopmost = this.Target.Topmost;
            }

            protected override void Teardown ()
            {
                this.Target.Closed -= OnTargetClosed;
                this.Target.StateChanged -= OnTargetStateChanged;
                if (this.FormerWindowState == WindowState.Maximized && this.Target.WindowState == WindowState.Normal && GetFixMaximizeAsFullscreenIssue(this.Target))
                {
                    GetWindowMaxFixerInspectorAttachment(this.Target)?.RevertFromMaximize();
                    this.IsRootBorderThicknessAltered = false;
                    this.IsRootMarginAltered = false;
                }
                else
                {
                    this.Target.SetCurrentValue(Window.WindowStyleProperty, this.FormerWindowStyle);
                    this.RevertRootMargin();
                    this.RevertRootBorderThickness();

                    if (this.FormerWindowState == WindowState.Maximized)
                    {
                        this.Target.SetCurrentValue(Window.WindowStateProperty, WindowState.Normal);
                        this.Target.SetCurrentValue(Window.WindowStateProperty, WindowState.Maximized);
                    }
                    else
                    {
                        this.Target.SetCurrentValue(Window.WindowStateProperty, this.FormerWindowState);
                    }
                }
                
                this.Target.SetCurrentValue(Window.TopmostProperty, this.WasTopmost);

                base.Teardown();
            }

            public WindowState FormerWindowState { get; set; }
            public WindowStyle FormerWindowStyle { get; set; }
            public bool WasTopmost { get; set; }

            public void WatchForStateChangeAndExitFullscreen ()
            {
                this.Target.StateChanged += this.OnTargetStateChanged;
                this.Target.Closed += this.OnTargetClosed;
            }

            private void OnTargetStateChanged (object sender, EventArgs e)
            {
                // A fullscreen window is a maximized one, so minimizing it and bringing it back leaves it fullscreen. Only going
                //  to its normal size ends that.
                if (this.Target.WindowState != WindowState.Normal)
                {
                    return;
                }

                this.Target.Closed -= OnTargetClosed;
                this.Target.StateChanged -= OnTargetStateChanged;
                SetIsFullscreen(this.Target, false);
            }

            private void OnTargetClosed (object sender, EventArgs e)
            {
                this.Target.Closed -= OnTargetClosed;
                this.Target.StateChanged -= OnTargetStateChanged;
            }
        }

        private class WindowMaximizeFixerTracker : WindowWatcher, IDisposable
        {
            private WindowState m_lastWindowState;
            private WindowStyle m_formerWindowStyle;

            public WindowMaximizeFixerTracker (Window target) : base(target)
            {
                this.Target.StateChanged += this.OnTargetStateChanged;
            }

            protected override void Teardown ()
            {
                this.Target.StateChanged -= this.OnTargetStateChanged;
                base.Teardown();
            }

            private void OnTargetStateChanged (object sender, EventArgs e)
            {
                var last = m_lastWindowState;
                m_lastWindowState = this.Target.WindowState;
                if (last == WindowState.Minimized)
                {
                    return;
                }

                // If we're dealing with fullscreen, then we don't care
                if (GetFullscreenInspectorAttachment(this.Target) != null)
                {
                    return;
                }

                if (this.Target.WindowState == WindowState.Maximized)
                {
                    m_formerWindowStyle = this.Target.WindowStyle;
                    this.Target.SetCurrentValue(Window.WindowStyleProperty, WindowStyle.SingleBorderWindow);

                    if (this.RootElement != null)
                    {
                        this.SetRootMargin(GetMaximizedRootElementMargin(this.Target));
                        this.SetRootBorderThickness(GetMaximizedRootElementBorderThickness(this.Target));
                    }
                }
                else if (this.Target.WindowState == WindowState.Normal)
                {
                    this.RevertFromMaximize();
                }
            }

            public void RevertFromMaximize()
            {
                this.Target.SetCurrentValue(Window.WindowStyleProperty, m_formerWindowStyle);
                this.RevertRootBorderThickness();
                this.RevertRootMargin();
            }
        }
    }
}
