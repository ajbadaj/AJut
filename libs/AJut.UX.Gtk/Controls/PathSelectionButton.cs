namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ PathSelectionButton ]========================================
    // One of a PathSelectionControl's two buttons: browse (three dots), or show in the file manager (a box with an arrow out of
    // it). No fill at rest, so it reads as part of the control, then the highlight under the pointer and while pressed, with the
    // glyph lit on it. The control rounds its end with its own corners.
    [GObject.Subclass<ManagedButton>]
    internal partial class PathSelectionButton : ManagedButton
    {
        private bool m_isBrowse;

        public static PathSelectionButton New (bool isBrowse)
        {
            PathSelectionButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_isBrowse = isBrowse;
            return button;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            int height = this.GetHeight();
            eManagedButtonState state = this.CurrentState;
            if (state is eManagedButtonState.PointerOver or eManagedButtonState.Pressed)
            {
                string fillKey = (state == eManagedButtonState.Pressed)
                    ? AJutThemeKeys.PathSelectionControl_ButtonPressedBackground
                    : AJutThemeKeys.PathSelectionControl_ButtonPointerOverBackground;
                snapshot.AppendThemedBox(fillKey, 0.0, 0.0, width, height);
            }

            ColorArgb glyph = ThemedColors.Get(ForegroundKeyFor(state));
            if (m_isBrowse)
            {
                DrawEllipsis(snapshot, width / 2.0, height / 2.0, glyph);
            }
            else
            {
                DrawOpenOutward(snapshot, width / 2.0, height / 2.0, glyph);
            }

            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(width, height);
            }
        }

        // ===========[ Helper Methods ]========================================
        private static string ForegroundKeyFor (eManagedButtonState state)
        {
            switch (state)
            {
                case eManagedButtonState.PointerOver:
                case eManagedButtonState.Pressed:
                    return AJutThemeKeys.PathSelectionControl_ButtonHighlightForeground;

                case eManagedButtonState.Disabled:
                    return MobileLook.NumericEditor.ReadOnlyText;

                default:
                    return AJutThemeKeys.PathSelectionControl_ButtonIconForeground;
            }
        }

        // Three dots, the browse glyph the other stacks use
        private static void DrawEllipsis (Gtk.Snapshot snapshot, double centerX, double centerY, ColorArgb color)
        {
            const double kDotRadius = 1.3;
            const double kDotSpacing = 4.5;

            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                for (int index = -1; index <= 1; ++index)
                {
                    using (Graphene.Point center = SnapshotXT.MakePoint(centerX + (index * kDotSpacing), centerY))
                    {
                        builder.AddCircle(center, (float)kDotRadius);
                    }
                }

                using (Gsk.Path dots = builder.ToPath())
                {
                    snapshot.AppendSurface(dots, Gsk.FillRule.Winding, color, default, 0.0);
                }
            }
        }

        // A box with an arrow out of its top right corner, the other stacks' open in a new window glyph
        private static void DrawOpenOutward (Gtk.Snapshot snapshot, double centerX, double centerY, ColorArgb color)
        {
            const double kHalfBox = 4.5;
            const double kArrowReach = 1.0;
            const double kArrowHead = 3.0;
            const double kLineWidth = 1.2;

            float left = (float)(centerX - kHalfBox);
            float right = (float)(centerX + kHalfBox);
            float top = (float)(centerY - kHalfBox);
            float bottom = (float)(centerY + kHalfBox);
            float tipX = (float)(right + kArrowReach);
            float tipY = (float)(top - kArrowReach);
            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                // The box, open at its top right where the arrow leaves it
                builder.MoveTo((float)centerX, top);
                builder.LineTo(left, top);
                builder.LineTo(left, bottom);
                builder.LineTo(right, bottom);
                builder.LineTo(right, (float)centerY);

                // The arrow, from the box's middle out past its corner
                builder.MoveTo((float)centerX, (float)centerY);
                builder.LineTo(tipX, tipY);
                builder.MoveTo((float)(tipX - kArrowHead), tipY);
                builder.LineTo(tipX, tipY);
                builder.LineTo(tipX, (float)(tipY + kArrowHead));
                using (Gsk.Path glyph = builder.ToPath())
                {
                    snapshot.AppendSurface(glyph, Gsk.FillRule.Winding, default, color, kLineWidth);
                }
            }
        }
    }
}
