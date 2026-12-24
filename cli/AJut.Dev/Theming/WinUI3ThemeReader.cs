namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Xml;
    using System.Xml.Linq;

    /// <summary>
    /// Reads the AJut theme out of AJut.UX.WinUI3's XAML, which is where it's kept. Anything in those files that the other
    /// stacks have no way to say stops the read, so that nothing is ever left out quietly.
    /// </summary>
    public static class WinUI3ThemeReader
    {
        public const string kFolder = "libs/AJut.UX.WinUI3/Resources";
        public const string kLightFile = "LightThemeColorsBase.xaml";
        public const string kDarkFile = "DarkThemeColorsBase.xaml";
        public const string kLightTouchFile = "LightTouchThemeColorsBase.xaml";
        public const string kDarkTouchFile = "DarkTouchThemeColorsBase.xaml";
        public const string kControlKeysFile = "AJutThemeMapAliasing.xaml";
        public const string kWindowChromeFile = "AJut.UX_Overrides.xaml";
        public const string kStockKeysFile = "SystemColorAliasing.xaml";

        /// <summary>What every key of AJut's own starts with</summary>
        public const string kAJutPrefix = "AJut_";

        private static readonly XNamespace kXaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        private static readonly XName kKey = kXaml + "Key";
        private static readonly Regex kReference = new Regex(@"^\{(?:ThemeResource|StaticResource)\s+(?<key>\w+)\s*\}$", RegexOptions.CultureInvariant);

        public static AJutTheme Read (string checkoutFolder)
        {
            string folder = Path.Combine(checkoutFolder, kFolder);
            AJutTheme theme = new AJutTheme
            {
                Light = ReadKeys(folder, kLightFile),
                Dark = ReadKeys(folder, kDarkFile),
                LightTouchChanges = ReadKeys(folder, kLightTouchFile, mergedFile: kLightFile),
                DarkTouchChanges = ReadKeys(folder, kDarkTouchFile, mergedFile: kDarkFile),
                ControlKeys = ReadKeys(folder, kControlKeysFile),
                WindowChromeKeys = ReadStyleSetters(folder, kWindowChromeFile),
                StockKeys = ReadKeys(folder, kStockKeysFile),
            };

            theme.ThrowIfAnyKeyIsInTwoFiles();
            theme.ThrowIfAnyKeyLeadsNowhere();
            return theme;
        }

        /// <param name="mergedFile">The palette a touch palette changes, the only file any of these can merge in</param>
        private static ThemeTable ReadKeys (string folder, string file, string mergedFile = null)
        {
            List<ThemeEntry> entries = new List<ThemeEntry>();
            foreach (XElement element in Load(folder, file).Elements())
            {
                if (element.Name.LocalName == "ResourceDictionary.MergedDictionaries")
                {
                    ThrowIfItMergesMore(file, element, mergedFile);
                    continue;
                }

                // Corners are WinUI3's alone: the other stacks take colors and numbers from the theme, and nothing else
                if (element.Name.LocalName == "CornerRadius")
                {
                    continue;
                }

                string key = (string)element.Attribute(kKey) ?? throw Problem(file, element, $"a {element.Name.LocalName} has no x:Key.");
                entries.Add(new ThemeEntry(key, ReadValue(file, element)));
            }

            return BuildTable(file, entries);
        }

        /// <summary>
        /// The window chrome's brushes. WinUI3 gives them to the control through a style, so each setter becomes the key
        /// AJut_Control_Property, which is what the stacks without that style ask for.
        /// </summary>
        private static ThemeTable ReadStyleSetters (string folder, string file)
        {
            List<ThemeEntry> entries = new List<ThemeEntry>();
            foreach (XElement style in Load(folder, file).Elements())
            {
                string control = ((string)style.Attribute("TargetType"))?.Split(':').Last();
                if (style.Name.LocalName != "Style" || control == null)
                {
                    throw Problem(file, style, $"only styles with a TargetType are expected here, and this is a {style.Name.LocalName}.");
                }

                foreach (XElement setter in style.Elements())
                {
                    string property = (string)setter.Attribute("Property");
                    string key = ReferenceOrNull((string)setter.Attribute("Value"));
                    if (property == null || key == null)
                    {
                        throw Problem(file, setter, "a setter has to give a Property a theme key as its Value.");
                    }

                    entries.Add(new ThemeEntry($"{kAJutPrefix}{control}_{property}", new AliasValue(key, ThemeNumber.One)));
                }
            }

            return BuildTable(file, entries);
        }

        private static ThemeValue ReadValue (string file, XElement element)
        {
            switch (element.Name.LocalName)
            {
                case "StaticResource":
                    ThrowIfItSaysMore(file, element, "ResourceKey");
                    return new AliasValue(ReadAttribute(file, element, "ResourceKey"), ThemeNumber.One);

                case "SolidColorBrush":
                    ThrowIfItSaysMore(file, element, "Color", "Opacity");
                    ThemeNumber opacity = element.Attribute("Opacity") == null ? ThemeNumber.One : ReadNumber(file, element, ReadAttribute(file, element, "Opacity"));
                    string color = ReadAttribute(file, element, "Color");
                    return ReferenceOrNull(color) is string key
                        ? new AliasValue(key, opacity)
                        : new ColorValue(ReadColor(file, element, color), opacity);

                case "Color":
                    ThrowIfItSaysMore(file, element);
                    return new ColorValue(ReadColor(file, element, element.Value), ThemeNumber.One);

                case "Double":
                    ThrowIfItSaysMore(file, element);
                    return new NumberValue(ReadNumber(file, element, element.Value));

                case "LinearGradientBrush":
                    ThrowIfItSaysMore(file, element, "StartPoint", "EndPoint");
                    if (ReadAttribute(file, element, "StartPoint") != "0,0" || ReadAttribute(file, element, "EndPoint") != "0,1")
                    {
                        throw Problem(file, element, "a gradient has to run from the top (0,0) to the bottom (0,1), the only kind every stack draws.");
                    }

                    return new GradientValue(element.Elements().Select(stop => ReadStop(file, stop)).ToList());

                default:
                    throw Problem(file, element, $"ajut.dev doesn't know how to write a {element.Name.LocalName} on the other stacks.");
            }
        }

        private static ThemeStop ReadStop (string file, XElement stop)
        {
            if (stop.Name.LocalName != "GradientStop")
            {
                throw Problem(file, stop, $"a gradient holds GradientStops, and this is a {stop.Name.LocalName}.");
            }

            ThrowIfItSaysMore(file, stop, "Offset", "Color");
            ThemeNumber offset = ReadNumber(file, stop, ReadAttribute(file, stop, "Offset"));
            string color = ReadAttribute(file, stop, "Color");
            return ReferenceOrNull(color) is string key
                ? new ThemeStop(offset, null, key)
                : new ThemeStop(offset, ReadColor(file, stop, color), null);
        }

        // ===========[ Helper Methods ]===================================
        private static XElement Load (string folder, string file)
        {
            try
            {
                return XDocument.Load(Path.Combine(folder, file), LoadOptions.SetLineInfo).Root;
            }
            catch (Exception exc) when (exc is IOException or UnauthorizedAccessException or XmlException)
            {
                throw new AJutDevException(eExitCode.Failed, $"{kFolder}/{file} couldn't be read: {exc.Message}", exc);
            }
        }

        private static ThemeTable BuildTable (string file, List<ThemeEntry> entries)
        {
            string twice = entries.GroupBy(entry => entry.Key).FirstOrDefault(group => group.Count() > 1)?.Key;
            return twice == null
                ? new ThemeTable(file, entries)
                : throw new AJutDevException(eExitCode.Failed, $"{kFolder}/{file} has {twice} twice.");
        }

        private static string ReadAttribute (string file, XElement element, string name)
        {
            return (string)element.Attribute(name) ?? throw Problem(file, element, $"a {element.Name.LocalName} has no {name}.");
        }

        private static ThemeColor ReadColor (string file, XElement element, string text)
        {
            return ThemeColor.ParseOrNull(text) ?? throw Problem(file, element, $"'{text}' isn't a color ajut.dev can read. It reads #RGB, #ARGB, #RRGGBB, #AARRGGBB, and Transparent.");
        }

        private static ThemeNumber ReadNumber (string file, XElement element, string text)
        {
            return ThemeNumber.ParseOrNull(text) ?? throw Problem(file, element, $"'{text}' isn't a number.");
        }

        private static void ThrowIfItSaysMore (string file, XElement element, params string[] known)
        {
            XAttribute unknown = element.Attributes().FirstOrDefault(attribute => attribute.Name != kKey && !known.Contains(attribute.Name.ToString()));
            if (unknown != null)
            {
                throw Problem(file, element, $"ajut.dev doesn't know how to write a {element.Name.LocalName}'s {unknown.Name.LocalName} on the other stacks.");
            }

            XElement inside = element.Elements().FirstOrDefault();
            if (inside != null && element.Name.LocalName != "LinearGradientBrush")
            {
                throw Problem(file, inside, $"ajut.dev doesn't know how to write what's inside a {element.Name.LocalName} on the other stacks.");
            }
        }

        private static void ThrowIfItMergesMore (string file, XElement merged, string expectedFile)
        {
            foreach (XElement dictionary in merged.Elements())
            {
                string source = (string)dictionary.Attribute("Source");
                if (expectedFile == null || source?.Split('/').Last() != expectedFile || dictionary.HasElements)
                {
                    throw Problem(file, dictionary, $"this merges in {source ?? "keys of its own"}, which ajut.dev doesn't read, so the keys in it would be left out.");
                }
            }
        }

        private static string ReferenceOrNull (string text)
        {
            Match reference = kReference.Match(text ?? String.Empty);
            return reference.Success ? reference.Groups["key"].Value : null;
        }

        private static AJutDevException Problem (string file, XElement element, string what)
        {
            return new AJutDevException(eExitCode.Failed, $"{kFolder}/{file}({((IXmlLineInfo)element).LineNumber}): {what}");
        }
    }
}
