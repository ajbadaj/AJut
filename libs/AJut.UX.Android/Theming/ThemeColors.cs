namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;

    /// <summary>
    /// One color an AJut control paints with: the theme key it is known by, and the literal colors it falls back
    /// to with no AJut theme loaded, one for a light UI and one for a dark one. The keys are the WinUI3 resource keys
    /// (the <see cref="AJutThemeKeys"/> constants, or a stock key such as ButtonBackground that AJut's theme
    /// overrides), so a themed Android control paints the same palette entry its WinUI3 twin does.
    /// </summary>
    public readonly record struct ThemedColor (string Key, ColorArgb Light, ColorArgb Dark)
    {
        /// <summary>A themed color from two 0xAARRGGBB literals, which is how the defaults read best in a control.</summary>
        public static ThemedColor FromArgb (string key, uint light, uint dark) => new ThemedColor(key, _Unpack(light), _Unpack(dark));

        private static ColorArgb _Unpack (uint argb) => new ColorArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
    }

    /// <summary>
    /// A themed paint that is a top to bottom gradient by default, such as the checked look of a toggle strip button:
    /// the theme key, and the literal stops for a light and a dark UI with no AJut theme loaded. With the theme loaded,
    /// the key may resolve to a gradient or to a solid color, and either is painted as it comes.
    /// </summary>
    public sealed record ThemedGradient (string Key, IReadOnlyList<AJutGradientStop> Light, IReadOnlyList<AJutGradientStop> Dark)
    {
        /// <summary>One literal stop, its color from 0xAARRGGBB, for building a default.</summary>
        public static AJutGradientStop Stop (double offset, uint argb) => new AJutGradientStop(offset, new ColorArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
    }

    /// <summary>
    /// The one place an AJut Android control turns a <see cref="ThemedColor"/> into the color it paints. With no AJut
    /// theme loaded a control paints its literal defaults, picked by the context's night mode, so it looks sane in
    /// light and dark with nothing set up. With the AJut theme loaded it paints the AJut palette (from
    /// <see cref="AJutPalette"/>, shared with every other toolkit), falling back to the literal for any key the
    /// palette has no solid color for. The colors an app has set (<see cref="SetThemedColor"/>) take the place of the
    /// palette's, for every key that leads to one of them.
    /// </summary>
    public static class ThemeColors
    {
        private static readonly AJutPaletteOverlay g_appColors = new AJutPaletteOverlay();

        // ===========[ Properties ]===================================
        /// <summary>
        /// Whether AJut controls paint the AJut palette rather than their plain defaults. Set it before the views are
        /// made, in Application.OnCreate or before an activity's SetContentView. Views read it as they paint, so to
        /// switch it while views are showing, recreate the activity afterward (Activity.Recreate), the same as any
        /// Android theme change.
        /// </summary>
        public static bool IsThemeLoaded { get; set; }

        /// <summary>
        /// Whether the AJut palette is painted in its touch variant (<see cref="AJutPalette.LightTouch"/> or
        /// <see cref="AJutPalette.DarkTouch"/>), where buttons read as buttons from their fill alone, with no hover to
        /// show it and no borders. Off by default, as on every AJut stack: an app that wants the touch variant opts in,
        /// once at startup or as a setting. It only matters while <see cref="IsThemeLoaded"/>. Set and switched the same
        /// way as <see cref="IsThemeLoaded"/>.
        /// </summary>
        public static bool UsesTouchVariant { get; set; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>True when <paramref name="context"/> is showing a dark UI (its configuration's night mode is on).</summary>
        public static bool IsDark (Context context)
        {
            Configuration? configuration = context.Resources?.Configuration;
            return configuration != null
                && ((configuration.UiMode & UiMode.NightMask) == UiMode.NightYes);
        }

        /// <summary>The color to paint for <paramref name="color"/> in <paramref name="context"/>.</summary>
        public static ColorArgb Resolve (Context context, ThemedColor color)
        {
            if (IsThemeLoaded && FindPalette(context).TryGetColor(color.Key, out ColorArgb themed))
            {
                return themed;
            }

            return IsDark(context) ? color.Dark : color.Light;
        }

        /// <summary>The stops to paint for <paramref name="gradient"/> in <paramref name="context"/>, top to bottom; a themed solid color comes back as one stop.</summary>
        public static IReadOnlyList<AJutGradientStop> Resolve (Context context, ThemedGradient gradient)
        {
            if (IsThemeLoaded && FindPalette(context).TryGetPaint(gradient.Key, out AJutThemePaint? themed))
            {
                return themed.IsGradient ? themed.GradientStops : new[] { new AJutGradientStop(0.0, themed.Color) };
            }

            return IsDark(context) ? gradient.Dark : gradient.Light;
        }

        /// <summary>
        /// Sets a palette key to colors of the app's own while the AJut theme is loaded: the key, and its color in a light UI
        /// and in a dark one. Every AJut control, and every stock widget <see cref="StockControlTint"/> paints, that takes the
        /// key follows, through however many other keys: set AJut_Color_PrimaryHighlight and the accent, a checked button and a
        /// switch that is on all change. The touch variant takes it too.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Set an app's colors at startup, with <see cref="IsThemeLoaded"/>, before the first view is made. A view that is
        /// already showing isn't told: some of what it paints is looked up as it draws and some was looked up when it was
        /// made, so it can show both. To change a color while views are showing, set it and recreate the activity afterward
        /// (Activity.Recreate).
        /// </para>
        /// <para>
        /// AJut's highlight comes in shades, each a key of its own that isn't worked out from the others, so a brand color is
        /// set on all of them: AJut_Color_PrimaryHighlight, and the same name with Bright, Dark, Desat, and Tint after it. Three
        /// more have a blue of their own in at least one palette: AJut_Color_ListSelection, AJut_Color_ListSelectionBackground,
        /// and AJut_Color_TreeSelection. So does AJut_Brush_ButtonBackgroundPressed in the dark touch palette. Tint and
        /// ListSelectionBackground are laid over other colors, so give them a low alpha.
        /// </para>
        /// <para>
        /// A key has one color for light and one for dark, which the touch palettes share: setting one that AJut's touch
        /// palettes have a value of their own for (the button fills) replaces both.
        /// </para>
        /// <para>
        /// A key of the app's own is fine as well, for its own drawing through <see cref="Resolve(Context, ThemedColor)"/>. One
        /// AJut doesn't have is mentioned in the log, once logging is set up (<see cref="ApplicationUtilities.RunOnetimeSetup"/>),
        /// since it can also be a misspelled one. What Android draws from the
        /// activity's theme (a dialog, a menu, selected text) isn't reached from here: Theme.AJut's colors are resources, which
        /// an app declares again under the same names.
        /// </para>
        /// </remarks>
        public static void SetThemedColor (ThemedColor color) => g_appColors.SetColor(color.Key, color.Light, color.Dark);

        /// <summary>
        /// Sets a palette key to a top to bottom gradient of the app's own, the way <see cref="SetThemedColor"/> sets one color.
        /// It is for the keys controls paint as gradients: AJut_Brush_PopOutControlBackground, the face of a toggle strip, an
        /// EnumComboBox, a NumericEditor and a DateTimeEditIngressControl, and the ToggleStripButton keys, such as
        /// <see cref="AJutThemeKeys.ToggleStripButton_CheckedBackground"/>.
        /// </summary>
        /// <remarks>
        /// Everything else takes a key as one color, button fills included, and has none to take from a gradient: it falls back
        /// to a plain default that won't match the theme, and nothing says so. Before Android 10 a gradient's colors are spaced
        /// evenly, whatever its offsets.
        /// </remarks>
        public static void SetThemedGradient (ThemedGradient gradient) => g_appColors.SetGradient(gradient.Key, gradient.Light, gradient.Dark);

        /// <summary>
        /// Gives a key back what AJut's palette has for it, undoing <see cref="SetThemedColor"/> and <see cref="SetThemedGradient"/>.
        /// Fine to call for a key that was never set. Views already showing need their activity recreated, as with setting one.
        /// </summary>
        public static void RemoveThemedColor (string key) => g_appColors.Remove(key);

        /// <summary>A drawable that paints <paramref name="stops"/> top to bottom (or one solid color), with the given corner radii.</summary>
        public static GradientDrawable ToDrawable (IReadOnlyList<AJutGradientStop> stops, float[]? cornerRadii = null)
        {
            var drawable = new GradientDrawable();
            if (stops.Count == 1)
            {
                drawable.SetColor(stops[0].Color.ToAndroidColor());
            }
            else
            {
                drawable.SetOrientation(GradientDrawable.Orientation.TopBottom!);
                var colors = new int[stops.Count];
                var offsets = new float[stops.Count];
                for (int index = 0; index < stops.Count; ++index)
                {
                    colors[index] = stops[index].Color.ToAndroidColor().ToArgb();
                    offsets[index] = (float)stops[index].Offset;
                }

                if (OperatingSystem.IsAndroidVersionAtLeast(29))
                {
                    drawable.SetColors(colors, offsets);
                }
                else
                {
                    // Before Android 10 a gradient drawable spaces its colors evenly; close enough for a button's shading.
                    drawable.SetColors(colors);
                }
            }

            if (cornerRadii != null)
            {
                drawable.SetCornerRadii(cornerRadii);
            }

            return drawable;
        }

        /// <summary>The AJut palette for <paramref name="context"/>'s light or dark, with the app's own colors in it. It only applies while <see cref="IsThemeLoaded"/>.</summary>
        internal static AJutPalette.Table FindPalette (Context context) => g_appColors.For(IsDark(context), UsesTouchVariant);
    }
}
