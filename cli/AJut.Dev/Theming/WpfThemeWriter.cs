namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Xml;
    using System.Xml.Linq;

    /// <summary>
    /// Writes the palettes and touch overlays of AJut.UX.Wpf. The brushes its styles take are chosen in the styles themselves, so
    /// WPF has none of the control and stock keys, and nothing here writes any.
    /// </summary>
    public static class WpfThemeWriter
    {
        public const string kFolder = "libs/AJut.UX.Wpf/Resources";

        private const string kColorPrefix = "AJut_Color_";
        private const string kBrushPrefix = "AJut_Brush_";
        private const string kDoublePrefix = "AJut_Double_";
        private const string kIndent = "    ";

        public static IEnumerable<ThemeTextFile> Write (AJutTheme theme, string checkoutFolder)
        {
            ThemeTable light = theme.Light.LayOver(WpfThemeDifferences.kOwnLightValues);
            yield return WriteFile(theme, checkoutFolder, "LightThemeColorsBase.xaml", light, light);
            yield return WriteFile(theme, checkoutFolder, "DarkThemeColorsBase.xaml", theme.Dark, theme.Dark);

            // An overlay goes over the palette in the app, so it has only what touch changes, worked out as it reads on top
            yield return WriteFile(theme, checkoutFolder, "LightTouchThemeColorsOverlay.xaml", theme.LightTouchChanges, light.LayOver(theme.LightTouchChanges));
            yield return WriteFile(theme, checkoutFolder, "DarkTouchThemeColorsOverlay.xaml", theme.DarkTouchChanges, theme.Dark.LayOver(theme.DarkTouchChanges));
        }

        /// <param name="table">The keys the file gives</param>
        /// <param name="palette">Everything those keys can point at</param>
        private static ThemeTextFile WriteFile (AJutTheme theme, string checkoutFolder, string fileName, ThemeTable table, ThemeTable palette)
        {
            palette = palette.LayOver(new ThemeTable(palette.Name, WpfThemeDifferences.kOnlyInWpf));
            bool isInTheOpeningTag = false;
            ThemeTextFile file = ThemeTextFile.Read(checkoutFolder, $"{kFolder}/{fileName}");
            file.Rewrite(
                line =>
                {
                    isInTheOpeningTag |= line.StartsWith("<ResourceDictionary ");
                    return isInTheOpeningTag && line.EndsWith('>');
                },
                line => line == "</ResourceDictionary>",
                KeyedLineSyntax.Xml,
                WpfThemeDifferences.KeysOf(table).Select(entry => new KeyedLines(entry.Key, WriteElement(theme, palette, entry.Key))).ToList()
            );

            // A number in a touch overlay would need a namespace the overlays don't declare, for one
            try
            {
                XDocument.Parse(file.Text);
            }
            catch (XmlException exc)
            {
                throw new AJutDevException(eExitCode.Failed, $"{file.Name} wouldn't be sound xml with the theme written into it: {exc.Message}", exc);
            }

            return file;
        }

        private static IReadOnlyList<string> WriteElement (AJutTheme theme, ThemeTable palette, string key)
        {
            // A brush takes a color by its key when WPF has the key, so that an app that changes the color changes the brush with
            // it. Everything else gives its value: a color that is another key's, and a brush that is another brush. A
            // StaticResource would be the way to point one at the other, and it's looked up once, as the file loads, so it comes
            // to the same thing.
            if (key.StartsWith(kColorPrefix) && theme.Resolve(palette, key) is ColorValue color && color.Opacity.Value == 1.0)
            {
                return [$"{kIndent}<Color x:Key=\"{key}\">{color.Color.Text}</Color>"];
            }

            if (key.StartsWith(kDoublePrefix) && theme.Resolve(palette, key) is NumberValue number)
            {
                return [$"{kIndent}<sys:Double x:Key=\"{key}\">{number.Number.Text}</sys:Double>"];
            }

            if (key.StartsWith(kBrushPrefix))
            {
                switch (theme.Resolve(palette, key, IsColorInWpf))
                {
                    case AliasValue alias:
                        return [WriteBrush(key, Reference(alias.Key), alias.Opacity)];

                    case ColorValue solid:
                        return [WriteBrush(key, solid.Color.Text, solid.Opacity)];

                    case GradientValue gradient:
                        return
                        [
                            $"{kIndent}<LinearGradientBrush x:Key=\"{key}\" StartPoint=\"0,0\" EndPoint=\"0,1\">",
                            .. gradient.Stops.Select(stop => $"{kIndent}{kIndent}<GradientStop Offset=\"{stop.Offset.Text}\" Color=\"{StopColor(stop)}\"/>"),
                            $"{kIndent}</LinearGradientBrush>",
                        ];
                }
            }

            throw new AJutDevException(eExitCode.Failed, $"{palette.Name} gives {key} something other than its name says: {kColorPrefix}* is a color, {kBrushPrefix}* a brush, and {kDoublePrefix}* a number.");

            bool IsColorInWpf (string name) => name.StartsWith(kColorPrefix) && !WpfThemeDifferences.kLeftOut.Contains(name);

            string StopColor (ThemeStop stop)
            {
                if (stop.ColorKey == null)
                {
                    return stop.Color.Text;
                }

                if (IsColorInWpf(stop.ColorKey))
                {
                    return Reference(stop.ColorKey);
                }

                return theme.Resolve(palette, stop.ColorKey, IsColorInWpf) switch
                {
                    AliasValue { Opacity.Value: 1.0 } alias => Reference(alias.Key),
                    ColorValue { Opacity.Value: 1.0 } solid => solid.Color.Text,
                    _ => throw new AJutDevException(eExitCode.Failed, $"{key} has a stop that takes {stop.ColorKey}, which isn't a plain color."),
                };
            }
        }

        // ===========[ Helper Methods ]===================================
        private static string WriteBrush (string key, string color, ThemeNumber opacity)
        {
            string opacityAttribute = opacity.Value == 1.0 ? String.Empty : $" Opacity=\"{opacity.Text}\"";
            return $"{kIndent}<SolidColorBrush x:Key=\"{key}\" Color=\"{color}\"{opacityAttribute}/>";
        }

        private static string Reference (string key) => $"{{DynamicResource {key}}}";
    }
}
