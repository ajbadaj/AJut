namespace AJut.UX
{
    using System;

    /// <summary>Taking a popover's window down once it has closed</summary>
    internal static class PopoverXT
    {
        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Has <paramref name="popover"/> let go of its window each time it closes. It gets a new one when it next opens. Call it once, for
        /// every menu, list or other popover a control keeps after it has closed.
        /// </summary>
        public static void LetGoOfWindowOnceClosed (this Gtk.Popover popover)
        {
            // A popover is a window of its own to the desktop, and closing it only hides that window. On Wayland GTK 4.22 does so by taking
            //  the picture out of the window's surface and keeping the surface for the next time, which the protocol says is enough.
            //
            // The desktop Windows shows Linux apps on (WSLg) doesn't take it as enough. Each surface is a window on the Windows side, and
            //  that is only taken down when the surface is destroyed. Until then it stays on the screen with what was last drawn in it: a
            //  menu that looks open, with the picked entry pressed, and takes no clicks. Nothing in rdprail.c ever asks for a window to
            //  be hidden: https://github.com/microsoft/weston-mirror/blob/working/libweston/backend-rdp/rdprail.c
            //
            // Unrealizing a widget destroys its surface and keeps the widget with all that is in it, and GTK realizes it again when it is
            //  shown. A popover that is thrown away as it closes has no need of this, and a window is destroyed when it is closed.
            popover.OnUnmap += OnUnmap;
        }

        // ===========[ Events ]===================================
        // Waits for the main loop, since GTK is in the middle of closing it. It can have been opened again by then.
        private static void OnUnmap (Gtk.Widget popover, EventArgs e)
        {
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, _LetGo);

            bool _LetGo ()
            {
                if (!popover.GetMapped())
                {
                    popover.Unrealize();
                }

                return GLib.Constants.SOURCE_REMOVE;
            }
        }
    }
}
