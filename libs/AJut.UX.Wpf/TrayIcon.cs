namespace AJut.UX
{
    using System.Windows.Input;

    /// <summary>
    /// An icon in the Windows notification area, with a tooltip, a menu and click events. It needs no window of the app's.
    /// See <see cref="TrayIconBase"/> for everything it does.
    /// </summary>
    /// <remarks>
    /// An app that is to keep running with no window open sets Application.ShutdownMode to OnExplicitShutdown. Otherwise WPF
    /// shuts the app down when its last window closes, and the icon goes with it.
    /// </remarks>
    /// <example>
    /// <code>
    /// m_trayIcon = new TrayIcon { ToolTip = "My app" };
    /// m_trayIcon.Activated += this.OnTrayIconActivated;
    /// m_trayIcon.MenuItems.Add(m_quitItem);
    /// m_trayIcon.Show();
    /// </code>
    /// </example>
    public sealed class TrayIcon : WindowsTrayIconBase
    {
        protected override void OnShow ()
        {
            base.OnShow();
            AskAboutCommandsAgain();
        }

        protected override void OnHide ()
        {
            base.OnHide();
            AskAboutCommandsAgain();
        }

        protected override void OnDispose ()
        {
            base.OnDispose();
            AskAboutCommandsAgain();
        }

        // A window's minimize to tray button can only be pressed while there is an icon to bring the window back with, and WPF
        //  only asks whether a command can run on input or a change of focus
        private static void AskAboutCommandsAgain () => CommandManager.InvalidateRequerySuggested();
    }
}
