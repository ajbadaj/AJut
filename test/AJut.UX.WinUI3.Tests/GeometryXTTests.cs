namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.UI.Xaml.Markup;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Shapes;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Windows.Foundation;

    /// <summary>
    /// What <see cref="GeometryXT.Duplicate"/> copies: every kind of WinUI3 geometry, segment and transform, as new objects
    /// drawing the same shape, so the copy can back an element the original already backs elsewhere.
    /// </summary>
    /// <remarks>
    /// A WinUI3 Geometry can only be made on a thread with XAML started, so each test runs on a dispatcher queue thread of
    /// its own, hands its results back, and asserts here (debug fact winui3-tests-can-make-dependency).
    /// </remarks>
    [TestClass]
    public class GeometryXTTests
    {
        private static readonly TimeSpan kGenerousWait = TimeSpan.FromSeconds(60);

        [TestMethod]
        public void Duplicate_EveryKindOfGeometrySegmentAndTransform_CopiesTheShapeIntoNewObjects ()
        {
            DuplicateOutcome outcome = RunOnXamlThread(() =>
            {
                var figure = new PathFigure { StartPoint = new Point(1, 1), IsClosed = true, IsFilled = false };
                figure.Segments.Add(new LineSegment { Point = new Point(2, 2) });
                figure.Segments.Add(new PolyLineSegment { Points = { new Point(3, 3), new Point(4, 4) } });
                figure.Segments.Add(new BezierSegment { Point1 = new Point(5, 5), Point2 = new Point(6, 6), Point3 = new Point(7, 7) });
                figure.Segments.Add(new PolyBezierSegment { Points = { new Point(8, 8), new Point(9, 9), new Point(10, 10) } });
                figure.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(11, 11), Point2 = new Point(12, 12) });
                figure.Segments.Add(new PolyQuadraticBezierSegment { Points = { new Point(13, 13), new Point(14, 14) } });
                figure.Segments.Add(new ArcSegment { Point = new Point(15, 15), Size = new Size(2, 3), RotationAngle = 30, IsLargeArc = true, SweepDirection = SweepDirection.Clockwise });
                var path = new PathGeometry { FillRule = FillRule.Nonzero, Transform = new MatrixTransform { Matrix = new Matrix(1, 2, 3, 4, 5, 6) } };
                path.Figures.Add(figure);

                var transforms = new TransformGroup();
                transforms.Children.Add(new TranslateTransform { X = 1, Y = 2 });
                transforms.Children.Add(new ScaleTransform { CenterX = 1, CenterY = 2, ScaleX = 3, ScaleY = 4 });
                transforms.Children.Add(new RotateTransform { CenterX = 1, CenterY = 2, Angle = 45 });
                transforms.Children.Add(new SkewTransform { CenterX = 1, CenterY = 2, AngleX = 10, AngleY = 20 });
                transforms.Children.Add(new CompositeTransform { CenterX = 1, CenterY = 2, ScaleX = 3, ScaleY = 4, SkewX = 5, SkewY = 6, Rotation = 7, TranslateX = 8, TranslateY = 9 });

                var group = new GeometryGroup { FillRule = FillRule.Nonzero, Transform = transforms };
                group.Children.Add(new EllipseGeometry { Center = new Point(8, 8), RadiusX = 7, RadiusY = 5 });
                group.Children.Add(new RectangleGeometry { Rect = new Rect(1, 2, 3, 4) });
                group.Children.Add(new LineGeometry { StartPoint = new Point(0, 1), EndPoint = new Point(2, 3) });
                group.Children.Add(path);

                Geometry copy = group.Duplicate();
                HashSet<object> originalParts = Parts(group).ToHashSet(ReferenceEqualityComparer.Instance);
                return new DuplicateOutcome(Describe(group), Describe(copy), Parts(copy).Count(part => originalParts.Contains(part)));
            });

            Assert.AreEqual(outcome.Original, outcome.Copy);
            Assert.AreEqual(0, outcome.SharedParts, "Every geometry, figure, segment and transform in the copy is new");
        }

        [TestMethod]
        public void Duplicate_PathDataFromMarkup_CopiesItsFigures ()
        {
            DuplicateOutcome outcome = RunOnXamlThread(() =>
            {
                var shape = (Path)XamlReader.Load("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M 0,0 L 10,10 L 0,10 Z'/>");
                Geometry copy = shape.Data.Duplicate();
                return new DuplicateOutcome(Describe(shape.Data), Describe(copy), ReferenceEquals(copy, shape.Data) ? 1 : 0);
            });

            Assert.AreEqual("path EvenOdd [figure 0,0 closed filled [line 10,10] [line 0,10]]", outcome.Original);
            Assert.AreEqual(outcome.Original, outcome.Copy);
            Assert.AreEqual(0, outcome.SharedParts);
        }

        // ===========[ Helper Methods ]===================================
        private static string Describe (Geometry geometry)
        {
            string shape = geometry switch
            {
                null => "none",
                EllipseGeometry ellipse => $"ellipse {ellipse.Center} {ellipse.RadiusX} {ellipse.RadiusY}",
                RectangleGeometry rectangle => $"rectangle {rectangle.Rect}",
                LineGeometry line => $"line {line.StartPoint} {line.EndPoint}",
                PathGeometry path => $"path {path.FillRule} {string.Join(" ", path.Figures.Select(DescribeFigure))}",
                GeometryGroup group => $"group {group.FillRule} {string.Join(" ", group.Children.Select(child => $"({Describe(child)})"))}",
                _ => geometry.GetType().Name,
            };

            return geometry?.Transform == null ? shape : $"{shape} transform {DescribeTransform(geometry.Transform)}";
        }

        private static string DescribeFigure (PathFigure figure)
        {
            string flags = $"{(figure.IsClosed ? "closed" : "open")} {(figure.IsFilled ? "filled" : "hollow")}";
            return $"[figure {figure.StartPoint} {flags} {string.Join(" ", figure.Segments.Select(DescribeSegment))}]";
        }

        private static string DescribeSegment (PathSegment segment)
        {
            return segment switch
            {
                LineSegment line => $"[line {line.Point}]",
                PolyLineSegment polyLine => $"[polyline {string.Join(" ", polyLine.Points)}]",
                BezierSegment bezier => $"[bezier {bezier.Point1} {bezier.Point2} {bezier.Point3}]",
                PolyBezierSegment polyBezier => $"[polybezier {string.Join(" ", polyBezier.Points)}]",
                QuadraticBezierSegment quadratic => $"[quadratic {quadratic.Point1} {quadratic.Point2}]",
                PolyQuadraticBezierSegment polyQuadratic => $"[polyquadratic {string.Join(" ", polyQuadratic.Points)}]",
                ArcSegment arc => $"[arc {arc.Point} {arc.Size} {arc.RotationAngle} {arc.IsLargeArc} {arc.SweepDirection}]",
                _ => segment.GetType().Name,
            };
        }

        private static string DescribeTransform (Transform transform)
        {
            return transform switch
            {
                TranslateTransform translate => $"(translate {translate.X} {translate.Y})",
                ScaleTransform scale => $"(scale {scale.CenterX} {scale.CenterY} {scale.ScaleX} {scale.ScaleY})",
                RotateTransform rotate => $"(rotate {rotate.CenterX} {rotate.CenterY} {rotate.Angle})",
                SkewTransform skew => $"(skew {skew.CenterX} {skew.CenterY} {skew.AngleX} {skew.AngleY})",
                MatrixTransform matrix => $"(matrix {matrix.Matrix})",
                CompositeTransform c => $"(composite {c.CenterX} {c.CenterY} {c.ScaleX} {c.ScaleY} {c.SkewX} {c.SkewY} {c.Rotation} {c.TranslateX} {c.TranslateY})",
                TransformGroup group => $"(group {string.Join(" ", group.Children.Select(DescribeTransform))})",
                _ => transform.GetType().Name,
            };
        }

        // Every geometry, figure, segment and transform in a geometry, itself included
        private static IEnumerable<object> Parts (Geometry geometry)
        {
            yield return geometry;
            foreach (Transform transform in TransformParts(geometry.Transform))
            {
                yield return transform;
            }

            IEnumerable<object> inner = geometry switch
            {
                PathGeometry path => path.Figures.SelectMany(figure => new object[] { figure }.Concat(figure.Segments)),
                GeometryGroup group => group.Children.SelectMany(Parts),
                _ => Enumerable.Empty<object>(),
            };

            foreach (object part in inner)
            {
                yield return part;
            }
        }

        private static IEnumerable<Transform> TransformParts (Transform transform)
        {
            if (transform == null)
            {
                return Enumerable.Empty<Transform>();
            }

            return transform is TransformGroup group
                ? new[] { transform }.Concat(group.Children.SelectMany(TransformParts))
                : new[] { transform };
        }

        /// <summary>Runs work on a dispatcher queue thread with XAML started, and hands back what it returns</summary>
        private static TOutcome RunOnXamlThread<TOutcome> (Func<TOutcome> work)
        {
            DispatcherQueueController controller = DispatcherQueueController.CreateOnDedicatedThread();
            var finished = new ManualResetEventSlim(false);
            TOutcome outcome = default;
            Exception failure = null;

            bool queued = controller.DispatcherQueue.TryEnqueue(() =>
            {
                WindowsXamlManager xaml = null;
                try
                {
                    xaml = WindowsXamlManager.InitializeForCurrentThread();
                    outcome = work();
                }
                catch (Exception e)
                {
                    failure = e;
                }
                finally
                {
                    xaml?.Dispose();
                    finished.Set();
                }
            });

            Assert.IsTrue(queued, "The work was queued");
            bool didFinish = finished.Wait(kGenerousWait);
            controller.ShutdownQueueAsync().AsTask().Wait(kGenerousWait);

            if (failure != null)
            {
                throw new AssertFailedException("The work on the XAML thread threw: " + failure);
            }

            Assert.IsTrue(didFinish, "The work on the XAML thread finished");
            return outcome;
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record DuplicateOutcome (string Original, string Copy, int SharedParts);
    }
}
