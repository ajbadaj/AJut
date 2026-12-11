namespace AJut.UX
{
    using System;
    using AJut.UX.Helpers;
    using CoreGraphics;
    using UIKit;

    public static class PathMarkupXT
    {
        /// <summary>
        /// Draws path markup into a square image <paramref name="size"/> points across, fitted uniformly and filled, with
        /// template rendering, so whatever shows it (an image view, a menu) tints it its own color. Null for markup with
        /// nothing in it to draw.
        /// </summary>
        internal static UIImage ToTemplateImage (this PathMarkupData data, nfloat size)
        {
            if (data.Bounds.IsEmpty || (size <= 0))
            {
                return null;
            }

            // Filled in black, since a template image is only its alpha. The renderer's block holds the fitted path, never
            //  the markup's owner.
            UIBezierPath fitted = data.ToBezierPath(PathFit.Compute(data.Bounds, (double)size, (double)size, ePathStretch.Uniform));
            using var renderer = new UIGraphicsImageRenderer(new CGSize(size, size));
            UIImage image = renderer.CreateImage(_Draw);
            return image.ImageWithRenderingMode(UIImageRenderingMode.AlwaysTemplate);

            void _Draw (UIGraphicsImageRendererContext context)
            {
                UIColor.Black.SetFill();
                fitted.Fill();
            }
        }

        /// <summary>
        /// Builds a UIBezierPath from parsed path markup, with every point placed through <paramref name="fit"/>. The
        /// markup is already reduced to absolute move, line, cubic and close commands, and UIKit is y-down like XAML,
        /// so each command maps straight onto its UIBezierPath call.
        /// </summary>
        public static UIBezierPath ToBezierPath (this PathMarkupData data, PathFit fit)
        {
            var path = new UIBezierPath
            {
                UsesEvenOddFillRule = data.FillRule == ePathFillRule.EvenOdd,
            };

            foreach (PathCommand command in data.Commands)
            {
                switch (command.Kind)
                {
                    case ePathCommand.MoveTo:
                        path.MoveTo(_ToPoint(fit.Apply(command.End)));
                        break;

                    case ePathCommand.LineTo:
                        path.AddLineTo(_ToPoint(fit.Apply(command.End)));
                        break;

                    case ePathCommand.CubicTo:
                        path.AddCurveToPoint(
                            _ToPoint(fit.Apply(command.End)),
                            _ToPoint(fit.Apply(command.Control1)),
                            _ToPoint(fit.Apply(command.Control2))
                        );
                        break;

                    case ePathCommand.Close:
                        path.ClosePath();
                        break;
                }
            }

            return path;

            static CGPoint _ToPoint (PathPoint point) => new CGPoint(point.X, point.Y);
        }
    }
}
