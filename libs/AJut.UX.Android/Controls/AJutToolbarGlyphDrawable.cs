namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Widget;
    using AndroidPath = Android.Graphics.Path;

    /// <summary>
    /// A glyph an AJutToolbar draws on one of its buttons, in that button's current text color: an icon given as path
    /// markup, a drop down's chevron, or the overflow button's vertical dots.
    /// </summary>
    /// <remarks>
    /// The color is read from the button each time the glyph draws, so it follows the button through every state the way
    /// a Geometry icon follows Foreground on WinUI3 and WPF. AJut buttons set their text color as they repaint and then
    /// invalidate, and an invalidated TextView draws its compound drawables again, so nothing has to tell the glyph.
    /// </remarks>
    internal sealed class AJutToolbarGlyphDrawable : Drawable
    {
        // The dots: three, centered, each this share of the glyph's height across and apart
        private const float kDotDiameterShare = 0.2f;
        private const float kDotSpacingShare = 0.3f;

        private readonly TextView m_owner;
        private readonly eGlyph m_glyph;
        private readonly PathMarkupData? m_pathData;
        private readonly Paint m_paint = new Paint(PaintFlags.AntiAlias);
        private AndroidPath? m_fittedPath;

        // ===========[ Setup/Construction/Teardown ]===================================
        private AJutToolbarGlyphDrawable (TextView owner, eGlyph glyph, PathMarkupData? pathData, float strokeThickness)
        {
            m_owner = owner;
            m_glyph = glyph;
            m_pathData = pathData;
            if (glyph == eGlyph.Chevron)
            {
                m_paint.SetStyle(Paint.Style.Stroke!);
                m_paint.StrokeWidth = strokeThickness;
                m_paint.StrokeCap = Paint.Cap.Round;
                m_paint.StrokeJoin = Paint.Join.Round;
            }
            else
            {
                m_paint.SetStyle(Paint.Style.Fill!);
            }
        }

        /// <summary>An icon given as path markup, fitted uniformly into the glyph's bounds and filled</summary>
        public static AJutToolbarGlyphDrawable ForPath (TextView owner, PathMarkupData data) => new AJutToolbarGlyphDrawable(owner, eGlyph.Path, data, 0f);

        /// <summary>A down chevron filling the glyph's bounds, stroked this thick in pixels</summary>
        public static AJutToolbarGlyphDrawable ForChevron (TextView owner, float strokeThickness) => new AJutToolbarGlyphDrawable(owner, eGlyph.Chevron, null, strokeThickness);

        /// <summary>Three dots stacked down the middle of the glyph's bounds, Android's overflow glyph</summary>
        public static AJutToolbarGlyphDrawable ForOverflowDots (TextView owner) => new AJutToolbarGlyphDrawable(owner, eGlyph.OverflowDots, null, 0f);

        // ===========[ Properties ]===================================
        public override int Opacity => (int)Format.Translucent;

        // ===========[ Public Interface Methods ]===================================
        public override void Draw (Canvas canvas)
        {
            Rect bounds = this.Bounds;
            if (bounds.IsEmpty)
            {
                return;
            }

            m_paint.Color = new Color(m_owner.CurrentTextColor);
            switch (m_glyph)
            {
                case eGlyph.Path:
                    if (m_fittedPath != null)
                    {
                        canvas.Save();
                        canvas.Translate(bounds.Left, bounds.Top);
                        canvas.DrawPath(m_fittedPath, m_paint);
                        canvas.Restore();
                    }

                    break;

                case eGlyph.Chevron:
                    // Inset by half the stroke so the rounded ends stay inside the bounds
                    float inset = m_paint.StrokeWidth / 2f;
                    canvas.DrawLine(bounds.Left + inset, bounds.Top + inset, bounds.ExactCenterX(), bounds.Bottom - inset, m_paint);
                    canvas.DrawLine(bounds.ExactCenterX(), bounds.Bottom - inset, bounds.Right - inset, bounds.Top + inset, m_paint);
                    break;

                case eGlyph.OverflowDots:
                    float radius = bounds.Height() * kDotDiameterShare / 2f;
                    float spacing = bounds.Height() * kDotSpacingShare;
                    float centerX = bounds.ExactCenterX();
                    float centerY = bounds.ExactCenterY();
                    canvas.DrawCircle(centerX, centerY - spacing, radius, m_paint);
                    canvas.DrawCircle(centerX, centerY, radius, m_paint);
                    canvas.DrawCircle(centerX, centerY + spacing, radius, m_paint);
                    break;
            }
        }

        public override void SetAlpha (int alpha)
        {
            m_paint.Alpha = alpha;
            this.InvalidateSelf();
        }

        public override void SetColorFilter (ColorFilter? colorFilter)
        {
            m_paint.SetColorFilter(colorFilter);
            this.InvalidateSelf();
        }

        // A path icon is fitted once per size here, so drawing only draws
        protected override void OnBoundsChange (Rect bounds)
        {
            base.OnBoundsChange(bounds);
            m_fittedPath?.Dispose();
            m_fittedPath = null;
            if ((m_pathData == null) || m_pathData.Bounds.IsEmpty || bounds.IsEmpty)
            {
                return;
            }

            PathFit fit = PathFit.Compute(m_pathData.Bounds, bounds.Width(), bounds.Height(), ePathStretch.Uniform);
            m_fittedPath = m_pathData.ToAndroidPath(fit);
        }

        // ===========[ Subclasses/structs ]===================================
        private enum eGlyph
        {
            /// <summary>An icon from path markup, filled</summary>
            Path,

            /// <summary>A drop down's chevron, stroked</summary>
            Chevron,

            /// <summary>The overflow button's three vertical dots, filled</summary>
            OverflowDots,
        }
    }
}
