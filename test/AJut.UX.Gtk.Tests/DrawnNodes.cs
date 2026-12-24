namespace AJut.UX.Tests
{
    using System.IO;
    using AJut.UX.Helpers;

    /// <summary>What a widget really draws, as GTK writes it out: a tree of nodes in text, with every color and gradient in it</summary>
    internal static class DrawnNodes
    {
        /// <summary>How an opaque color is written in <see cref="Read"/></summary>
        public static string ColorText (ColorArgb color) => $"rgb({color.R},{color.G},{color.B})";

        /// <summary>
        /// Draws a widget and everything in it, and gives nothing while it has no size yet. Call it on the GTK thread, inside a WaitUntil,
        /// since a change is drawn in the frame after it.
        /// </summary>
        public static string Read (Gtk.Widget widget)
        {
            string path = Path.GetTempFileName();
            try
            {
                Gtk.Snapshot snapshot = Gtk.Snapshot.New();
                Gtk.WidgetPaintable.New(widget).Snapshot(snapshot, widget.GetWidth(), widget.GetHeight());
                Gsk.RenderNode node = snapshot.ToNode();
                if (node == null)
                {
                    return string.Empty;
                }

                node.WriteToFile(path);
                return File.ReadAllText(path);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
