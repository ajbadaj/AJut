namespace AJut.UX.Controls
{
    using AJut.UX;
    using AJut.UX.Helpers;
    using System.Windows.Media;

    /// <summary>
    /// The brushes an AJut button with an accent paints for the slots the accent drives, derived by
    /// <see cref="InteractiveSurfaceColors.BuildFromAccent"/>. Where a ghosted button rests with no accent behind its
    /// text, the core takes the button's own foreground instead (see <see cref="ManagedButtonRules.PickSlotSource"/>).
    /// </summary>
    internal sealed class AutoBrushPalette
    {
        private InteractiveSurfaceColors m_colors;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Re-derives every state from a new accent</summary>
        public void Rebuild (Color accent)
        {
            m_colors = InteractiveSurfaceColors.BuildFromAccent(accent.ToColorArgb());
        }

        /// <summary>The brushes for one state</summary>
        public ManagedSurfaceBrushes GetBrushes (eManagedButtonState state)
        {
            SurfaceStateColors colors = state switch
            {
                eManagedButtonState.PointerOver => m_colors.PointerOver,
                eManagedButtonState.Pressed => m_colors.Pressed,
                eManagedButtonState.Disabled => m_colors.Disabled,
                _ => m_colors.Normal,
            };

            return new ManagedSurfaceBrushes(colors.Background.ToBrush(), colors.Foreground.ToBrush(), colors.Border.ToBrush());
        }
    }
}
