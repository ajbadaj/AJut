namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    /// <summary>
    /// What AJut's GTK widgets draw with, in <see cref="ColorArgb"/> and plain numbers. GTK's own points, rects, colors and
    /// paths are each a piece of native memory, so everything made here is let go here, before the call returns.
    /// </summary>
    internal static class SnapshotXT
    {
        /// <summary>The shadow along the top and left of the well <see cref="AppendInsetWell"/> draws</summary>
        public const double kWellShadowThickness = 1.4;

        /// <summary>The corners and the border of the frame <see cref="PushFieldFrame"/> and <see cref="AppendFieldBorder"/> draw</summary>
        public const double kFieldCornerRadius = 5.0;
        public const double kFieldBorderThickness = 1.0;

        // A warning sign with its mark cut out of it
        private static readonly PathMarkupData kWarningSign = PathMarkup.Parse("F0 M 8,1 L 15.5,15 L 0.5,15 Z M 7.25,6 L 7.25,10.5 L 8.75,10.5 L 8.75,6 Z M 7.25,12 L 7.25,13.5 L 8.75,13.5 L 8.75,12 Z");

        // ===========[ Public Interface Methods ]===================================
        public static Graphene.Rect MakeRect (double x, double y, double width, double height)
        {
            Graphene.Rect rect = Graphene.Rect.Alloc();
            rect.Init((float)x, (float)y, (float)width, (float)height);
            return rect;
        }

        public static Graphene.Point MakePoint (double x, double y)
        {
            Graphene.Point point = Graphene.Point.Alloc();
            point.Init((float)x, (float)y);
            return point;
        }

        /// <summary>
        /// Fills a path and strokes its outline: the one way every AJut surface is drawn, a box or a shape. The stroke runs
        /// along the path, half in and half out, so a path meant to stay in its widget is inset by half the thickness.
        /// </summary>
        public static void AppendSurface (this Gtk.Snapshot snapshot, Gsk.Path path, Gsk.FillRule fillRule, ColorArgb background, ColorArgb border, double borderThickness)
        {
            if (background.A != 0)
            {
                using (Gdk.RGBA color = background.ToRgba())
                {
                    snapshot.AppendFill(path, fillRule, color);
                }
            }

            if ((border.A != 0) && (borderThickness > 0.0))
            {
                using (Gdk.RGBA color = border.ToRgba())
                using (Gsk.Stroke stroke = Gsk.Stroke.New((float)borderThickness))
                {
                    snapshot.AppendStroke(path, stroke, color);
                }
            }
        }

        /// <summary>Fills a rounded box from the widget's top left corner, with its border inside the edges</summary>
        public static void AppendRoundedSurface (this Gtk.Snapshot snapshot, double width, double height, double cornerRadius, ColorArgb background, ColorArgb border, double borderThickness)
        {
            double inset = Math.Max(0.0, borderThickness) / 2.0;
            using (Gsk.Path box = MakeRoundedBox(inset, inset, width - (2.0 * inset), height - (2.0 * inset), cornerRadius))
            {
                snapshot.AppendSurface(box, Gsk.FillRule.Winding, background, border, borderThickness);
            }
        }

        /// <summary>Fills a rounded box from the widget's top left corner with a gradient, from the first stop at its top to the last at its bottom</summary>
        public static void AppendRoundedGradient (this Gtk.Snapshot snapshot, double width, double height, double cornerRadius, IReadOnlyList<AJutGradientStop> stops)
        {
            using (Gsk.Path box = MakeRoundedBox(0.0, 0.0, width, height, cornerRadius))
            using (Graphene.Rect bounds = MakeRect(0.0, 0.0, width, height))
            using (Graphene.Point top = MakePoint(0.0, 0.0))
            using (Graphene.Point bottom = MakePoint(0.0, height))
            {
                snapshot.PushFill(box, Gsk.FillRule.Winding);
                snapshot.AppendLinearGradient(bounds, top, bottom, MakeColorStops(stops));
                snapshot.Pop();
            }
        }

        /// <summary>Gradient stops as GTK takes them. It wants two or more, their offsets in order and from 0 to 1.</summary>
        public static Gsk.ColorStop[] MakeColorStops (IReadOnlyList<AJutGradientStop> stops)
        {
            var gskStops = new Gsk.ColorStop[stops.Count];
            for (int index = 0; index < stops.Count; ++index)
            {
                // GirCore 0.8.1 gives a stop's color no setter of its own, only its native memory one
                gskStops[index] = new Gsk.ColorStop { Offset = (float)stops[index].Offset };
                using (Gdk.RGBA rgba = stops[index].Color.ToRgba())
                {
                    gskStops[index].Handle.SetColor(new Gdk.Internal.RGBAData { Red = rgba.Red, Green = rgba.Green, Blue = rgba.Blue, Alpha = rgba.Alpha });
                }
            }

            return gskStops;
        }

        /// <summary>
        /// Fills a square cornered box with whatever a key is: its gradient, from the top of the box to the bottom, or its color
        /// </summary>
        public static void AppendThemedBox (this Gtk.Snapshot snapshot, string key, double x, double y, double width, double height)
        {
            if (ThemedColors.TryGetThemedGradient(key, out IReadOnlyList<AJutGradientStop> stops))
            {
                using (Graphene.Point topLeft = MakePoint(x, y))
                {
                    snapshot.Save();
                    snapshot.Translate(topLeft);
                    snapshot.AppendRoundedGradient(width, height, 0.0, stops);
                    snapshot.Restore();
                }

                return;
            }

            using (Graphene.Rect box = MakeRect(x, y, Math.Max(0.0, width), Math.Max(0.0, height)))
            using (Gdk.RGBA color = ThemedColors.Get(key).ToRgba())
            {
                snapshot.AppendColor(color, box);
            }
        }

        /// <summary>
        /// Draws the well a field's text sits in, sunk by a shadow along its top and left: its whole shape in the shadow, then what the key is
        /// over it, set in along those two. The shadow is the same over any theme, as it is on WinUI3.
        /// </summary>
        public static void AppendInsetWell (this Gtk.Snapshot snapshot, string key, double x, double y, double width, double height)
        {
            var shadow = new ColorArgb(0x88, 0x00, 0x00, 0x00);
            using (Graphene.Rect whole = MakeRect(x, y, width, height))
            using (Gdk.RGBA color = shadow.ToRgba())
            {
                snapshot.AppendColor(color, whole);
            }

            snapshot.AppendThemedBox(key, x + kWellShadowThickness, y + kWellShadowThickness, width - kWellShadowThickness, height - kWellShadowThickness);
        }

        /// <summary>
        /// Starts the frame a field sits in: its surface, with whatever is drawn from here on cut to its rounded corners. Pop once
        /// that is drawn, and then draw <see cref="AppendFieldBorder"/> over it.
        /// </summary>
        public static void PushFieldFrame (this Gtk.Snapshot snapshot, string surfaceKey, double top, double width, double height)
        {
            using (Graphene.Rect frame = MakeRect(0.0, top, width, height))
            {
                var rounded = new Gsk.RoundedRect();
                rounded.InitFromRect(frame, (float)kFieldCornerRadius);
                snapshot.PushRoundedClip(rounded);
            }

            snapshot.AppendThemedBox(surfaceKey, 0.0, top, width, height);
        }

        /// <summary>Draws a field's border, and the line that thickens it along the bottom between the corners</summary>
        public static void AppendFieldBorder (this Gtk.Snapshot snapshot, string borderKey, double top, double width, double height)
        {
            using (Graphene.Point corner = MakePoint(0.0, top))
            {
                snapshot.Save();
                snapshot.Translate(corner);
                snapshot.AppendRoundedSurface(width, height, kFieldCornerRadius, default, ThemedColors.Get(borderKey), kFieldBorderThickness);
                snapshot.AppendThemedBox(borderKey, kFieldCornerRadius, height - (2.0 * kFieldBorderThickness), width - (2.0 * kFieldCornerRadius), kFieldBorderThickness);
                snapshot.Restore();
            }
        }

        /// <summary>
        /// Draws a picture in one color, taking only its shape from it, as large as fits in a box without stretching it and in the
        /// middle of the box
        /// </summary>
        public static void AppendTinted (this Gtk.Snapshot snapshot, Gdk.Paintable picture, double x, double y, double size, ColorArgb color)
        {
            FitPicture(picture, size, out double width, out double height);
            using (Graphene.Point corner = MakePoint(x + ((size - width) / 2.0), y + ((size - height) / 2.0)))
            using (Graphene.Rect box = MakeRect(0.0, 0.0, width, height))
            using (Gdk.RGBA rgba = color.ToRgba())
            {
                // GTK takes the mask first, and then what it lets through
                snapshot.Save();
                snapshot.Translate(corner);
                snapshot.PushMask(Gsk.MaskMode.Alpha);
                picture.Snapshot(snapshot, width, height);
                snapshot.Pop();
                snapshot.AppendColor(rgba, box);
                snapshot.Pop();
                snapshot.Restore();
            }
        }

        /// <summary>Draws a picture in its own colors, as large as fits in a box without stretching it and in the middle of the box</summary>
        public static void AppendPicture (this Gtk.Snapshot snapshot, Gdk.Paintable picture, double x, double y, double size, double opacity)
        {
            FitPicture(picture, size, out double width, out double height);
            using (Graphene.Point corner = MakePoint(x + ((size - width) / 2.0), y + ((size - height) / 2.0)))
            {
                snapshot.Save();
                snapshot.Translate(corner);
                snapshot.PushOpacity(opacity);
                picture.Snapshot(snapshot, width, height);
                snapshot.Pop();
                snapshot.Restore();
            }
        }

        /// <summary>Fills a shape, as large as fits in a box without stretching it, in the middle of the box</summary>
        public static void AppendFittedShape (this Gtk.Snapshot snapshot, PathMarkupData shape, double x, double y, double width, double height, ColorArgb color)
        {
            if ((width <= 0.0) || (height <= 0.0))
            {
                return;
            }

            PathFit fit = PathFit.Compute(shape.Bounds, width, height, ePathStretch.Uniform);
            using (Gsk.Path path = shape.ToGskPath(fit with { OffsetX = fit.OffsetX + x, OffsetY = fit.OffsetY + y }))
            {
                snapshot.AppendSurface(path, shape.ToGskFillRule(), color, default, 0.0);
            }
        }

        /// <summary>Draws the triangle that marks a field whose text can't be used</summary>
        public static void AppendWarningSign (this Gtk.Snapshot snapshot, double x, double y, double size, ColorArgb color)
        {
            snapshot.AppendFittedShape(kWarningSign, x, y, size, size, color);
        }

        /// <summary>Draws text with its top left corner at a point</summary>
        public static void AppendText (this Gtk.Snapshot snapshot, Pango.Layout text, double x, double y, ColorArgb foreground)
        {
            using (Graphene.Point topLeft = MakePoint(x, y))
            using (Gdk.RGBA color = foreground.ToRgba())
            {
                snapshot.Save();
                snapshot.Translate(topLeft);
                snapshot.AppendLayout(text, color);
                snapshot.Restore();
            }
        }

        /// <summary>
        /// The dotted rectangle just inside a widget that has the keyboard focus, AJut's own focus look. Draw it last, and only
        /// while HasVisibleFocus: GTK shows focus once a key has moved it, and not for a click.
        /// </summary>
        public static void AppendFocusVisual (this Gtk.Snapshot snapshot, double width, double height)
        {
            const double kInset = MobileLook.FocusVisual.Inset;
            using (Gsk.Path box = MakeRoundedBox(kInset, kInset, width - (2.0 * kInset), height - (2.0 * kInset), 0.0))
            using (Gsk.Stroke stroke = Gsk.Stroke.New(MobileLook.FocusVisual.StrokeThickness))
            using (Gdk.RGBA color = ThemedColors.Get(MobileLook.FocusVisual.Stroke).ToRgba())
            {
                stroke.SetDash([MobileLook.FocusVisual.DashLength, MobileLook.FocusVisual.DashGap]);
                snapshot.AppendStroke(box, stroke, color);
            }
        }

        // ===========[ Helper Methods ]===================================
        // A picture that says nothing of its shape fills the box
        private static void FitPicture (Gdk.Paintable picture, double size, out double width, out double height)
        {
            double aspect = picture.GetIntrinsicAspectRatio();
            width = (aspect >= 1.0) || (aspect <= 0.0) ? size : size * aspect;
            height = (aspect > 1.0) ? size / aspect : size;
        }

        private static Gsk.Path MakeRoundedBox (double x, double y, double width, double height, double cornerRadius)
        {
            using (Graphene.Rect rect = MakeRect(x, y, Math.Max(0.0, width), Math.Max(0.0, height)))
            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                var rounded = new Gsk.RoundedRect();
                rounded.InitFromRect(rect, (float)Math.Max(0.0, cornerRadius));
                builder.AddRoundedRect(rounded);
                return builder.ToPath();
            }
        }
    }
}
