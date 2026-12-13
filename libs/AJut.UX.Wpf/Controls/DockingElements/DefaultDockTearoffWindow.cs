namespace AJut.UX.Controls
{
    using System.Windows;
    using AJut.UX.Docking;
    using DPUtils = AJut.UX.DPUtils<DefaultDockTearoffWindow>;

    public class DefaultDockTearoffWindow : Window
    {
        static DefaultDockTearoffWindow ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(DefaultDockTearoffWindow), new FrameworkPropertyMetadata(typeof(DefaultDockTearoffWindow)));
        }

        public DefaultDockTearoffWindow (DockingManager manager)
        {
            this.Manager = manager;
        }

        public DockZone Root => (DockZone)this.Content;
        public DockingManager Manager { get; }

        public static readonly DependencyProperty TitleBarFontSizeProperty = DPUtils.Register(_ => _.TitleBarFontSize);
        public double TitleBarFontSize
        {
            get => (double)this.GetValue(TitleBarFontSizeProperty);
            set => this.SetValue(TitleBarFontSizeProperty, value);
        }

        /// <summary>
        /// Whether the title bar draws the window's icon beside its title (true, the default). The docking manager sets it
        /// from <see cref="DockingManager.ShowTearoffWindowIconInTitleBar"/>.
        /// </summary>
        public static readonly DependencyProperty ShowIconInTitleBarProperty = DPUtils.Register(_ => _.ShowIconInTitleBar, true);
        public bool ShowIconInTitleBar
        {
            get => (bool)this.GetValue(ShowIconInTitleBarProperty);
            set => this.SetValue(ShowIconInTitleBarProperty, value);
        }
    }
}
