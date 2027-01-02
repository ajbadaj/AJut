namespace AJut.UX
{
    /// <summary>
    /// An icon in the Windows notification area, with a tooltip, a menu and click events. It needs no window of the app's.
    /// See <see cref="TrayIconBase"/> for everything it does.
    /// </summary>
    /// <remarks>
    /// An app that is to keep running with no window open sets Application.DispatcherShutdownMode to OnExplicitShutdown.
    /// Otherwise WinUI3 ends the app when its last window closes, and the icon goes with it.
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
    }
}
