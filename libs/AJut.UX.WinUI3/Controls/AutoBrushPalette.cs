namespace AJut.UX.Controls
{
    using AJut.UX;
    using AJut.UX.Helpers;
    using Windows.UI;

    /// <summary>
    /// The brushes an AJut button paints from its accent, derived by <see cref="InteractiveSurfaceColors.BuildFromAccent"/>.
    /// Ghosting and a slot set by hand are the core's to apply on top (<see cref="AJutButtonCore"/>).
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
