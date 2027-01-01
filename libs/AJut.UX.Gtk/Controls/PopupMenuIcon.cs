namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;

    // ===========[ PopupMenuIcon ]==============================================
    // Path markup as a menu entry's icon: fitted into the icon's square and filled in the text color
    // of the entry it is in, so it follows the entry being pointed at or disabled.
    [GObject.Subclass<CustomWidget>]
    internal partial class PopupMenuIcon : CustomWidget
    {
        /// <summary>The width and height of a menu entry's icon, the size GTK's menus have for theirs</summary>
        public const int kSize = 16;

        private PathMarkupData m_shape;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PopupMenuIcon New (PathMarkupData shape)
        {
            PopupMenuIcon icon = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            icon.m_shape = shape;
            return icon;
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = kSize;
            natural = kSize;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kNoOutline = 0.0;

            this.GetColor(out Gdk.RGBA color);
            using (color)
            using (Gsk.Path path = m_shape.ToGskPath(PathFit.Compute(m_shape.Bounds, this.GetWidth(), this.GetHeight(), ePathStretch.Uniform, kNoOutline)))
            {
                snapshot.AppendFill(path, m_shape.ToGskFillRule(), color);
            }
        }
    }
}
