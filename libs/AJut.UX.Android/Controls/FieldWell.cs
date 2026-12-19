namespace AJut.UX.Controls
{
    using System;
    using Android.Graphics;
    using Android.Graphics.Drawables;

    /// <summary>
    /// A text field's background: the text box color, square cornered, sunk into its frame by a shadow along its top and
    /// left, the inset WPF and WinUI3 draw over their text boxes. NumericEditor and DateTimeEditIngressControl draw their
    /// fields with it. The shadow is the same literal shading over any theme, as it is there.
    /// </summary>
    internal sealed class FieldWell : Drawable
    {
        private readonly Paint m_paint = new Paint();
        private readonly Color m_fill;
        private readonly Color m_shadow;
        private readonly float m_shadowThickness;
        private int m_alpha = 255;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="fill">The text box color</param>
        /// <param name="shadow">The shadow along the top and left</param>
        /// <param name="shadowThickness">The shadow's thickness in dp; it is never drawn thinner than one pixel</param>
        /// <param name="density">The display's pixels per dp</param>
        public FieldWell (Color fill, Color shadow, float shadowThickness, float density)
        {
            m_fill = fill;
            m_shadow = shadow;
            m_shadowThickness = Math.Max(1f, shadowThickness * density);
        }

        // ===========[ Properties ]===================================
        public override int Opacity => (int)Format.Translucent;

        // ===========[ Public Interface Methods ]===================================
        public override void Draw (Canvas canvas)
        {
            Rect bounds = this.Bounds;
            float left = bounds.Left;
            float top = bounds.Top;
            float right = bounds.Right;
            float bottom = bounds.Bottom;

            // The shadow runs the whole top, then the rest of the left side, and the fill takes what is left
            this.Fill(canvas, m_shadow, left, top, right, top + m_shadowThickness);
            this.Fill(canvas, m_shadow, left, top + m_shadowThickness, left + m_shadowThickness, bottom);
            this.Fill(canvas, m_fill, left + m_shadowThickness, top + m_shadowThickness, right, bottom);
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
        private void Fill (Canvas canvas, Color color, float left, float top, float right, float bottom)
        {
            m_paint.Color = new Color(color.R, color.G, color.B, (byte)(color.A * m_alpha / 255));
            canvas.DrawRect(left, top, right, bottom, m_paint);
        }
    }
}
