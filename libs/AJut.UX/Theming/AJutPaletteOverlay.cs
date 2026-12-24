namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Helpers;

    /// <summary>
    /// The colors and gradients an app lays over AJut's palettes, each one a pair for a light UI and a dark one, and the
    /// palettes that come of it. Everything that leads to a key set here follows it. With nothing set, the palettes are
    /// AJut's own.
    /// </summary>
    /// <remarks>
    /// A toolkit keeps one of these, offers it to apps in its own terms, and looks its colors up through <see cref="For"/>
    /// rather than <see cref="AJutPalette.For(bool, bool)"/>. Use it on the UI thread, as with the views that read it.
    ///
    /// The toolkits that call this are packages of their own. A patch of AJut.UX that changes or removes a member here breaks
    /// one that is already installed, at run time.
    /// </remarks>
    internal sealed class AJutPaletteOverlay
    {
        private readonly Dictionary<string, LightDarkPaint> m_paints = new Dictionary<string, LightDarkPaint>();

        // Each of AJut's palettes with the app's paints in it, made when it is first needed after one of those changes
        private readonly Dictionary<AJutPalette.Table, AJutPalette.Table> m_palettesWithPaints = new Dictionary<AJutPalette.Table, AJutPalette.Table>();

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Sets a key to one color, for a light UI and a dark one. A blank key is logged and changes nothing.</summary>
        public void SetColor (string? key, ColorArgb light, ColorArgb dark)
        {
            this.SetPaint(key, new AJutThemePaint(light), new AJutThemePaint(dark));
        }

        /// <summary>
        /// Sets a key to a top to bottom gradient, for a light UI and a dark one. One stop is a solid color. A blank key, or
        /// a gradient with no stops, is logged and changes nothing.
        /// </summary>
        public void SetGradient (string? key, IReadOnlyList<AJutGradientStop>? light, IReadOnlyList<AJutGradientStop>? dark)
        {
            if ((light == null) || (light.Count == 0) || (dark == null) || (dark.Count == 0))
            {
                Logger.LogError($"[AJutPaletteOverlay] The gradient for '{key}' needs at least one stop for light and one for dark. Nothing changed.");
                return;
            }

            this.SetPaint(key, _ToPaint(light), _ToPaint(dark));
        }

        /// <summary>Gives a key back what AJut's palettes have for it. Fine to call for a key that was never set.</summary>
        public void Remove (string? key)
        {
            if ((key != null) && m_paints.Remove(key))
            {
                m_palettesWithPaints.Clear();
            }
        }

        /// <summary>AJut's palette for a light or dark UI, in its touch variant when <paramref name="isTouch"/>, with the app's paints in it</summary>
        public AJutPalette.Table For (bool isDark, bool isTouch)
        {
            AJutPalette.Table palette = AJutPalette.For(isDark, isTouch);
            if (m_paints.Count == 0)
            {
                return palette;
            }

            if (!m_palettesWithPaints.TryGetValue(palette, out AJutPalette.Table? withPaints))
            {
                withPaints = palette.WithPaints(m_paints.Select(pair => KeyValuePair.Create(pair.Key, isDark ? pair.Value.Dark : pair.Value.Light)));
                m_palettesWithPaints.Add(palette, withPaints);
            }

            return withPaints;
        }

        // ===========[ Helper Methods ]===================================
        private void SetPaint (string? key, AJutThemePaint light, AJutThemePaint dark)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                Logger.LogError("[AJutPaletteOverlay] A color needs a key to be set on, and was given none. Nothing changed.");
                return;
            }

            // The same keys are in every one of AJut's palettes, so any of them will do to ask
            if (!m_paints.ContainsKey(key) && !AJutPalette.Light.TryGetPaint(key, out _))
            {
                Logger.LogInfo($"[WARNING] [AJutPaletteOverlay] A color was set on '{key}', which is not a color key of AJut's. That is fine for a key of the app's own. Otherwise, is it spelled right?");
            }

            m_paints[key] = new LightDarkPaint(light, dark);
            m_palettesWithPaints.Clear();
        }

        // The stops are copied, so a list the app goes on to change doesn't change some palettes and not others
        private static AJutThemePaint _ToPaint (IReadOnlyList<AJutGradientStop> stops)
        {
            return (stops.Count == 1) ? new AJutThemePaint(stops[0].Color) : new AJutThemePaint(stops.ToArray());
        }

        // ===========[ Subclasses/structs ]===================================
        private readonly record struct LightDarkPaint (AJutThemePaint Light, AJutThemePaint Dark);
    }
}
