namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    /// <summary>What a <see cref="DockGlyphButton"/> shows</summary>
    internal enum eDockGlyph
    {
        /// <summary>The arrow at the tab strip's start, pointing back</summary>
        ScrollBack,

        /// <summary>The arrow at the tab strip's end, pointing forward</summary>
        ScrollForward,

        /// <summary>The X that closes a panel</summary>
        Close,
    }

    // ===========[ DockGlyphButton ]============================================
    // The dock's small glyph buttons: the tab strip's scroll arrows, and the X on the header and the tabs. Clear at rest, the hover or
    // pressed fill with slightly rounded corners, and faded while disabled (a scroll arrow with nowhere further to go).
    //
    // They take no keyboard focus, so pressing one leaves it with the panel being typed into.
    [GObject.Subclass<ManagedButton>]
    internal partial class DockGlyphButton : ManagedButton
    {
        private eDockGlyph m_glyph;
        private string m_glyphColorKey;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static DockGlyphButton New (eDockGlyph glyph, string name)
        {
            DockGlyphButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_glyph = glyph;
            button.m_glyphColorKey = (glyph == eDockGlyph.Close) ? ThemedColorKeys.DockZone_HeaderForeground : ThemedColorKeys.DockTabScrollButton_Glyph;
            button.SetFocusable(false);
            button.SetFocusOnClick(false);
            button.SetTooltipText(name);
            return button;
        }

        // ===========[ Properties ]============================================
        /// <summary>The <see cref="ThemedColors"/> key the glyph is drawn in: the text beside it for the X, the scroll arrow key for the arrows</summary>
        public string GlyphColorKey
        {
            get => m_glyphColorKey;
            set
            {
                m_glyphColorKey = value;
                this.QueueDraw();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kCornerRadius = 2.0;
            const double kDisabledOpacity = 0.4;

            // 1. The fill, only while it is pointed at or pressed
            int width = this.GetWidth();
            int height = this.GetHeight();
            bool isClose = m_glyph == eDockGlyph.Close;
            string fillKey = this.CurrentState switch
            {
                eManagedButtonState.PointerOver => isClose ? AJutThemeKeys.DockCloseButton_HoverBackground : AJutThemeKeys.DockTabScrollButton_HoverBackground,
                eManagedButtonState.Pressed => isClose ? AJutThemeKeys.DockCloseButton_PressedBackground : AJutThemeKeys.DockTabScrollButton_PressedBackground,
                _ => null,
            };

            if (fillKey != null)
            {
                snapshot.AppendRoundedSurface(width, height, kCornerRadius, ThemedColors.Get(fillKey), default, 0.0);
            }

            // 2. The glyph
            ColorArgb color = ThemedColors.Get(m_glyphColorKey);
            if (this.CurrentState == eManagedButtonState.Disabled)
            {
                color = color.Faded(kDisabledOpacity);
            }

            if (isClose)
            {
                DrawCloseX(snapshot, width / 2.0, height / 2.0, color);
            }
            else
            {
                DrawScrollArrow(snapshot, width / 2.0, height / 2.0, m_glyph == eDockGlyph.ScrollBack, color);
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void DrawCloseX (Gtk.Snapshot snapshot, double centerX, double centerY, ColorArgb color)
        {
            const double kHalfSpan = 4.0;
            const double kLineWidth = 1.5;

            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                builder.MoveTo((float)(centerX - kHalfSpan), (float)(centerY - kHalfSpan));
                builder.LineTo((float)(centerX + kHalfSpan), (float)(centerY + kHalfSpan));
                builder.MoveTo((float)(centerX + kHalfSpan), (float)(centerY - kHalfSpan));
                builder.LineTo((float)(centerX - kHalfSpan), (float)(centerY + kHalfSpan));
                using (Gsk.Path cross = builder.ToPath())
                {
                    snapshot.AppendSurface(cross, Gsk.FillRule.Winding, default, color, kLineWidth);
                }
            }
        }

        private static void DrawScrollArrow (Gtk.Snapshot snapshot, double centerX, double centerY, bool pointsBack, ColorArgb color)
        {
            const double kHalfWidth = 2.0;
            const double kHalfHeight = 3.5;

            double tipX = pointsBack ? centerX - kHalfWidth : centerX + kHalfWidth;
            double baseX = pointsBack ? centerX + kHalfWidth : centerX - kHalfWidth;
            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                builder.MoveTo((float)baseX, (float)(centerY - kHalfHeight));
                builder.LineTo((float)tipX, (float)centerY);
                builder.LineTo((float)baseX, (float)(centerY + kHalfHeight));
                builder.Close();
                using (Gsk.Path arrow = builder.ToPath())
                {
                    snapshot.AppendSurface(arrow, Gsk.FillRule.Winding, color, default, 0.0);
                }
            }
        }
    }
}
