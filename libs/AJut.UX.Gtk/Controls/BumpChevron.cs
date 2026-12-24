namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;

    // ===========[ BumpChevron ]================================================
    // The arrow a bump button draws: a thin chevron pointing the way the button scrolls, and the strength the whole button
    // draws at, the way WinUI3's bump buttons fade (brighter under the pointer and while pressed, dimmed when it can't go
    // further). The same shape and strengths as AppKit's.
    internal static class BumpChevron
    {
        private const double kLineWidth = 1.5;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>The opacity a bump button draws everything at in <paramref name="state"/></summary>
        public static double OpacityFor (eManagedButtonState state)
        {
            const double kNormalOpacity = 0.8;
            const double kHighlightedOpacity = 1.0;
            const double kDisabledOpacity = 0.4;

            switch (state)
            {
                case eManagedButtonState.PointerOver:
                case eManagedButtonState.Pressed:
                    return kHighlightedOpacity;

                case eManagedButtonState.Disabled:
                    return kDisabledOpacity;

                default:
                    return kNormalOpacity;
            }
        }

        /// <summary>
        /// Draws the chevron centered in a widget of this size, pointing right or down when <paramref name="isForward"/>, left or
        /// up otherwise
        /// </summary>
        public static void Append (Gtk.Snapshot snapshot, double width, double height, bool isForward, bool isHorizontal, double glyphSize, ColorArgb color)
        {
            // How far the chevron's point sits ahead of its middle, and how far its arms reach out, from the glyph size, as a
            //  font glyph's would
            const double kPointRatio = 0.2;
            const double kSpreadRatio = 0.35;

            double centerX = width / 2.0;
            double centerY = height / 2.0;
            double point = glyphSize * kPointRatio * (isForward ? 1.0 : -1.0);
            double spread = glyphSize * kSpreadRatio;

            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                if (isHorizontal)
                {
                    builder.MoveTo((float)(centerX - point), (float)(centerY - spread));
                    builder.LineTo((float)(centerX + point), (float)centerY);
                    builder.LineTo((float)(centerX - point), (float)(centerY + spread));
                }
                else
                {
                    builder.MoveTo((float)(centerX - spread), (float)(centerY - point));
                    builder.LineTo((float)centerX, (float)(centerY + point));
                    builder.LineTo((float)(centerX + spread), (float)(centerY - point));
                }

                using (Gsk.Path chevron = builder.ToPath())
                using (Gsk.Stroke stroke = Gsk.Stroke.New((float)kLineWidth))
                using (Gdk.RGBA rgba = color.ToRgba())
                {
                    stroke.SetLineCap(Gsk.LineCap.Round);
                    stroke.SetLineJoin(Gsk.LineJoin.Round);
                    snapshot.AppendStroke(chevron, stroke, rgba);
                }
            }
        }
    }
}
