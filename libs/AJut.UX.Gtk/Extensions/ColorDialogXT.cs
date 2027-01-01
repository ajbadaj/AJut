namespace AJut.UX
{
    using System;
    using AJut.UX.Helpers;

    /// <summary>
    /// Asking for a color with GTK's own color dialog. GirCore 0.8.1 has no call for it, though it has them for the file dialog, so it
    /// is made here the way those are, on what GirCore keeps in its Internal namespaces.
    /// </summary>
    internal static class ColorDialogXT
    {
        /// <summary>
        /// Opens the dialog over <paramref name="parent"/>, and returns at once. <paramref name="onClosed"/> is called on the GTK
        /// thread once it has closed, always, with the color or with null when none was chosen.
        /// </summary>
        /// <param name="dialog">The dialog, with whatever title and settings it is to have</param>
        /// <param name="parent">The window it belongs to</param>
        /// <param name="initial">The color it starts at</param>
        /// <param name="cancellable">Cancel this to close the dialog from code</param>
        /// <param name="onClosed">Gets the color chosen, or null</param>
        public static void ChooseColor (this Gtk.ColorDialog dialog, Gtk.Window parent, ColorArgb initial, Gio.Cancellable cancellable, Action<ColorArgb?> onClosed)
        {
            // Keeps itself, and with it the callback, until GTK has called it, which it does exactly once
            var handler = new Gio.Internal.AsyncReadyCallbackAsyncHandler(_OnDone);
            using (Gdk.RGBA start = initial.ToRgba())
            {
                Gtk.Internal.ColorDialog.ChooseRgba(
                    dialog.Handle.DangerousGetHandle(),
                    parent.Handle.DangerousGetHandle(),
                    start.Handle,
                    cancellable.Handle.DangerousGetHandle(),
                    handler.NativeCallback,
                    IntPtr.Zero
                );
            }

            void _OnDone (GObject.Object source, Gio.AsyncResult result, IntPtr data)
            {
                // Closed without a color is an error to GTK, and no color comes with it
                using Gdk.Internal.RGBAOwnedHandle chosen = Gtk.Internal.ColorDialog.ChooseRgbaFinish(
                    source.Handle.DangerousGetHandle(),
                    ((GObject.Object)result).Handle.DangerousGetHandle(),
                    out GLib.Internal.ErrorOwnedHandle error
                );
                using (error)
                {
                    if (!error.IsInvalid || chosen.IsInvalid)
                    {
                        onClosed(null);
                        return;
                    }
                }

                using (var color = new Gdk.RGBA { Red = chosen.GetRed(), Green = chosen.GetGreen(), Blue = chosen.GetBlue(), Alpha = chosen.GetAlpha() })
                {
                    onClosed(color.ToColorArgb());
                }
            }
        }
    }
}
