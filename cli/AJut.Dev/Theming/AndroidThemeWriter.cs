namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Writes the colors of AJut.UX.Android's Theme.AJut style. Android reads the style as xml, so it can't ask AJut.UX for them
    /// the way AJut's own Android controls do.
    /// </summary>
    public static class AndroidThemeWriter
    {
        public const string kFolder = "libs/AJut.UX.Android/Resources";

        private const string kFileName = "ajut_theme.xml";

        // The keys and the opacity are those of MobileLook.StockControls in AJut.UX, which tints Android's widgets as the app
        // runs: Accent, CheckBoxUnchecked, and TextSelection at TextSelectionOpacity. AndroidAJutThemeTests holds the two to
        // each other.
        private static readonly StyleColor[] kColors =
        [
            new StyleColor("ajut_accent", "SystemAccentColor", 1f),
            new StyleColor("ajut_control_normal", "AJut_Brush_UnderstatedText", 1f),
            new StyleColor("ajut_text_selection", "TextControlSelectionHighlightColor", 0.4f),
        ];

        public static IEnumerable<ThemeTextFile> Write (AJutTheme theme, string checkoutFolder)
        {
            yield return WriteFile(theme, checkoutFolder, "values", theme.Light);
            yield return WriteFile(theme, checkoutFolder, "values-night", theme.Dark);
        }

        private static ThemeTextFile WriteFile (AJutTheme theme, string checkoutFolder, string folder, ThemeTable palette)
        {
            ThemeTextFile file = ThemeTextFile.Read(checkoutFolder, $"{kFolder}/{folder}/{kFileName}");
            file.Rewrite(
                line => line == "<resources>",
                line => line.StartsWith("<style "),
                KeyedLineSyntax.Xml,
                kColors.Select(color => new KeyedLines(color.Name, [$"  <color name=\"{color.Name}\">#{ArgbOf(theme, palette, color):X8}</color>"])).ToList()
            );
            return file;
        }

        private static uint ArgbOf (AJutTheme theme, ThemeTable palette, StyleColor color)
        {
            const int kAlphaShift = 24;
            const uint kColorMask = 0x00FFFFFF;

            if (theme.Resolve(palette, color.Key) is not ColorValue value)
            {
                throw new AJutDevException(eExitCode.Failed, $"{color.Name} on Android takes {color.Key}, which isn't a solid color in {palette.Name}.");
            }

            // Rounded and then cut off, as AJutThemePaint and then Android do it, so that this and the running app agree to the last bit
            byte keyAlpha = (byte)Math.Round((value.Color.Argb >> kAlphaShift) * value.Opacity.Value);
            byte alpha = (byte)(keyAlpha * color.Opacity);
            return ((uint)alpha << kAlphaShift) | (value.Color.Argb & kColorMask);
        }

        /// <summary>A color of the style, the theme key it takes, and the opacity it's laid down at</summary>
        private sealed record StyleColor (string Name, string Key, float Opacity);
    }
}
