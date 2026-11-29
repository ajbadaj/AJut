namespace AJut.UX.Controls
{
    using System.Collections.Generic;
    using AJut.UX.Helpers;

    /// <summary>
    /// What an AutoBrushBorder draws from its background, toolkit free. It is the resting state of the derivation an AJut
    /// button takes from its accent (<see cref="InteractiveSurfaceColors.BuildFromAccent"/>): a border a lightness step off the
    /// background, and a foreground that reads on it, with the same polarity pick. A border has no pointer over or
    /// pressed look, so only the resting state is used.
    /// </summary>
    public static class AutoBrushBorderRules
    {
        /// <summary>
        /// Derives the border and foreground colors for a background given as the colors it paints: one for a solid
        /// color, every stop for a gradient. A gradient derives from the average of its stops, so text reads on the
        /// gradient as a whole rather than on one end of it.
        /// </summary>
        /// <param name="backgroundColors">The colors the background paints, with any brush opacity already in their alpha</param>
        /// <param name="derived">The derived colors; its Background is the color they were derived from</param>
        /// <returns>False when there is nothing to derive from: no colors, or only fully transparent ones</returns>
        public static bool TryDerive (IReadOnlyList<ColorArgb>? backgroundColors, out SurfaceStateColors derived)
        {
            derived = default;
            if (backgroundColors == null || backgroundColors.Count == 0)
            {
                return false;
            }

            // ------ Average every channel, alpha included, so a half see-through stop counts as half see-through
            int a = 0, r = 0, g = 0, b = 0;
            foreach (ColorArgb color in backgroundColors)
            {
                a += color.A;
                r += color.R;
                g += color.G;
                b += color.B;
            }

            if (a == 0)
            {
                return false;
            }

            int count = backgroundColors.Count;
            var average = new ColorArgb((byte)(a / count), (byte)(r / count), (byte)(g / count), (byte)(b / count));
            derived = InteractiveSurfaceColors.BuildFromAccent(average).Normal;
            return true;
        }
    }
}
