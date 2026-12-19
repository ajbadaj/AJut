namespace AJut.UX.Controls
{
    using System;
    using AppKit;
    using CoreGraphics;

    // ===========[ InsetWellDrawing ]==========================================
    // Draws the text well NumericEditor, PathSelectionControl and DateTimeEditIngressControl sink their text into, as
    // WPF's text well is shaped: the leading corners round with the control's own, so the well follows the frame's
    // rounded end, and the trailing corners stay square where the well meets the buttons. The shadow runs along the top
    // and the leading side and follows the rounded corners, so the well reads as pressed into the frame rather than a
    // rectangle laid over it.
    //
    // The shadow is the well's whole shape in the shadow color, then the fill over it, set in by the shadow's thickness
    // on the top and leading side with its corners rounded by the radius less that thickness. The two curves then share
    // their ends, so the shadow is the full thickness down the leading side and tapers to nothing where the bottom
    // corner meets the bottom edge, as a light from the top left would leave it.
    //
    // Every view that calls this is flipped, so a rect's Top is its lowest y.
    internal static class InsetWellDrawing
    {
        /// <summary>
        /// Fills the well inside <paramref name="well"/>: <paramref name="fill"/>, sunk by <paramref name="shadow"/>
        /// <paramref name="shadowThickness"/> thick along its top and leading side, with its leading corners rounded by
        /// <paramref name="leadingCornerRadius"/>. A null color draws nothing in its place.
        /// </summary>
        public static void Draw (CGRect well, double leadingCornerRadius, double shadowThickness, NSColor fill, NSColor shadow)
        {
            if ((well.Width <= 0) || (well.Height <= 0))
            {
                return;
            }

            // 1. The shadow, the well's whole shape
            if (shadow != null)
            {
                shadow.SetFill();
                LeadingRoundedRect(well, leadingCornerRadius).Fill();
            }

            // 2. The fill, set in from the top and leading side by the shadow
            if (fill != null)
            {
                var inner = new CGRect(
                    well.X + (nfloat)shadowThickness,
                    well.Y + (nfloat)shadowThickness,
                    well.Width - (nfloat)shadowThickness,
                    well.Height - (nfloat)shadowThickness
                );
                if ((inner.Width > 0) && (inner.Height > 0))
                {
                    fill.SetFill();
                    LeadingRoundedRect(inner, Math.Max(0.0, leadingCornerRadius - shadowThickness)).Fill();
                }
            }
        }

        /// <summary>
        /// A rect with its leading (left) corners rounded by <paramref name="radius"/>, held to half the rect's height
        /// and its width, and its trailing corners square
        /// </summary>
        public static NSBezierPath LeadingRoundedRect (CGRect rect, double radius)
        {
            var r = (nfloat)Math.Min(radius, Math.Min(rect.Width, rect.Height / 2.0));
            var path = new NSBezierPath();
            if (r <= 0)
            {
                path.AppendPathWithRect(rect);
                return path;
            }

            path.MoveTo(new CGPoint(rect.Right, rect.Top));
            path.LineTo(new CGPoint(rect.Left + r, rect.Top));
            path.CurveTo(new CGPoint(rect.Left, rect.Top + r), new CGPoint(rect.Left, rect.Top), new CGPoint(rect.Left, rect.Top));
            path.LineTo(new CGPoint(rect.Left, rect.Bottom - r));
            path.CurveTo(new CGPoint(rect.Left + r, rect.Bottom), new CGPoint(rect.Left, rect.Bottom), new CGPoint(rect.Left, rect.Bottom));
            path.LineTo(new CGPoint(rect.Right, rect.Bottom));
            path.ClosePath();
            return path;
        }
    }
}
