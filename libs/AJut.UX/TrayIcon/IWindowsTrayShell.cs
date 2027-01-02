namespace AJut.UX
{
    using System.Collections.Generic;
    using AJut.UX.Helpers;

    /// <summary>
    /// The Windows calls a <see cref="WindowsTrayIconBase"/> makes, so its rules can be tested with nothing put in the real
    /// notification area
    /// </summary>
    internal interface IWindowsTrayShell
    {
        /// <summary>The message Windows sends every top level window when it has made a new taskbar, with no icons in it</summary>
        uint TaskbarCreatedMessage { get; }

        /// <summary>Milliseconds that only go up</summary>
        long TickCount { get; }

        /// <summary>Makes the hidden window the icon's messages come to, on this thread, or gives 0 when it can't</summary>
        nint CreateMessageWindow (WindowsTrayMessageHandler handler);
        void DestroyMessageWindow (nint window);
        void PostToWindow (nint window, uint message, nint wParam, nint lParam);

        /// <summary>How many pixels across the notification area draws an icon now</summary>
        int GetIconSize ();

        /// <summary>An HICON of <paramref name="image"/>, or 0. The caller destroys it.</summary>
        nint CreateIcon (TrayIconImage image);

        /// <summary>An HICON of the app's own icon, or of Windows' generic one when it has none. The caller destroys it.</summary>
        nint LoadAppIcon (int size);
        void DestroyIcon (nint icon);

        /// <summary>
        /// An HICON of <paramref name="icon"/> at <paramref name="size"/> with a badge over it, or 0. The caller destroys both.
        /// </summary>
        nint CreateBadgedIcon (nint icon, int size, WindowsTrayBadge badge);

        /// <summary>NIM_ADD</summary>
        bool Add (in WindowsTrayIconEntry entry);

        /// <summary>NIM_SETVERSION, asking for NOTIFYICON_VERSION_4's events</summary>
        bool SetVersion (in WindowsTrayIconEntry entry);

        /// <summary>NIM_MODIFY</summary>
        bool Modify (in WindowsTrayIconEntry entry);

        /// <summary>NIM_DELETE</summary>
        bool Delete (in WindowsTrayIconEntry entry);

        /// <summary>
        /// Shows a menu at a point on the screen, and returns once it has closed: the id of the entry picked, or 0
        /// </summary>
        int ShowMenu (nint window, IReadOnlyList<WindowsTrayMenu.Entry> entries, int x, int y);
    }

    /// <summary>A message to the hidden window. True when it was handled, and Windows' own handling is to be skipped.</summary>
    internal delegate bool WindowsTrayMessageHandler (uint message, nint wParam, nint lParam);

    /// <summary>A badge to draw over an icon</summary>
    /// <param name="Text">The count, as the badge reads</param>
    /// <param name="Color">The badge</param>
    /// <param name="TextColor">The count on it</param>
    internal readonly record struct WindowsTrayBadge (string Text, ColorArgb Color, ColorArgb TextColor);

    /// <summary>One icon in the notification area, as Shell_NotifyIcon takes it</summary>
    /// <param name="Window">The window its messages go to. With <paramref name="Id"/>, this is what tells it from every other icon.</param>
    /// <param name="Id">Which of the window's icons it is</param>
    /// <param name="CallbackMessage">The message Windows sends for its events</param>
    /// <param name="Icon">The HICON it draws</param>
    /// <param name="ToolTip">Its tooltip, no longer than Windows keeps</param>
    internal readonly record struct WindowsTrayIconEntry (nint Window, uint Id, uint CallbackMessage, nint Icon, string ToolTip);
}
