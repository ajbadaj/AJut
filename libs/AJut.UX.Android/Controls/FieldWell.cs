namespace AJut.UX.Controls
{
    using System;
    using Android.Graphics;
    using Android.Graphics.Drawables;

    /// <summary>
    /// A text field's background: the text box color, sunk into its frame by a shadow along its top and left, the inset
    /// WPF and WinUI3 draw over their text boxes. NumericEditor and DateTimeEditIngressControl draw their fields with it.
    /// The shadow is the same literal shading over any theme, as it is there. The leading corners can round with the
    /// frame's, for a well that sits against the frame's rounded end with buttons only past its trailing side, as WPF's
    /// well is shaped; the trailing corners are always square.
    /// </summary>
    internal sealed class FieldWell : Drawable
    {
        private readonly Paint m_paint = new Paint();
        private readonly Android.Graphics.Path m_path = new Android.Graphics.Path();
        private readonly Color m_fill;
        private readonly Color m_shadow;
        private readonly float m_shadowThickness;
        private readonly float m_leadingCornerRadius;
        private int m_alpha = 255;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="fill">The text box color</param>
        /// <param name="shadow">The shadow along the top and left</param>
        /// <param name="shadowThickness">The shadow's thickness in dp; it is never drawn thinner than one pixel</param>
        /// <param name="density">The display's pixels per dp</param>
        /// <param name="leadingCornerRadius">The radius of the leading corners in dp, 0 for square</param>
        public FieldWell (Color fill, Color shadow, float shadowThickness, float density, float leadingCornerRadius = 0f)
        {
            m_fill = fill;
            m_shadow = shadow;
            m_shadowThickness = Math.Max(1f, shadowThickness * density);
            m_leadingCornerRadius = Math.Max(0f, leadingCornerRadius * density);
        }

        // ===========[ Properties ]===================================
        public override int Opacity => (int)Format.Translucent;

        // ===========[ Public Interface Methods ]===================================
        // The shadow is the well's whole shape, then the fill over it, set in by the shadow's thickness on the top and left
        //  with its corners rounded by the radius less that thickness. The two curves share their ends, so a rounded well's
        //  shadow follows its corners and tapers to nothing where the bottom corner meets the bottom edge. A square well
        //  comes out as before: the shadow along the whole top and the rest of the left side.
        public override void Draw (Canvas canvas)
        {
            Rect bounds = this.Bounds;
            this.Fill(canvas, m_shadow, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, m_leadingCornerRadius);
            this.Fill(
                canvas,
                m_fill,
                bounds.Left + m_shadowThickness,
                bounds.Top + m_shadowThickness,
                bounds.Right,
                bounds.Bottom,
                Math.Max(0f, m_leadingCornerRadius - m_shadowThickness)
            );
        }

        public override void SetAlpha (int alpha)
        {
            m_alpha = alpha;
            this.InvalidateSelf();
        }

        public override void SetColorFilter (ColorFilter? colorFilter)
        {
            m_paint.SetColorFilter(colorFilter);
            this.InvalidateSelf();
        }

        // ===========[ Helper Methods ]===================================
        private void Fill (Canvas canvas, Color color, float left, float top, float right, float bottom, float leadingRadius)
        {
            if ((right <= left) || (bottom <= top))
            {
                return;
            }

            m_paint.Color = new Color(color.R, color.G, color.B, (byte)(color.A * m_alpha / 255));
            float radius = Math.Min(leadingRadius, Math.Min(right - left, (bottom - top) / 2f));
            // A square well is drawn as it always was, hard edged; only the curve takes antialiasing
            m_paint.AntiAlias = (radius > 0f);
            if (radius <= 0f)
            {
                canvas.DrawRect(left, top, right, bottom, m_paint);
                return;
            }

            // Radii run top left, top right, bottom right, bottom left, an x and a y for each
            m_path.Reset();
            m_path.AddRoundRect(left, top, right, bottom, new[] { radius, radius, 0f, 0f, 0f, 0f, radius, radius }, Android.Graphics.Path.Direction.Cw!);
            canvas.DrawPath(m_path, m_paint);
        }
    }
}
