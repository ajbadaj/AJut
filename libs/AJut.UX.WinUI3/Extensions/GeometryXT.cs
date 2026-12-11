namespace AJut.UX
{
    using System.Collections.Generic;
    using Windows.Foundation;
    using Microsoft.UI.Xaml.Media;

    /// <summary>
    /// Copies a WinUI3 Geometry. A Geometry, and the Transform on it, can back only one element at a time, and WinUI3 has
    /// no Clone, so a second element that shows the same shape (an AJutToolbar item's icon, again in its overflow menu)
    /// needs a copy of its own.
    /// </summary>
    internal static class GeometryXT
    {
        /// <summary>
        /// A deep copy of <paramref name="geometry"/>: every figure, segment, child and transform copied by its properties.
        /// A path geometry parsed from path markup (a Path's Data) copies too, since WinUI3 fills in its Figures. Null only for
        /// a kind of geometry or segment this does not know.
        /// </summary>
        internal static Geometry Duplicate (this Geometry geometry)
        {
            Geometry copy = geometry switch
            {
                EllipseGeometry ellipse => new EllipseGeometry { Center = ellipse.Center, RadiusX = ellipse.RadiusX, RadiusY = ellipse.RadiusY },
                RectangleGeometry rectangle => new RectangleGeometry { Rect = rectangle.Rect },
                LineGeometry line => new LineGeometry { StartPoint = line.StartPoint, EndPoint = line.EndPoint },
                PathGeometry path => DuplicatePath(path),
                GeometryGroup group => DuplicateGroup(group),
                _ => null,
            };

            if (copy != null && geometry.Transform != null)
            {
                copy.Transform = DuplicateTransform(geometry.Transform);
            }

            return copy;
        }

        // ===========[ Helper Methods ]===================================
        private static PathGeometry DuplicatePath (PathGeometry path)
        {
            var copy = new PathGeometry { FillRule = path.FillRule };
            foreach (PathFigure figure in path.Figures)
            {
                var figureCopy = new PathFigure { StartPoint = figure.StartPoint, IsClosed = figure.IsClosed, IsFilled = figure.IsFilled };
                foreach (PathSegment segment in figure.Segments)
                {
                    PathSegment segmentCopy = DuplicateSegment(segment);
                    if (segmentCopy == null)
                    {
                        return null;
                    }

                    figureCopy.Segments.Add(segmentCopy);
                }

                copy.Figures.Add(figureCopy);
            }

            return copy;
        }

        private static GeometryGroup DuplicateGroup (GeometryGroup group)
        {
            var copy = new GeometryGroup { FillRule = group.FillRule };
            foreach (Geometry child in group.Children)
            {
                Geometry childCopy = child.Duplicate();
                if (childCopy == null)
                {
                    return null;
                }

                copy.Children.Add(childCopy);
            }

            return copy;
        }

        private static PathSegment DuplicateSegment (PathSegment segment)
        {
            return segment switch
            {
                LineSegment line => new LineSegment { Point = line.Point },
                PolyLineSegment polyLine => new PolyLineSegment { Points = DuplicatePoints(polyLine.Points) },
                BezierSegment bezier => new BezierSegment { Point1 = bezier.Point1, Point2 = bezier.Point2, Point3 = bezier.Point3 },
                PolyBezierSegment polyBezier => new PolyBezierSegment { Points = DuplicatePoints(polyBezier.Points) },
                QuadraticBezierSegment quadratic => new QuadraticBezierSegment { Point1 = quadratic.Point1, Point2 = quadratic.Point2 },
                PolyQuadraticBezierSegment polyQuadratic => new PolyQuadraticBezierSegment { Points = DuplicatePoints(polyQuadratic.Points) },
                ArcSegment arc => new ArcSegment
                {
                    Point = arc.Point,
                    Size = arc.Size,
                    RotationAngle = arc.RotationAngle,
                    IsLargeArc = arc.IsLargeArc,
                    SweepDirection = arc.SweepDirection,
                },
                _ => null,
            };
        }

        private static PointCollection DuplicatePoints (IEnumerable<Point> points)
        {
            var copy = new PointCollection();
            foreach (Point point in points)
            {
                copy.Add(point);
            }

            return copy;
        }

        private static Transform DuplicateTransform (Transform transform)
        {
            switch (transform)
            {
                case TranslateTransform translate:
                    return new TranslateTransform { X = translate.X, Y = translate.Y };

                case ScaleTransform scale:
                    return new ScaleTransform { CenterX = scale.CenterX, CenterY = scale.CenterY, ScaleX = scale.ScaleX, ScaleY = scale.ScaleY };

                case RotateTransform rotate:
                    return new RotateTransform { CenterX = rotate.CenterX, CenterY = rotate.CenterY, Angle = rotate.Angle };

                case SkewTransform skew:
                    return new SkewTransform { CenterX = skew.CenterX, CenterY = skew.CenterY, AngleX = skew.AngleX, AngleY = skew.AngleY };

                case MatrixTransform matrix:
                    return new MatrixTransform { Matrix = matrix.Matrix };

                case CompositeTransform composite:
                    return new CompositeTransform
                    {
                        CenterX = composite.CenterX,
                        CenterY = composite.CenterY,
                        ScaleX = composite.ScaleX,
                        ScaleY = composite.ScaleY,
                        SkewX = composite.SkewX,
                        SkewY = composite.SkewY,
                        Rotation = composite.Rotation,
                        TranslateX = composite.TranslateX,
                        TranslateY = composite.TranslateY,
                    };

                case TransformGroup group:
                    var groupCopy = new TransformGroup();
                    foreach (Transform child in group.Children)
                    {
                        groupCopy.Children.Add(DuplicateTransform(child));
                    }

                    return groupCopy;

                default:
                    return null;
            }
        }
    }
}
