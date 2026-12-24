namespace AJut.UX.Docking
{
    using System;

    /// <summary>
    /// Turns a tearoff's size between view units, which zones and XAML measure in, and the physical pixels AppWindow and the
    /// cursor measure in. Positions are pixels on both sides and pass through as they are.
    /// </summary>
    /// <remarks>
    /// Each display has a scale of its own, so a size is converted by the scale of the display the tearoff's top left corner is
    /// on. The corner is the one part of the bounds that reads the same in both units, so both directions always pick the same
    /// scale, and bounds that a layout saved come back as the same pixels. The display holding most of the window would be the
    /// scale Windows shows it at, but a window across two displays could then pick one scale going in and the other coming out,
    /// and grow or shrink at each load.
    /// </remarks>
    internal sealed class DockTearoffScaling
    {
        private readonly Func<double> m_getRootWindowScale;
        private readonly Func<DockPoint, double?> m_getDisplayScaleAt;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="getRootWindowScale">Pixels per view unit in the root window</param>
        /// <param name="getDisplayScaleAt">Pixels per view unit on the display at a place in pixels, or null when it can't be told</param>
        public DockTearoffScaling (Func<double> getRootWindowScale, Func<DockPoint, double?> getDisplayScaleAt)
        {
            m_getRootWindowScale = getRootWindowScale;
            m_getDisplayScaleAt = getDisplayScaleAt;
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>The bounds a tearoff is created from (a size in view units), for a window placed at <paramref name="pixelBounds"/></summary>
        public DockWindowBounds ToCreationBounds (DockWindowBounds pixelBounds)
        {
            double scale = this.GetScaleAt(pixelBounds);
            return new DockWindowBounds(pixelBounds.X, pixelBounds.Y, pixelBounds.Width / scale, pixelBounds.Height / scale);
        }

        /// <summary>Where a tearoff created from <paramref name="creationBounds"/> goes, in whole pixels: undoes <see cref="ToCreationBounds"/></summary>
        public DockWindowBounds ToPixelBounds (DockWindowBounds creationBounds)
        {
            // Sizes are rounded, not cut down: 61 pixels at 175% come back from view units as 60.99999, which cut down loses a
            //  pixel at every load
            double scale = this.GetScaleAt(creationBounds);
            return new DockWindowBounds(
                (int)creationBounds.X,
                (int)creationBounds.Y,
                Math.Round(creationBounds.Width * scale),
                Math.Round(creationBounds.Height * scale)
            );
        }

        /// <summary>
        /// Places the tearoff a drag makes, by <see cref="DockDragRules.PlaceTearoff"/>'s rules, from a window showing
        /// <paramref name="sourceWindowScale"/> pixels per view unit. The tearoff is the size on screen that the zone was
        /// there, with the cursor over the same spot in it.
        /// </summary>
        public DragPlacement PlaceDrag (DockZoneSize zoneSize, DockPoint anchor, DockPoint? cursorOffset, double sourceWindowScale)
        {
            DockTearoffPlacement placement = DockDragRules.PlaceTearoff(zoneSize, anchor, cursorOffset, sourceWindowScale);
            var pixelBounds = new DockWindowBounds(
                placement.Origin.X,
                placement.Origin.Y,
                placement.Width * sourceWindowScale,
                placement.Height * sourceWindowScale
            );

            return new DragPlacement(this.ToCreationBounds(pixelBounds), placement.ScreenCursorOffset);
        }

        // ===========[ Helper Methods ]===================================
        private double GetScaleAt (DockWindowBounds bounds)
        {
            // Asked by whole pixel, as the window is placed, so both directions ask about the same one
            return m_getDisplayScaleAt(new DockPoint((int)bounds.X, (int)bounds.Y)) ?? m_getRootWindowScale();
        }

        // ===========[ Subclasses/structs ]===================================
        /// <param name="CreationBounds">The bounds to create the tearoff from</param>
        /// <param name="ScreenCursorOffset">Where the cursor sits within the window, in pixels</param>
        internal readonly record struct DragPlacement (DockWindowBounds CreationBounds, DockPoint ScreenCursorOffset);
    }
}
