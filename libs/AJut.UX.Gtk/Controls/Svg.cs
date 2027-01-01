namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ Svg ]========================================================
    // Draws an svg document read by AJut.UX's SvgParsing, the same read every stack's Svg draws from, so a file looks the same on
    // each. It draws the document's own colors, so there is nothing to theme.
    //
    // Unstretched (the default) the drawing sits at its own coordinates. Any other Stretch fits what it draws into the widget,
    // strokes and all: the whole drawing is scaled at once, so a stroke scales with the shape it outlines. What it draws is cut to
    // the widget. Unstretched it holds on to the drawing's own size, as an icon does. Stretched it asks for that size, and can be
    // given less.
    //
    // currentColor is the color the document sets, or black when it sets none. What SvgParsing doesn't read as a color is no paint,
    // here as on the other stacks.
    /// <summary>
    /// Draws an svg document, from <see cref="SvgParsing"/>. Load a file with <c>SvgParsing.Parse(File.OpenRead(path))</c>.
    /// </summary>
    [GObject.Subclass<CustomWidget>]
    public partial class Svg : CustomWidget
    {
        private readonly List<DrawnPath> m_paths = new List<DrawnPath>();
        private SvgDocument m_source;
        private ePathStretch m_stretch = ePathStretch.None;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes one with nothing to draw</summary>
        public static Svg New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Img;
        }

        // ===========[ Properties ]============================================
        /// <summary>The document drawn, from <see cref="SvgParsing.Parse(System.IO.Stream, double, double)"/>. Null draws nothing.</summary>
        public SvgDocument Source
        {
            get => m_source;
            set
            {
                m_source = value;
                this.RebuildPaths();
                this.QueueResize();
                this.QueueDraw();
            }
        }

        /// <summary>How the drawing is fitted to the widget. None, the default, draws it at its own coordinates, in pixels.</summary>
        public ePathStretch Stretch
        {
            get => m_stretch;
            set
            {
                m_stretch = value;
                this.QueueResize();
                this.QueueDraw();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// The drawing's own size, strokes included: from the origin out to its far edges when unstretched, or just what it paints when
        /// it is stretched to fit
        /// </summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            PathSize size = PathFit.NaturalSize(m_source?.PaintedBounds ?? PathBounds.Empty, m_stretch);
            natural = (int)Math.Ceiling((orientation == Gtk.Orientation.Horizontal) ? size.Width : size.Height);
            minimum = (m_stretch == ePathStretch.None) ? natural : 0;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            int height = this.GetHeight();
            if ((m_paths.Count == 0) || (width <= 0) || (height <= 0))
            {
                return;
            }

            // Fitted by its painted bounds, strokes joined at the miter limit they are measured with, so no stroke reaches past the widget
            PathFit fit = PathFit.Compute(m_source.PaintedBounds, width, height, m_stretch);
            using (Graphene.Rect box = SnapshotXT.MakeRect(0.0, 0.0, width, height))
            using (Graphene.Point offset = SnapshotXT.MakePoint(fit.OffsetX, fit.OffsetY))
            {
                snapshot.PushClip(box);
                snapshot.Save();
                snapshot.Translate(offset);
                snapshot.Scale((float)fit.ScaleX, (float)fit.ScaleY);
                foreach (DrawnPath drawn in m_paths)
                {
                    AppendNode(snapshot, drawn);
                }

                snapshot.Restore();
                snapshot.Pop();
            }
        }

        // ===========[ Helper Methods ]========================================
        // Each drawn node's path, built once per document, in the document's own coordinates
        private void RebuildPaths ()
        {
            foreach (DrawnPath drawn in m_paths)
            {
                drawn.Path.Dispose();
            }

            m_paths.Clear();
            if (m_source == null)
            {
                return;
            }

            foreach (SvgNode node in m_source.DrawnNodes)
            {
                if ((node.Path != null) && !node.Path.Bounds.IsEmpty)
                {
                    m_paths.Add(new DrawnPath(node, node.Path.ToGskPath()));
                }
            }
        }

        // An element's opacity applies to it as a whole, fill and stroke together
        private static void AppendNode (Gtk.Snapshot snapshot, DrawnPath drawn)
        {
            SvgNode node = drawn.Node;
            bool isTranslucent = node.Opacity < 1.0;
            if (isTranslucent)
            {
                snapshot.PushOpacity(Math.Clamp(node.Opacity, 0.0, 1.0));
            }

            if (node.Fill != null)
            {
                snapshot.PushFill(drawn.Path, node.Path.ToGskFillRule());
                AppendPaint(snapshot, node.Fill, node.Path.Bounds, 0.0);
                snapshot.Pop();
            }

            // A stroke of no width draws nothing, as on the other stacks
            if ((node.Stroke != null) && (node.StrokeWidth > 0.0))
            {
                using (Gsk.Stroke stroke = Gsk.Stroke.New((float)node.StrokeWidth))
                {
                    stroke.SetMiterLimit((float)SvgDocument.kStrokeMiterLimit);
                    snapshot.PushStroke(drawn.Path, stroke);
                    AppendPaint(snapshot, node.Stroke, node.Path.Bounds, node.StrokeWidth * SvgDocument.kStrokeMiterLimit);
                    snapshot.Pop();
                }
            }

            if (isTranslucent)
            {
                snapshot.Pop();
            }
        }

        // Paints a box that covers the path, which what was pushed before cuts to the path or to its stroke. A gradient spans the path's own
        //  bounds, as a XAML gradient brush does by default, and goes on past them in the color it ends in.
        private static void AppendPaint (Gtk.Snapshot snapshot, SvgPaint paint, PathBounds bounds, double reachAround)
        {
            using (Graphene.Rect box = SnapshotXT.MakeRect(
                bounds.X - reachAround,
                bounds.Y - reachAround,
                bounds.Width + (2.0 * reachAround),
                bounds.Height + (2.0 * reachAround)
            ))
            {
                IReadOnlyList<AJutGradientStop> stops = (paint.Kind == eSvgPaintKind.Gradient) ? MakeStops(paint.Gradient) : null;
                if ((stops != null) && (stops.Count == 0))
                {
                    return;
                }

                // One stop is one color
                if ((stops == null) || (stops.Count == 1))
                {
                    using (Gdk.RGBA color = ((stops == null) ? paint.Color : stops[0].Color).ToRgba())
                    {
                        snapshot.AppendColor(color, box);
                    }

                    return;
                }

                if (paint.Gradient.Type == eBrushGradientType.Linear)
                {
                    paint.Gradient.LinearParams.CalculateStartEnd(out double startX, out double startY, out double endX, out double endY);
                    using (Graphene.Point start = SnapshotXT.MakePoint(bounds.X + (startX * bounds.Width), bounds.Y + (startY * bounds.Height)))
                    using (Graphene.Point end = SnapshotXT.MakePoint(bounds.X + (endX * bounds.Width), bounds.Y + (endY * bounds.Height)))
                    {
                        snapshot.AppendLinearGradient(box, start, end, SnapshotXT.MakeColorStops(stops));
                    }

                    return;
                }

                // GTK takes neither radius as zero
                const double kSmallestRadius = 0.001;
                RadialGradientParams radial = paint.Gradient.RadialParams;
                using (Graphene.Point center = SnapshotXT.MakePoint(bounds.X + (radial.CenterX * bounds.Width), bounds.Y + (radial.CenterY * bounds.Height)))
                {
                    snapshot.AppendRadialGradient(
                        box,
                        center,
                        (float)Math.Max(kSmallestRadius, radial.RadiusX * bounds.Width),
                        (float)Math.Max(kSmallestRadius, radial.RadiusY * bounds.Height),
                        0f,
                        1f,
                        SnapshotXT.MakeColorStops(stops)
                    );
                }
            }
        }

        // The stops as SVG has them: an offset outside 0 to 1 counts as the nearer end, and one behind the stop before it as that stop's
        //  (https://www.w3.org/TR/SVG2/pservers.html#StopNotes). GTK takes them only in order, and reports a misuse otherwise.
        private static IReadOnlyList<AJutGradientStop> MakeStops (GradientBuilder gradient)
        {
            var stops = new List<AJutGradientStop>();
            double reached = 0.0;
            foreach (GradientStopBuilder stop in gradient.Stops ?? Array.Empty<GradientStopBuilder>())
            {
                double offset = Single.IsNaN(stop.Offset) ? 0.0 : Math.Clamp(stop.Offset, 0.0, 1.0);
                reached = Math.Max(reached, offset);
                stops.Add(new AJutGradientStop(reached, new ColorArgb(stop.ARGB[0], stop.ARGB[1], stop.ARGB[2], stop.ARGB[3])));
            }

            return stops;
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed record DrawnPath (SvgNode Node, Gsk.Path Path);
    }
}
