namespace AJut.UX.Tests
{
    using System.Globalization;

    /// <summary>
    /// The keyboard of the <see cref="HiddenDisplay"/>. Keys go through the X server to whichever window has its focus, and from
    /// there GTK gives them to the widget that has the window's. Name keys as X does: "space", "Return", "a".
    /// </summary>
    internal static class HiddenKeyboard
    {
        /// <summary>Gives <paramref name="widget"/> and its window the keyboard, as a person does with Tab. No window manager runs on the hidden display to do it.</summary>
        public static void Focus (Gtk.Widget widget)
        {
            GtkTestThread.WaitUntil(widget.GetMapped, "the widget to type into is showing");
            ulong windowId = GtkTestThread.Run(_FindWindow);
            HiddenDisplay.RunXDoTool("windowfocus", windowId.ToString(CultureInfo.InvariantCulture));
            GtkTestThread.WaitUntil(_HasKeyboard, "the widget to type into has the keyboard");

            ulong _FindWindow () => GdkX11Native.GetWindowId(widget.GetNative().GetSurface());
            bool _HasKeyboard () => widget.GrabFocus() && ((Gtk.Window)widget.GetRoot()).IsActive;
        }

        /// <summary>
        /// Goes to another window, as a person does from the taskbar: it comes to the front and has the keyboard, and whatever had its
        /// focus is left at that. <see cref="Focus"/> would give a widget the focus over again, and select its text.
        /// </summary>
        public static void SwitchTo (Gtk.Window window)
        {
            GtkTestThread.WaitUntil(window.GetMapped, "the window to go to is showing");
            string windowId = GtkTestThread.Run(() => GdkX11Native.GetWindowId(window.GetSurface())).ToString(CultureInfo.InvariantCulture);
            HiddenDisplay.RunXDoTool("windowraise", windowId);
            HiddenDisplay.RunXDoTool("windowfocus", windowId);
            GtkTestThread.WaitUntil(window.GetIsActive, "the window has the keyboard");
        }

        /// <summary>Opens a window and goes to it, so <paramref name="window"/> is no longer the active one. Dispose what this returns on the GTK thread.</summary>
        public static TestWindow SwitchToNewWindow (Gtk.Window window)
        {
            TestWindow opened = GtkTestThread.Run(() => new TestWindow(Gtk.Entry.New()));
            SwitchTo(opened.Window);
            GtkTestThread.WaitUntil(() => !window.GetIsActive(), "the first window is no longer the active one");
            return opened;
        }

        /// <summary>Presses a key and lets it go</summary>
        public static void Tap (string key) => HiddenDisplay.RunXDoTool("key", key);

        /// <summary>Presses a key and holds it. The X server repeats a held key by itself, as a real one does.</summary>
        public static void Press (string key) => HiddenDisplay.RunXDoTool("keydown", key);

        /// <summary>Lets a held key go</summary>
        public static void Release (string key) => HiddenDisplay.RunXDoTool("keyup", key);
    }
}
