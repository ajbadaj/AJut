namespace AJut.UX
{
    /// <summary>
    /// What the user closing a window does when closing minimizes it to the tray and the app has no tray icon shown, so there
    /// may be nothing to bring the window back with
    /// </summary>
    public enum eCloseWithNoTrayIcon
    {
        /// <summary>The window really closes, as it would if closing didn't minimize to the tray</summary>
        ClosesWindow,

        /// <summary>
        /// The window is minimized to the tray all the same, for an app that has another way back: being started a second time,
        /// or its Dock icon on the Mac
        /// </summary>
        MinimizesToTrayAnyway,
    }
}
