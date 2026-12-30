namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Xml.Linq;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Reads the AJut.UX.WinUI3 palette files as XML and checks that every AJut_* key they reference is defined in each
    /// theme. WinUI only builds a resource entry on its first lookup, so a reference to a key that does not exist loads
    /// without complaint and only fails when something looks it up, which is why this is checked from the files rather
    /// than from a running app. The test project cannot create XAML objects (no UI thread), so XML is the only headless
    /// route to the palettes.
    /// </summary>
    [TestClass]
    public class WinUI3ThemeKeyReferenceTests
    {
        private const string kResourcesFolder = @"libs\AJut.UX.WinUI3\Resources";
        private const string kControlsFolder = @"libs\AJut.UX.WinUI3\Controls";
        private const string kUnthemedDefaultsName = "AJutCustomControlStylingDefaults";
        private const string kAliasingFile = "SystemColorAliasing.xaml";
        private const string kKeyPrefix = "AJut_";

        private static readonly string[] kThemes = ["Dark", "Light"];

        // Windows' own accent colors and its high contrast colors, which WinUI fills in itself rather than from a XAML file. The
        // accents are listed by name since the AJut theme adds accents of its own that start the same way (SystemAccentColor2).
        private const string kFrameworkHighContrastPrefix = "SystemColor";
        private static readonly string[] kFrameworkAccents =
        [
            "SystemAccentColor",
            "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
            "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3",
        ];

        private static readonly Regex kMarkupReference = new Regex(@"\{(?:ThemeResource|StaticResource)\s+(AJut_[A-Za-z0-9_]+)\s*\}", RegexOptions.Compiled);
        private static readonly Regex kAnyMarkupReference = new Regex(@"\{(?:ThemeResource|StaticResource)\s+([A-Za-z0-9_]+)\s*\}", RegexOptions.Compiled);
        private static readonly XNamespace kXamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

        // ===========[ Every referenced key exists ]===================================

        [TestMethod]
        public void ThemeKeys_EveryReferencedAJutKey_IsDefinedInDark ()
        {
            this.AssertEveryReferencedKeyIsDefined("Dark");
        }

        [TestMethod]
        public void ThemeKeys_EveryReferencedAJutKey_IsDefinedInLight ()
        {
            this.AssertEveryReferencedKeyIsDefined("Light");
        }

        // ===========[ Both palettes define the same keys ]===================================

        [TestMethod]
        public void ThemeKeys_EveryAJutKey_IsDefinedInBothPalettes ()
        {
            Dictionary<string, HashSet<string>> definedByTheme = kThemes.ToDictionary(theme => theme, theme => ReadDefinedKeys(PalettePath(theme)));
            List<string> gaps = new List<string>();
            foreach (string theme in kThemes)
            {
                foreach (string other in kThemes.Where(t => t != theme))
                {
                    foreach (string key in definedByTheme[theme].Except(definedByTheme[other]).OrderBy(k => k))
                    {
                        gaps.Add($"{key} is defined in {theme} but not in {other}");
                    }
                }
            }

            Assert.AreEqual(0, gaps.Count, "Palette keys missing from one theme:" + Environment.NewLine + string.Join(Environment.NewLine, gaps));
        }

        // ===========[ Every key resolves with no theme ]===================================

        [TestMethod]
        public void UnthemedKeys_EveryKeyAControlTakes_ResolvesWithNoTheme ()
        {
            // An app with no AJut theme merges XamlControlsResources and the unthemed defaults, so every key a control's XAML
            // takes has to come from one of those, or from the control's own file. A key only the theme's files define is
            // missing there, and a visual state that takes a missing key throws as it is entered.
            string controls = FolderAbove(kControlsFolder);
            string[] files = Directory.GetFiles(controls, "*.xaml");
            string[] defaults = files.Where(f => Path.GetFileName(f).StartsWith(kUnthemedDefaultsName, StringComparison.Ordinal)).ToArray();
            Assert.AreNotEqual(0, defaults.Length, $"No {kUnthemedDefaultsName} files in {controls}");

            HashSet<string> withNoTheme = ReadReachableKeys(FindWinUIGenericXaml());
            withNoTheme.UnionWith(defaults.SelectMany(ReadReachableKeys));

            List<string> gaps = new List<string>();
            foreach (string file in files)
            {
                HashSet<string> own = ReadKeys(file);
                IEnumerable<string> missing = ReadTakenKeys(file)
                    .Where(key => !own.Contains(key)
                        && !withNoTheme.Contains(key)
                        && !key.StartsWith(kFrameworkHighContrastPrefix, StringComparison.Ordinal)
                        && !kFrameworkAccents.Contains(key));
                gaps.AddRange(missing.OrderBy(k => k).Select(key => $"{Path.GetFileName(file)} takes {key}"));
            }

            Assert.AreEqual(0, gaps.Count, "Keys nothing defines with no AJut theme loaded:" + Environment.NewLine + string.Join(Environment.NewLine, gaps));
        }

        // ===========[ Helpers ]===================================

        private void AssertEveryReferencedKeyIsDefined (string theme)
        {
            HashSet<string> defined = ReadDefinedKeys(PalettePath(theme));
            HashSet<string> referenced = new HashSet<string>();
            referenced.UnionWith(ReadReferencedKeys(PalettePath(theme)));
            referenced.UnionWith(ReadReferencedKeys(Path.Combine(ResourcesRoot(), kAliasingFile)));

            List<string> gaps = referenced.Where(key => !defined.Contains(key)).OrderBy(k => k).ToList();
            Assert.AreEqual(0, gaps.Count, $"AJut keys referenced but never defined for {theme}:" + Environment.NewLine + string.Join(Environment.NewLine, gaps));
        }

        private static string PalettePath (string theme) => Path.Combine(ResourcesRoot(), $"{theme}ThemeColorsBase.xaml");

        private static string ResourcesRoot () => FolderAbove(kResourcesFolder);

        private static string FolderAbove (string relativeFolder)
        {
            // The test runs from its build output somewhere under the repo, so walk up until the folder appears.
            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, relativeFolder);
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException($"Could not find {relativeFolder} above {AppContext.BaseDirectory}");
        }

        // WinUI's own resources, from the package AJut.UX.WinUI3 was restored with, so the test reads the version in use
        private static string FindWinUIGenericXaml ()
        {
            string assetsPath = Path.Combine(FolderAbove(@"libs\AJut.UX.WinUI3\obj"), "project.assets.json");
            using JsonDocument assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
            string packagePath = assets.RootElement.GetProperty("libraries").EnumerateObject()
                .Where(library => library.Name.StartsWith("Microsoft.WindowsAppSDK.WinUI/", StringComparison.OrdinalIgnoreCase))
                .Select(library => library.Value.GetProperty("path").GetString())
                .FirstOrDefault();
            Assert.IsNotNull(packagePath, $"No WinUI package in {assetsPath}");

            string genericXaml = assets.RootElement.GetProperty("packageFolders").EnumerateObject()
                .Select(folder => Path.Combine(folder.Name, packagePath, @"lib\native\Microsoft.UI\Themes\generic.xaml"))
                .FirstOrDefault(File.Exists);
            Assert.IsNotNull(genericXaml, $"No generic.xaml in the WinUI package {packagePath}");
            return genericXaml;
        }

        // The keys an app that merges a dictionary can look up: its own, and those every one of its theme dictionaries has.
        // A key inside a template's or an element's own resources is not one of them.
        private static HashSet<string> ReadReachableKeys (string path)
        {
            XElement root = XDocument.Load(path).Root;
            HashSet<string> reachable = KeysOf(root);
            HashSet<string>[] perTheme = root.Elements()
                .Where(e => e.Name.LocalName == "ResourceDictionary.ThemeDictionaries")
                .SelectMany(e => e.Elements())
                .Select(KeysOf)
                .ToArray();
            if (perTheme.Length > 0)
            {
                reachable.UnionWith(perTheme[0].Where(key => perTheme.All(theme => theme.Contains(key))));
            }

            return reachable;

            static HashSet<string> KeysOf (XElement dictionary) => dictionary.Elements()
                .Select(e => e.Attribute(kXamlNamespace + "Key")?.Value)
                .OfType<string>()
                .ToHashSet();
        }

        // Every key a file defines, WinUI's and AJut's alike
        private static HashSet<string> ReadKeys (string path)
        {
            return XDocument.Load(path).Descendants()
                .Select(e => e.Attribute(kXamlNamespace + "Key")?.Value)
                .OfType<string>()
                .ToHashSet();
        }

        // Every key a file takes, WinUI's and AJut's alike
        private static HashSet<string> ReadTakenKeys (string path)
        {
            XAttribute[] attributes = XDocument.Load(path).Descendants().SelectMany(e => e.Attributes()).ToArray();
            return attributes.Where(a => a.Name.LocalName == "ResourceKey").Select(a => a.Value)
                .Concat(attributes.SelectMany(a => kAnyMarkupReference.Matches(a.Value)).Select(m => m.Groups[1].Value))
                .ToHashSet();
        }

        private static HashSet<string> ReadDefinedKeys (string path)
        {
            XDocument doc = XDocument.Load(path);
            return doc.Descendants()
                .Select(e => e.Attribute(kXamlNamespace + "Key")?.Value)
                .Where(key => key != null && key.StartsWith(kKeyPrefix, StringComparison.Ordinal))
                .ToHashSet();
        }

        private static HashSet<string> ReadReferencedKeys (string path)
        {
            XDocument doc = XDocument.Load(path);
            HashSet<string> referenced = new HashSet<string>();
            foreach (XElement element in doc.Descendants())
            {
                foreach (XAttribute attribute in element.Attributes())
                {
                    // A StaticResource element aliasing one key to another names the target with ResourceKey.
                    if (attribute.Name.LocalName == "ResourceKey" && attribute.Value.StartsWith(kKeyPrefix, StringComparison.Ordinal))
                    {
                        referenced.Add(attribute.Value);
                        continue;
                    }

                    foreach (Match match in kMarkupReference.Matches(attribute.Value))
                    {
                        referenced.Add(match.Groups[1].Value);
                    }
                }
            }

            return referenced;
        }
    }
}
