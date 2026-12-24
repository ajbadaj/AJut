namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;

    /// <summary>
    /// A panel's title as the dock's header, tabs and drag pictures draw it: one line, cut short with dots when there isn't room
    /// </summary>
    internal static class DockTitleText
    {
        // ===========[ Public Interface Methods ]===================================
        /// <summary>How big a title is when it is drawn whole, in pixels</summary>
        public static void Measure (Gtk.Widget widget, string title, out int width, out int height)
        {
            using (Pango.Layout text = widget.CreatePangoLayout(title ?? String.Empty))
            {
                text.GetPixelSize(out width, out height);
            }
        }

        /// <summary>Draws a title from <paramref name="left"/>, up to <paramref name="room"/> pixels wide, centered between a top and a bottom</summary>
        public static void Draw (Gtk.Widget widget, Gtk.Snapshot snapshot, string title, double left, double room, double top, double bottom, ColorArgb color)
        {
            if (String.IsNullOrEmpty(title) || (room < 1.0))
            {
                return;
            }

            using (Pango.Layout text = widget.CreatePangoLayout(title))
            {
                text.SetEllipsize(Pango.EllipsizeMode.End);
                text.SetWidth((int)room * Pango.Constants.SCALE);
                text.GetPixelSize(out int _, out int height);
                snapshot.AppendText(text, left, top + Math.Floor((bottom - top - height) / 2.0), color);
            }
        }
    }
}
