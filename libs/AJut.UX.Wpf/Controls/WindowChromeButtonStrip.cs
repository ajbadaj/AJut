namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Input;
    using System.Windows.Media;
    using AJut.UX.AttachedProperties;
    using DPUtils = AJut.UX.DPUtils<WindowChromeButtonStrip>;
    using APUtils = AJut.UX.APUtils<WindowChromeButtonStrip>;

    // ===========[ WindowChromeButtonStrip ]=======================================
    // WinUI3 port: not applicable - WinUI3 uses ThemedWindowRootControl instead.
    [TemplatePart(Name = nameof(PART_ChromeCloseButton), Type = typeof(ButtonBase))]
    public class WindowChromeButtonStrip : Control
    {
        private Window m_window;
        private readonly CommandBinding[] m_windowControlCommands;
        static WindowChromeButtonStrip ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(WindowChromeButtonStrip), new FrameworkPropertyMetadata(typeof(WindowChromeButtonStrip)));
        }

        public WindowChromeButtonStrip()
        {
            m_windowControlCommands = new[]
            {
                new CommandBinding(SystemCommands.MinimizeWindowCommand, this.OnMinimzeWindow, this.OnCanMinimizeWindow),
                new CommandBinding(SystemCommands.MaximizeWindowCommand, this.OnMaximizeWindow, this.OnCanMaximizeWindow),
                new CommandBinding(SystemCommands.RestoreWindowCommand, this.OnRestoreWindow, this.OnCanRestoreWindow),
                new CommandBinding(WindowXTA.ToggleFullscreenCommand, this.OnToggleFullscreen, this.OnCanToggleFullscreen),
                new CommandBinding(WindowXTA.MinimizeToTrayCommand, this.OnMinimizeWindowToTray, this.OnCanMinimizeWindowToTray),
                new CommandBinding(SystemCommands.CloseWindowCommand, this.OnCloseWindow, this.OnCanCloseWindow),
            };

            this.Loaded += this.OnLoaded;
            this.IsVisibleChanged += this.OnIsVisibleChanged;
        }


        private static DependencyPropertyKey IsMouseOverClosePropertyKey = APUtils.RegisterReadOnly(GetIsMouseOverClose, SetIsMouseOverClose, new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
        public static DependencyProperty IsMouseOverCloseProperty = IsMouseOverClosePropertyKey.DependencyProperty;
        public static bool GetIsMouseOverClose (DependencyObject obj) => (bool)obj.GetValue(IsMouseOverCloseProperty);
        internal static void SetIsMouseOverClose (DependencyObject obj, bool value) => obj.SetValue(IsMouseOverClosePropertyKey, value);


        private void OnLoaded (object sender, RoutedEventArgs e)
        {
            if (m_window != null)
            {
                SetIsMouseOverClose(m_window, false);
                m_window.CommandBindings.RemoveEach(m_windowControlCommands);
            }

            m_window = Window.GetWindow(this);
            if (m_window != null)
            {
                m_window.CommandBindings.AddEach(m_windowControlCommands);
            }
        }

        // Whether the buttons can be pressed goes by whether the strip is visible, and WPF only asks again on input or a change of
        //  focus. Hiding the window moves the focus, so the buttons are disabled then. Showing it again needn't, and they would
        //  stay disabled until the next time the focus moved.
        private void OnIsVisibleChanged (object sender, DependencyPropertyChangedEventArgs e)
        {
            CommandManager.InvalidateRequerySuggested();
        }

        private void OnCanMinimizeWindow (object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = this.IsVisible && this.AllowMinimize;
        }

        private void OnMinimzeWindow (object sender, ExecutedRoutedEventArgs e)
        {
            m_window.WindowState = WindowState.Minimized;
        }

        private void OnCanMaximizeWindow (object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = this.IsVisible && this.AllowMaximizeRestore;
        }

        private void OnMaximizeWindow (object sender, ExecutedRoutedEventArgs e)
        {
            m_window.WindowState = WindowState.Maximized;
        }

        private void OnCanRestoreWindow (object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = this.IsVisible && this.AllowMaximizeRestore;
        }

        private void OnRestoreWindow (object sender, ExecutedRoutedEventArgs e)
        {
            m_window.WindowState = WindowState.Normal;
        }

        private void OnCanToggleFullscreen (object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = this.IsVisible && this.AllowFullscreen;
        }

        private void OnToggleFullscreen (object sender, ExecutedRoutedEventArgs e)
        {
            WindowXTA.ToggleIsFullscreen(m_window);
        }

        private void OnCanMinimizeWindowToTray (object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = this.IsVisible && this.AllowMinimizeToTray && WindowXTA.HasWayBackFromTray(m_window);
        }

        private void OnMinimizeWindowToTray (object sender, ExecutedRoutedEventArgs e)
        {
            m_window.MinimizeToTray();
        }

        private void OnCanCloseWindow (object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = true;
        }

        private void OnCloseWindow (object sender, ExecutedRoutedEventArgs e)
        {
            if (WindowXTA.TryMinimizeToTrayOnClose(m_window))
            {
                // The window went from under the pointer, so it must not come back looking hovered
                SetIsMouseOverClose(m_window, false);
                return;
            }

            m_window.Close();
        }

        public override void OnApplyTemplate ()
        {
            if (this.PART_ChromeCloseButton != null)
            {
                this.PART_ChromeCloseButton.MouseEnter -= _OnChromeCloseButtonMouseEnter;
                this.PART_ChromeCloseButton.MouseLeave -= _OnChromeCloseButtonMouseLeave;
            }

            base.OnApplyTemplate();
            this.PART_ChromeCloseButton = this.GetTemplateChild(nameof(PART_ChromeCloseButton)) as ButtonBase;
            if (this.PART_ChromeCloseButton != null)
            {
                this.PART_ChromeCloseButton.MouseEnter += _OnChromeCloseButtonMouseEnter;
                this.PART_ChromeCloseButton.MouseLeave += _OnChromeCloseButtonMouseLeave;
            }

            void _OnChromeCloseButtonMouseEnter (object sender, MouseEventArgs e)
            {
                SetIsMouseOverClose(m_window, true);
            }

            void _OnChromeCloseButtonMouseLeave (object sender, MouseEventArgs e)
            {
                SetIsMouseOverClose(m_window, false);
            }
        }

        private ButtonBase PART_ChromeCloseButton { get; set; }

        public static readonly DependencyProperty ButtonPaddingProperty = DPUtils.Register(_ => _.ButtonPadding);
        public Thickness ButtonPadding
        {
            get => (Thickness)this.GetValue(ButtonPaddingProperty);
            set => this.SetValue(ButtonPaddingProperty, value);
        }

        public static readonly DependencyProperty ButtonGlyphFontSizeProperty = DPUtils.Register(_ => _.ButtonGlyphFontSize);
        public double ButtonGlyphFontSize
        {
            get => (double)this.GetValue(ButtonGlyphFontSizeProperty);
            set => this.SetValue(ButtonGlyphFontSizeProperty, value);
        }

        public static readonly DependencyProperty ButtonCornerRadiusProperty = DPUtils.Register(_ => _.ButtonCornerRadius);
        public CornerRadius ButtonCornerRadius
        {
            get => (CornerRadius)this.GetValue(ButtonCornerRadiusProperty);
            set => this.SetValue(ButtonCornerRadiusProperty, value);
        }

        // == Glyph Override


        public static readonly DependencyProperty CloseButtonGlyphProperty = DPUtils.Register(_ => _.CloseButtonGlyph);
        public string CloseButtonGlyph
        {
            get => (string)this.GetValue(CloseButtonGlyphProperty);
            set => this.SetValue(CloseButtonGlyphProperty, value);
        }

        /// <summary>
        /// The glyph of the minimize to tray button, and of the close button while <see cref="WindowXTA.CloseMinimizesToTrayProperty"/>
        /// is on for the window. An arrow down onto a bar by default.
        /// </summary>
        public static readonly DependencyProperty MinimizeToTrayButtonGlyphProperty = DPUtils.Register(_ => _.MinimizeToTrayButtonGlyph);
        public string MinimizeToTrayButtonGlyph
        {
            get => (string)this.GetValue(MinimizeToTrayButtonGlyphProperty);
            set => this.SetValue(MinimizeToTrayButtonGlyphProperty, value);
        }

        // == Glyph Foreground

        public static readonly DependencyProperty ButtonGlyphForegroundProperty = DPUtils.Register(_ => _.ButtonGlyphForeground);
        public Brush ButtonGlyphForeground
        {
            get => (Brush)this.GetValue(ButtonGlyphForegroundProperty);
            set => this.SetValue(ButtonGlyphForegroundProperty, value);
        }

        public static readonly DependencyProperty ButtonHoverGlyphForegroundProperty = DPUtils.Register(_ => _.ButtonHoverGlyphForeground);
        public Brush ButtonHoverGlyphForeground
        {
            get => (Brush)this.GetValue(ButtonHoverGlyphForegroundProperty);
            set => this.SetValue(ButtonHoverGlyphForegroundProperty, value);
        }

        public static readonly DependencyProperty ButtonPressedGlyphForegroundProperty = DPUtils.Register(_ => _.ButtonPressedGlyphForeground);
        public Brush ButtonPressedGlyphForeground
        {
            get => (Brush)this.GetValue(ButtonPressedGlyphForegroundProperty);
            set => this.SetValue(ButtonPressedGlyphForegroundProperty, value);
        }

        public static readonly DependencyProperty CloseButtonHoverGlyphForegroundProperty = DPUtils.Register(_ => _.CloseButtonHoverGlyphForeground);
        public Brush CloseButtonHoverGlyphForeground
        {
            get => (Brush)this.GetValue(CloseButtonHoverGlyphForegroundProperty);
            set => this.SetValue(CloseButtonHoverGlyphForegroundProperty, value);
        }

        // == Background

        public static readonly DependencyProperty ButtonBackgroundProperty = DPUtils.Register(_ => _.ButtonBackground);
        public Brush ButtonBackground
        {
            get => (Brush)this.GetValue(ButtonBackgroundProperty);
            set => this.SetValue(ButtonBackgroundProperty, value);
        }

        public static readonly DependencyProperty ButtonHoverBackgroundProperty = DPUtils.Register(_ => _.ButtonHoverBackground);
        public Brush ButtonHoverBackground
        {
            get => (Brush)this.GetValue(ButtonHoverBackgroundProperty);
            set => this.SetValue(ButtonHoverBackgroundProperty, value);
        }

        public static readonly DependencyProperty ButtonPressedBackgroundProperty = DPUtils.Register(_ => _.ButtonPressedBackground);
        public Brush ButtonPressedBackground
        {
            get => (Brush)this.GetValue(ButtonPressedBackgroundProperty);
            set => this.SetValue(ButtonPressedBackgroundProperty, value);
        }

        public static readonly DependencyProperty CloseButtonHoverBackgroundProperty = DPUtils.Register(_ => _.CloseButtonHoverBackground);
        public Brush CloseButtonHoverBackground
        {
            get => (Brush)this.GetValue(CloseButtonHoverBackgroundProperty);
            set => this.SetValue(CloseButtonHoverBackgroundProperty, value);
        }

        // == Border

        public static readonly DependencyProperty ButtonBorderProperty = DPUtils.Register(_ => _.ButtonBorder);
        public Brush ButtonBorder
        {
            get => (Brush)this.GetValue(ButtonBorderProperty);
            set => this.SetValue(ButtonBorderProperty, value);
        }

        public static readonly DependencyProperty ButtonHoverBorderProperty = DPUtils.Register(_ => _.ButtonHoverBorder);
        public Brush ButtonHoverBorder
        {
            get => (Brush)this.GetValue(ButtonHoverBorderProperty);
            set => this.SetValue(ButtonHoverBorderProperty, value);
        }

        public static readonly DependencyProperty ButtonPressedBorderProperty = DPUtils.Register(_ => _.ButtonPressedBorder);
        public Brush ButtonPressedBorder
        {
            get => (Brush)this.GetValue(ButtonPressedBorderProperty);
            set => this.SetValue(ButtonPressedBorderProperty, value);
        }

        public static readonly DependencyProperty CloseButtonHoverBorderProperty = DPUtils.Register(_ => _.CloseButtonHoverBorder);
        public Brush CloseButtonHoverBorder
        {
            get => (Brush)this.GetValue(CloseButtonHoverBorderProperty);
            set => this.SetValue(CloseButtonHoverBorderProperty, value);
        }

        // == Interactability

        public static readonly DependencyProperty AllowMinimizeProperty = DPUtils.Register(_ => _.AllowMinimize);
        public bool AllowMinimize
        {
            get => (bool)this.GetValue(AllowMinimizeProperty);
            set => this.SetValue(AllowMinimizeProperty, value);
        }

        public static readonly DependencyProperty AllowMaximizeRestoreProperty = DPUtils.Register(_ => _.AllowMaximizeRestore);
        public bool AllowMaximizeRestore
        {
            get => (bool)this.GetValue(AllowMaximizeRestoreProperty);
            set => this.SetValue(AllowMaximizeRestoreProperty, value);
        }

        public static readonly DependencyProperty AllowFullscreenProperty = DPUtils.Register(_ => _.AllowFullscreen);
        public bool AllowFullscreen
        {
            get => (bool)this.GetValue(AllowFullscreenProperty);
            set => this.SetValue(AllowFullscreenProperty, value);
        }

        /// <summary>
        /// Whether there is a button that minimizes the window to the tray (see <see cref="WindowXT.MinimizeToTray"/>), false by
        /// default. It is disabled while the app has no tray icon shown to bring the window back with (see
        /// <see cref="WindowXTA.CloseWithNoTrayIconProperty"/>). It isn't there at all while
        /// <see cref="WindowXTA.CloseMinimizesToTrayProperty"/> is on for the window, since the close button does the same then.
        /// </summary>
        public static readonly DependencyProperty AllowMinimizeToTrayProperty = DPUtils.Register(_ => _.AllowMinimizeToTray);
        public bool AllowMinimizeToTray
        {
            get => (bool)this.GetValue(AllowMinimizeToTrayProperty);
            set => this.SetValue(AllowMinimizeToTrayProperty, value);
        }

        public static readonly DependencyProperty MinimizeToolTipProperty = DPUtils.Register(_ => _.MinimizeToolTip);
        public string MinimizeToolTip
        {
            get => (string)this.GetValue(MinimizeToolTipProperty);
            set => this.SetValue(MinimizeToolTipProperty, value);
        }

        public static readonly DependencyProperty MaximizeWindowedToolTipProperty = DPUtils.Register(_ => _.MaximizeWindowedToolTip);
        public string MaximizeWindowedToolTip
        {
            get => (string)this.GetValue(MaximizeWindowedToolTipProperty);
            set => this.SetValue(MaximizeWindowedToolTipProperty, value);
        }

        public static readonly DependencyProperty RestoreMaximizedWindowToolTipProperty = DPUtils.Register(_ => _.RestoreMaximizedWindowToolTip);
        public string RestoreMaximizedWindowToolTip
        {
            get => (string)this.GetValue(RestoreMaximizedWindowToolTipProperty);
            set => this.SetValue(RestoreMaximizedWindowToolTipProperty, value);
        }

        public static readonly DependencyProperty EnterFullscreenToolTipProperty = DPUtils.Register(_ => _.EnterFullscreenToolTip);
        public string EnterFullscreenToolTip
        {
            get => (string)this.GetValue(EnterFullscreenToolTipProperty);
            set => this.SetValue(EnterFullscreenToolTipProperty, value);
        }

        public static readonly DependencyProperty LeaveFullscreenToolTipProperty = DPUtils.Register(_ => _.LeaveFullscreenToolTip);
        public string LeaveFullscreenToolTip
        {
            get => (string)this.GetValue(LeaveFullscreenToolTipProperty);
            set => this.SetValue(LeaveFullscreenToolTipProperty, value);
        }

        public static readonly DependencyProperty CloseToolTipProperty = DPUtils.Register(_ => _.CloseToolTip);
        public string CloseToolTip
        {
            get => (string)this.GetValue(CloseToolTipProperty);
            set => this.SetValue(CloseToolTipProperty, value);
        }

        /// <summary>The tooltip of the minimize to tray button, and of the close button while closing minimizes to the tray</summary>
        public static readonly DependencyProperty MinimizeToTrayToolTipProperty = DPUtils.Register(_ => _.MinimizeToTrayToolTip);
        public string MinimizeToTrayToolTip
        {
            get => (string)this.GetValue(MinimizeToTrayToolTipProperty);
            set => this.SetValue(MinimizeToTrayToolTipProperty, value);
        }

        /// <summary>
        /// Why the minimize to tray button can't be pressed, shown under <see cref="MinimizeToTrayToolTip"/> while it is disabled
        /// for want of a tray icon (see <see cref="WindowXTA.CloseWithNoTrayIconProperty"/>). Empty for no reason given.
        /// </summary>
        public static readonly DependencyProperty MinimizeToTrayUnavailableReasonProperty = DPUtils.Register(_ => _.MinimizeToTrayUnavailableReason);
        public string MinimizeToTrayUnavailableReason
        {
            get => (string)this.GetValue(MinimizeToTrayUnavailableReasonProperty);
            set => this.SetValue(MinimizeToTrayUnavailableReasonProperty, value);
        }
    }
}
