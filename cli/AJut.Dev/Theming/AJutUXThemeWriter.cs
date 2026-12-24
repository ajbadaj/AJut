namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Writes the theme into AJut.UX's C# tables, which AppKit, UIKit, Android and GTK read as they run
    /// </summary>
    public static class AJutUXThemeWriter
    {
        public const string kFolder = "libs/AJut.UX/Theming";
        public const string kKeysFile = "AJutThemeKeys.cs";

        private const string kEntryIndent = "                ";
        private const string kConstantIndent = "        ";
        private const string kTableEnd = "};";

        private static readonly Regex kConstantName = new Regex(@"^[A-Za-z_]\w*$", RegexOptions.CultureInvariant);

        public static IEnumerable<ThemeTextFile> Write (AJutTheme theme, string checkoutFolder)
        {
            yield return WritePalette(checkoutFolder, "AJutPalette.Light.cs", theme.Light);
            yield return WritePalette(checkoutFolder, "AJutPalette.Dark.cs", theme.Dark);
            yield return WritePalette(checkoutFolder, "AJutPalette.LightTouch.cs", theme.LightTouchChanges);
            yield return WritePalette(checkoutFolder, "AJutPalette.DarkTouch.cs", theme.DarkTouchChanges);
            yield return WriteKeys(checkoutFolder, theme);
        }

        private static ThemeTextFile WritePalette (string checkoutFolder, string fileName, ThemeTable palette)
        {
            // "{" opens the namespace, the class and the method before it opens the table, so the table's is the one after the
            // line that makes it
            bool isPastTheReturn = false;
            ThemeTextFile file = ThemeTextFile.Read(checkoutFolder, $"{kFolder}/{fileName}");
            file.Rewrite(
                line =>
                {
                    isPastTheReturn |= line.StartsWith("return new Dictionary<");
                    return isPastTheReturn && line == "{";
                },
                line => line == kTableEnd,
                KeyedLineSyntax.CSharpEntry,
                palette.Entries.Select(EntryLine).ToList()
            );
            return file;
        }

        private static ThemeTextFile WriteKeys (string checkoutFolder, AJutTheme theme)
        {
            ThemeTextFile file = ThemeTextFile.Read(checkoutFolder, $"{kFolder}/{kKeysFile}");

            // 1. A constant for each of AJut's own keys, and none for WinUI's
            bool isPastTheClass = false;
            file.Rewrite(
                line =>
                {
                    isPastTheClass |= line == "public static class AJutThemeKeys";
                    return isPastTheClass && line == "{";
                },
                line => line.StartsWith("private static readonly Dictionary<"),
                KeyedLineSyntax.CSharpConstant,
                theme.ControlKeys.Entries.Concat(theme.WindowChromeKeys.Entries).Select(ConstantLine).ToList()
            );

            // 2. What each key points at, in a block for each XAML file under a line that names it
            WriteBlock(theme.ControlKeys, theme.WindowChromeKeys.Name);
            WriteBlock(theme.WindowChromeKeys, theme.StockKeys.Name);
            WriteBlock(theme.StockKeys, null);
            return file;

            void WriteBlock (ThemeTable keys, string nextFile)
            {
                file.Rewrite(
                    line => line == Heading(keys.Name),
                    line => line == (nextFile == null ? kTableEnd : Heading(nextFile)),
                    KeyedLineSyntax.CSharpEntry,
                    keys.Entries.Select(EntryLine).ToList()
                );
            }

            static string Heading (string xamlFile) => $"// ------ {xamlFile}";
        }

        // ===========[ Helper Methods ]===================================
        private static KeyedLines ConstantLine (ThemeEntry entry)
        {
            string name = entry.Key.StartsWith(WinUI3ThemeReader.kAJutPrefix) ? entry.Key[WinUI3ThemeReader.kAJutPrefix.Length..] : String.Empty;
            if (!kConstantName.IsMatch(name))
            {
                throw new AJutDevException(eExitCode.Failed, $"{entry.Key} is one of AJut's own keys, so it has to be {WinUI3ThemeReader.kAJutPrefix} and then a name C# can give a constant.");
            }

            return new KeyedLines(entry.Key, [$"{kConstantIndent}public const string {name} = \"{entry.Key}\";"], Group: name.Split('_')[0]);
        }

        private static KeyedLines EntryLine (ThemeEntry entry)
        {
            return new KeyedLines(entry.Key, [$"{kEntryIndent}{{ \"{entry.Key}\", {ValueText(entry.Value)} }},"]);
        }

        private static string ValueText (ThemeValue value)
        {
            return value switch
            {
                AliasValue alias => $"Alias(\"{alias.Key}\"{OpacityText(alias.Opacity)})",
                ColorValue color => $"Solid({ColorText(color.Color)}{OpacityText(color.Opacity)})",
                GradientValue gradient => $"Gradient({String.Join(", ", gradient.Stops.Select(StopText))})",
                NumberValue number => $"Double({NumberText(number.Number)})",
                _ => throw new NotSupportedException($"{value.GetType().Name} has no C# form"),
            };
        }

        private static string StopText (ThemeStop stop)
        {
            return $"Stop({NumberText(stop.Offset)}, {(stop.ColorKey == null ? ColorText(stop.Color) : $"\"{stop.ColorKey}\"")})";
        }

        private static string OpacityText (ThemeNumber opacity) => opacity.Value == 1.0 ? String.Empty : $", {NumberText(opacity)}";

        private static string ColorText (ThemeColor color) => $"0x{color.Argb:X8}";

        /// <summary>At least one decimal, so that the C# reads as the double it is</summary>
        private static string NumberText (ThemeNumber number) => number.Value.ToString("0.0###############", CultureInfo.InvariantCulture);
    }
}
