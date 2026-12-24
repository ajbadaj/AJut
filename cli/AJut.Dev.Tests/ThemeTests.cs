namespace AJut.Dev.UnitTests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// ajut.dev theme: that the files in this repository are what it writes, and what it does to a copy of them when the WinUI3
    /// XAML changes
    /// </summary>
    [TestClass]
    public class ThemeTests
    {
        private const string kLightXaml = "libs/AJut.UX.WinUI3/Resources/LightThemeColorsBase.xaml";
        private const string kLightTouchXaml = "libs/AJut.UX.WinUI3/Resources/LightTouchThemeColorsBase.xaml";
        private const string kControlXaml = "libs/AJut.UX.WinUI3/Resources/AJutThemeMapAliasing.xaml";
        private const string kStockXaml = "libs/AJut.UX.WinUI3/Resources/SystemColorAliasing.xaml";
        private const string kLightTable = "libs/AJut.UX/Theming/AJutPalette.Light.cs";
        private const string kLightTouchTable = "libs/AJut.UX/Theming/AJutPalette.LightTouch.cs";
        private const string kKeys = "libs/AJut.UX/Theming/AJutThemeKeys.cs";
        private const string kDarkTouchXaml = "libs/AJut.UX.WinUI3/Resources/DarkTouchThemeColorsBase.xaml";
        private const string kWpfLight = "libs/AJut.UX.Wpf/Resources/LightThemeColorsBase.xaml";
        private const string kWpfDark = "libs/AJut.UX.Wpf/Resources/DarkThemeColorsBase.xaml";
        private const string kWpfDarkTouch = "libs/AJut.UX.Wpf/Resources/DarkTouchThemeColorsOverlay.xaml";

        private const string kPrimary = """<Color x:Key="AJut_Color_PrimaryHighlight">""";
        private const string kPanelBorder = """<Color x:Key="AJut_Color_PanelBorder">""";
        private const string kListBorder = """<Color x:Key="AJut_Color_ListBorder">""";

        /// <summary>A key near the middle of the control keys, stated on one line, with the same control's keys around it</summary>
        private const string kControlKey = "AJut_NumericEditor_FocusBorderBrush";

        private static string g_repository;
        private static string[] g_themeFiles;

        private string m_folder;
        private StringWriter m_output;
        private StringWriter m_errors;

        [ClassInitialize]
        public static void SetupAll (TestContext context)
        {
            g_repository = AJutCheckout.FindAround(AppContext.BaseDirectory).Folder;
            g_themeFiles = ThemeWriter.Write(g_repository).Select(file => file.Name)
                .Concat(Directory.GetFiles(Path.Combine(g_repository, WinUI3ThemeReader.kFolder)).Select(file => Path.GetRelativePath(g_repository, file)))
                .Append(AJutCheckout.kPropsPath)
                .ToArray();
        }

        [TestInitialize]
        public void Setup ()
        {
            m_folder = Path.Combine(AppContext.BaseDirectory, "_scratch", Guid.NewGuid().ToString("N"));
            m_output = new StringWriter();
            m_errors = new StringWriter();

            // A copy of just enough of the repository for ajut.dev to take it for a checkout and find the theme in it
            foreach (string file in g_themeFiles)
            {
                string copy = Path.Combine(m_folder, file);
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(Path.Combine(g_repository, file), copy);
            }
        }

        [TestCleanup]
        public void Teardown ()
        {
            foreach (string file in Directory.GetFiles(m_folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(m_folder, recursive: true);
        }

        // ===========[ This repository ]===================================
        [TestMethod]
        public void TheRepositorysFiles_AreWhatThemeWriteGives ()
        {
            IReadOnlyList<ThemeTextFile> files = ThemeWriter.Write(g_repository);

            string outOfStep = String.Join(Environment.NewLine, files
                .Where(file => !file.IsInStep)
                .Select(file => $"{file.Name}: {String.Join(", ", file.Added.Concat(file.Changed).Concat(file.Removed))}"));
            Assert.AreEqual(String.Empty, outOfStep, "These don't follow the WinUI3 XAML. Run ajut.dev theme write.");
        }

        // ===========[ Writing ]===================================
        [TestMethod]
        [DataRow("#123", "Solid(0xFF112233)")]
        [DataRow("#8123", "Solid(0x88112233)")]
        [DataRow("#a1b2c3", "Solid(0xFFA1B2C3)")]
        [DataRow("#80A1B2C3", "Solid(0x80A1B2C3)")]
        [DataRow("Transparent", "Solid(0x00FFFFFF)")]
        public async Task Write_AChangedColor_ChangesItsOwnLineAndNoOther (string color, string expected)
        {
            string[] before = this.ReadLines(kLightTable);
            this.Replace(kLightXaml, $"{kPanelBorder}#CECECE<", $"{kPanelBorder}{color}<");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string[] after = this.ReadLines(kLightTable);
            Assert.AreEqual(before.Length, after.Length);
            string[] changed = after.Where((line, index) => line != before[index]).ToArray();
            CollectionAssert.AreEqual(new[] { $$"""                { "AJut_Color_PanelBorder", {{expected}} },""" }, changed);
        }

        [TestMethod]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="{ThemeResource AJut_Color_NormalText}"/>""", """Alias("AJut_Color_NormalText")""")]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="{ThemeResource AJut_Color_NormalText}" Opacity="0.45"/>""", """Alias("AJut_Color_NormalText", 0.45)""")]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="{ThemeResource AJut_Color_NormalText}" Opacity="1"/>""", """Alias("AJut_Color_NormalText")""")]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="#123" Opacity="0.5"/>""", "Solid(0xFF112233, 0.5)")]
        [DataRow("""<StaticResource x:Key="AJut_X_Y" ResourceKey="AJut_Brush_PopupBackground"/>""", """Alias("AJut_Brush_PopupBackground")""")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_X_Y" StartPoint="0,0" EndPoint="0,1"><GradientStop Offset="0.00" Color="#123"/><GradientStop Offset="1" Color="{ThemeResource AJut_Color_NormalText}"/></LinearGradientBrush>""", """Gradient(Stop(0.0, 0xFF112233), Stop(1.0, "AJut_Color_NormalText"))""")]
        public async Task Write_ANewKey_IsWrittenInTheFormItsXamlTakes (string xaml, string expected)
        {
            this.PutAfterKey(kControlXaml, kControlKey, xaml);

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            StringAssert.Contains(this.Read(kKeys), $$"""{ "AJut_X_Y", {{expected}} },""");
        }

        [TestMethod]
        public async Task Write_ANewControlKey_GoesInAfterTheKeyItFollowsInTheXaml ()
        {
            this.PutAfterKey(kControlXaml, kControlKey, """<SolidColorBrush x:Key="AJut_NumericEditor_New" Color="#123"/>""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string[] keys = this.ReadLines(kKeys);
            int constant = Array.IndexOf(keys, """        public const string NumericEditor_New = "AJut_NumericEditor_New";""");
            int entry = Array.IndexOf(keys, """                { "AJut_NumericEditor_New", Solid(0xFF112233) },""");
            StringAssert.Contains(keys[constant - 1], $"\"{kControlKey}\"");
            StringAssert.Contains(keys[entry - 1], $"\"{kControlKey}\"");
        }

        [TestMethod]
        public async Task Write_AKeyOfANewControl_StartsAGroupOfConstants ()
        {
            this.PutAfterKey(kControlXaml, kControlKey, """<SolidColorBrush x:Key="AJut_NewControl_New" Color="#123"/>""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string[] keys = this.ReadLines(kKeys);
            int constant = Array.IndexOf(keys, """        public const string NewControl_New = "AJut_NewControl_New";""");
            Assert.AreEqual(String.Empty, keys[constant - 1]);
            StringAssert.Contains(keys[constant - 2], $"\"{kControlKey}\"");
        }

        [TestMethod]
        public async Task Write_ANewStockKey_GetsNoConstant ()
        {
            this.PutAfterKey(kStockXaml, "ToolTipForegroundBrush", """<StaticResource x:Key="NewStockBrush" ResourceKey="AJut_Brush_NormalText"/>""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string keys = this.Read(kKeys);
            StringAssert.Contains(keys, """{ "NewStockBrush", Alias("AJut_Brush_NormalText") },""");
            Assert.IsFalse(keys.Contains("public const string NewStockBrush"));
        }

        [TestMethod]
        public async Task Write_AKeyThatIsGone_ComesOutAndLeavesItsComment ()
        {
            string[] before = this.ReadLines(kKeys);
            this.TakeOutKey(kControlXaml, "AJut_FlatTreeItemRow_ExpanderGlyphPointerOverForeground");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string[] after = this.ReadLines(kKeys);
            CollectionAssert.AreEqual(before.Where(line => !line.Contains("ExpanderGlyphPointerOverForeground")).ToArray(), after.ToArray());
            Assert.IsTrue(after.Any(line => line.Contains("The expand and collapse chevron under the pointer and pressed")));
            StringAssert.Contains(m_output.ToString(), "gone: AJut_FlatTreeItemRow_ExpanderGlyphPointerOverForeground (the comment above it is still there)");
        }

        [TestMethod]
        public async Task Write_AColorTouchChanges_StaysOutOfTheBasePalette ()
        {
            string before = this.Read(kLightTable);
            this.Replace(kLightTouchXaml, "#C9C9C9", "#123456");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            Assert.AreEqual(before, this.Read(kLightTable));
            StringAssert.Contains(this.Read(kLightTouchTable), """{ "AJut_Brush_ControlBackgroundHover", Solid(0xFF123456) },""");
        }

        [TestMethod]
        [DataRow("\n", false)]
        [DataRow("\r\n", true)]
        public async Task Write_KeepsTheLineEndingsAndTheByteOrderMark (string newLine, bool hasByteOrderMark)
        {
            string path = Path.Combine(m_folder, kLightTable);
            File.WriteAllText(path, this.Read(kLightTable).ReplaceLineEndings(newLine), new UTF8Encoding(hasByteOrderMark));
            this.Replace(kLightXaml, $"{kPanelBorder}#CECECE<", $"{kPanelBorder}#123456<");
            byte[] expected = File.ReadAllBytes(path);
            expected = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(expected).Replace("""PanelBorder", Solid(0xFFCECECE)""", """PanelBorder", Solid(0xFF123456)"""));

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));
        }

        // ===========[ WPF ]===================================
        [TestMethod]
        public void EveryWpfDifference_IsAboutAKeyWinUI3Has ()
        {
            AJutTheme theme = WinUI3ThemeReader.Read(m_folder);
            IEnumerable<string> named = WpfThemeDifferences.kLeftOut
                .Concat(WpfThemeDifferences.kOnlyInWpf.Select(entry => ((AliasValue)entry.Value).Key))
                .Concat(WpfThemeDifferences.kOwnLightValues.Entries.Select(entry => entry.Key));

            CollectionAssert.AreEqual(Array.Empty<string>(), named.Where(key => theme.Light.FindOrNull(key) == null || theme.Dark.FindOrNull(key) == null).ToArray());
        }

        [TestMethod]
        [DataRow(kPrimary, "#0167BC", "#123456", """<Color x:Key="AJut_Color_PrimaryHighlight">#123456</Color>""", DisplayName = "a color WPF has")]
        [DataRow(kListBorder, "#555", "#123456", """<SolidColorBrush x:Key="AJut_Brush_ListBorder" Color="#123456"/>""", DisplayName = "a color WPF gives on the brush")]
        public async Task Write_AChangedColor_ReachesWpfWhereWpfKeepsIt (string key, string from, string to, string expected)
        {
            string[] before = this.ReadLines(kWpfLight);
            this.Replace(kLightXaml, $"{key}{from}<", $"{key}{to}<");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string[] after = this.ReadLines(kWpfLight);
            Assert.AreEqual(before.Length, after.Length);
            CollectionAssert.AreEqual(new[] { "    " + expected }, after.Where((line, index) => line != before[index]).ToArray());
        }

        [TestMethod]
        public async Task Write_AColorWpfLeavesOut_HasItsBrushTakeTheNextKeyAlong ()
        {
            this.Replace(kLightXaml, $"{kListBorder}#555</Color>", """<StaticResource x:Key="AJut_Color_ListBorder" ResourceKey="AJut_Color_Shadow"/>""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            StringAssert.Contains(this.Read(kWpfLight), """<SolidColorBrush x:Key="AJut_Brush_ListBorder" Color="{DynamicResource AJut_Color_Shadow}"/>""");
        }

        [TestMethod]
        public async Task Write_ANewPaletteKey_GoesIntoWpfToo ()
        {
            this.PutAfterKey(kLightXaml, "AJut_Brush_ListItemHover", """
                <Color x:Key="AJut_Color_New">#123</Color>
                <SolidColorBrush x:Key="AJut_Brush_New" Color="{ThemeResource AJut_Color_New}" Opacity="0.50"/>
                """);

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string[] lines = this.ReadLines(kWpfLight);
            int added = Array.IndexOf(lines, """    <Color x:Key="AJut_Color_New">#123</Color>""");
            StringAssert.Contains(lines[added - 1], "\"AJut_Brush_ListItemHover\"");
            Assert.AreEqual("""    <SolidColorBrush x:Key="AJut_Brush_New" Color="{DynamicResource AJut_Color_New}" Opacity="0.50"/>""", lines[added + 1]);
        }

        [TestMethod]
        public async Task Write_TheLightTitleBar_KeepsWpfsOwnColor ()
        {
            string before = this.Read(kWpfLight);
            this.Replace(kLightXaml, """<Color x:Key="AJut_Color_TitleBarBackground">#CCC<""", """<Color x:Key="AJut_Color_TitleBarBackground">#123<""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            Assert.AreEqual(before, this.Read(kWpfLight));
        }

        [TestMethod]
        public async Task Write_WhatTouchChanges_GoesIntoTheOverlayAlone ()
        {
            string before = this.Read(kWpfDark);
            this.Replace(kDarkTouchXaml, """<Color x:Key="AJut_Color_NormalText">#DDD<""", """<Color x:Key="AJut_Color_NormalText">#123<""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            Assert.AreEqual(before, this.Read(kWpfDark));
            string overlay = this.Read(kWpfDarkTouch);
            StringAssert.Contains(overlay, """<SolidColorBrush x:Key="AJut_Brush_NormalText" Color="#123"/>""");
            Assert.IsFalse(overlay.Contains("AJut_Color_NormalText"));
        }

        [TestMethod]
        public async Task Write_XamlWpfCouldNotLoad_FailsAndChangesNothing ()
        {
            // The overlays don't declare the namespace a number needs
            this.PutAfterKey(kDarkTouchXaml, "AJut_Brush_ButtonBorder", """<x:Double x:Key="AJut_Double_StandardDisabledOpacity">0.5</x:Double>""");
            Dictionary<string, string> before = this.ReadEverything();

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            CollectionAssert.AreEquivalent(before, this.ReadEverything());
            StringAssert.Contains(m_errors.ToString(), kWpfDarkTouch);
        }

        [TestMethod]
        [DataRow("""<SolidColorBrush x:Key="AJut_Brush_New" Color="{ThemeResource AJut_Color_ListBorder}" Opacity="0.5"/>""", """<SolidColorBrush x:Key="AJut_Brush_New" Color="#555" Opacity="0.5"/>""", DisplayName = "an opacity over a color WPF leaves out")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_Brush_New" StartPoint="0,0" EndPoint="0,1"><GradientStop Offset="0.00" Color="{ThemeResource AJut_Color_Shadow}"/></LinearGradientBrush>""", """<GradientStop Offset="0.00" Color="{DynamicResource AJut_Color_Shadow}"/>""", DisplayName = "a stop in a color WPF has")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_Brush_New" StartPoint="0,0" EndPoint="0,1"><GradientStop Offset="0.00" Color="{ThemeResource AJut_Color_ListBorder}"/></LinearGradientBrush>""", """<GradientStop Offset="0.00" Color="#555"/>""", DisplayName = "a stop in a color WPF leaves out")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_Brush_New" StartPoint="0,0" EndPoint="0,1"><GradientStop Offset="0.00" Color="{ThemeResource AJut_Color_ListSelection}"/></LinearGradientBrush>""", """<GradientStop Offset="0.00" Color="{DynamicResource AJut_Color_PrimaryHighlightBright}"/>""", DisplayName = "a stop in a color WPF leaves out that is another key's")]
        public async Task Write_ANewBrush_TakesItsColorTheWayWpfHasIt (string xaml, string expected)
        {
            this.PutAfterKey(kLightXaml, "AJut_Brush_ListItemHover", xaml);

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            StringAssert.Contains(this.Read(kWpfLight), expected);
        }

        [TestMethod]
        public async Task Write_AnOpacityOverAnOpacity_IsBothOfThem ()
        {
            this.PutAfterKey(kLightXaml, "AJut_Brush_ListItemHover", """
                <SolidColorBrush x:Key="AJut_Brush_Faded" Color="#123" Opacity="0.5"/>
                <SolidColorBrush x:Key="AJut_Brush_FadedTwice" Color="{ThemeResource AJut_Brush_Faded}" Opacity="0.5"/>
                """);

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            StringAssert.Contains(this.Read(kWpfLight), """<SolidColorBrush x:Key="AJut_Brush_FadedTwice" Color="#123" Opacity="0.25"/>""");
        }

        [TestMethod]
        public async Task Write_TouchChangesTheColorOfABrushOnlyWpfHas_GoesIntoTheOverlay ()
        {
            this.PutAfterKey(kDarkTouchXaml, "AJut_Brush_ButtonBorder", """<Color x:Key="AJut_Color_ChromeButtonHoverForeground">#123</Color>""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            StringAssert.Contains(this.Read(kWpfDarkTouch), """<SolidColorBrush x:Key="AJut_Brush_ChromeButtonHoverForeground" Color="#123"/>""");
        }

        [TestMethod]
        public async Task Write_AKeyThatIsGone_ComesOutOfWpfToo ()
        {
            string[] before = this.ReadLines(kWpfLight);
            this.TakeOutKey(kLightXaml, "AJut_Brush_GroupBorder");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            CollectionAssert.AreEqual(before.Where(line => !line.Contains("\"AJut_Brush_GroupBorder\"")).ToArray(), this.ReadLines(kWpfLight));
        }

        [TestMethod]
        public async Task Write_ANewKeyAheadOfAllTheOthers_GoesInFirst ()
        {
            this.Replace(kLightXaml, $"{kPrimary}#0167BC<", $"""<Color x:Key="AJut_Color_First">#123</Color>{kPrimary}#0167BC<""");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string table = this.Read(kLightTable);
            Assert.IsTrue(table.IndexOf("\"AJut_Color_First\"") > 0);
            Assert.IsTrue(table.IndexOf("\"AJut_Color_First\"") < table.IndexOf("\"AJut_Color_PrimaryHighlight\""));
        }

        // ===========[ Android ]===================================
        [TestMethod]
        public async Task Write_TheAccent_ReachesAndroidsStyleAndItsTextSelection ()
        {
            string dark = this.Read("libs/AJut.UX.Android/Resources/values-night/ajut_theme.xml");
            this.Replace(kLightXaml, $"{kPrimary}#0167BC<", $"{kPrimary}#123456<");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            string light = this.Read("libs/AJut.UX.Android/Resources/values/ajut_theme.xml");
            StringAssert.Contains(light, """<color name="ajut_accent">#FF123456</color>""");
            StringAssert.Contains(light, """<color name="ajut_text_selection">#66123456</color>""");
            Assert.AreEqual(dark, this.Read("libs/AJut.UX.Android/Resources/values-night/ajut_theme.xml"));
        }

        // ===========[ Checking ]===================================
        [TestMethod]
        public async Task Check_AfterAWrite_Passes ()
        {
            this.Replace(kLightXaml, $"{kListBorder}#555<", $"{kListBorder}#123<");
            await this.RunAndExpectAsync(eExitCode.Failed, "check");

            await this.RunAndExpectAsync(eExitCode.Success, "write");

            await this.RunAndExpectAsync(eExitCode.Success, "check");
        }

        [TestMethod]
        public async Task Check_AFileThatDoesNotFollow_NamesTheKeyAndChangesNothing ()
        {
            this.Replace(kLightXaml, $"{kListBorder}#555<", $"{kListBorder}#123<");
            Dictionary<string, string> before = this.ReadEverything();

            await this.RunAndExpectAsync(eExitCode.Failed, "check");

            CollectionAssert.AreEquivalent(before, this.ReadEverything());
            StringAssert.Contains(m_output.ToString(), "changed: AJut_Color_ListBorder");
        }

        // ===========[ What it won't write ]===================================
        [TestMethod]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="{ThemeResource AJut_Color_NormlText}"/>""", "AJut_Color_NormlText")]
        [DataRow("""<StaticResource x:Key="AJut_X_Y" ResourceKey="AJut_X_Y"/>""", "comes back around")]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="Tomato"/>""", "Tomato")]
        [DataRow("""<SolidColorBrush x:Key="X_Y" Color="#123"/>""", "X_Y")]
        [DataRow("""<SolidColorBrush x:Key="AJut_X_Y" Color="#123"><SolidColorBrush.RelativeTransform/></SolidColorBrush>""", "SolidColorBrush")]
        [DataRow("""<SolidColorBrush x:Key="AJut_3D_Y" Color="#123"/>""", "AJut_3D_Y")]
        [DataRow("""<SolidColorBrush x:Key="AJut_ThemedWindowRootControl_InactiveBorderBrush" Color="#123"/>""", "AJut_ThemedWindowRootControl_InactiveBorderBrush")]
        [DataRow("""<RadialGradientBrush x:Key="AJut_X_Y"/>""", "RadialGradientBrush")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_X_Y" StartPoint="0,0" EndPoint="1,0"/>""", "from the top")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_X_Y" StartPoint="0,0" EndPoint="0,1" Opacity="0.5"/>""", "Opacity")]
        [DataRow("""<LinearGradientBrush x:Key="AJut_X_Y" StartPoint="0,0" EndPoint="0,1"><GradientStop Offset="0" Color="{ThemeResource AJut_Color_NormlText}"/></LinearGradientBrush>""", "AJut_Color_NormlText")]
        public async Task Write_XamlTheOtherStacksCantFollow_FailsAndChangesNothing (string xaml, string named)
        {
            this.PutAfterKey(kControlXaml, kControlKey, xaml);
            Dictionary<string, string> before = this.ReadEverything();

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            CollectionAssert.AreEquivalent(before, this.ReadEverything());
            StringAssert.Contains(m_errors.ToString(), named);
        }

        [TestMethod]
        [DataRow(kLightTable, """Solid(0xFF555555) },""", """Solid(0xFF555555) }, // a note beside it""")]
        [DataRow(kLightTable, """Solid(0xFF555555) },""", """Solid(0xFF555555) }, { "AJut_Color_Extra", Solid(0xFF555555) },""")]
        [DataRow(kLightTable, """Solid(0xFF555555) },""", """Solid(0xFF555555 /* a note inside */) },""")]
        [DataRow(kLightTable, """Solid(0xFF555555) },""", """Solid(0xFF555555) }, // was { "X", Solid(0xFF444444) },""")]
        [DataRow(kWpfLight, """    <SolidColorBrush x:Key="AJut_Brush_PopupBackground" """, """    <!-- a note before it --> <SolidColorBrush x:Key="AJut_Brush_PopupBackground" """)]
        [DataRow(kWpfLight, """    <SolidColorBrush x:Key="AJut_Brush_PopupBackground" """, """    <!-- a note before it --> <SolidColorBrush x:Key="AJut_Brush_Extra" Color="#123"/> <!-- and after --> <SolidColorBrush x:Key="AJut_Brush_PopupBackground" """)]
        [DataRow(kWpfLight, """Color="#BCBCBC"/>""", """Color="#BCBCBC"/> <!-- a note beside it -->""")]
        [DataRow(kWpfLight, """Color="#BCBCBC"/>""", """Color="#BCBCBC"/><Color x:Key="AJut_Color_Extra">#123</Color>""")]
        [DataRow(kWpfLight, """<GradientStop Offset="0.10" """, """<!-- a note inside --><GradientStop Offset="0.10" """)]
        public async Task Write_ALineItCantRead_FailsAndLosesNothing (string file, string from, string to)
        {
            this.Replace(file, from, to);
            Dictionary<string, string> before = this.ReadEverything();

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            CollectionAssert.AreEquivalent(before, this.ReadEverything());
            StringAssert.Contains(m_errors.ToString(), file);
        }

        [TestMethod]
        [DataRow(kLightTable, """                { "AJut_Color_ListBorder",""", "                // why")]
        [DataRow(kWpfLight, """    <SolidColorBrush x:Key="AJut_Brush_ListBorder" """, "    <!-- why -->")]
        public async Task Write_AFileThatMixesLineEndings_FailsAndChangesNothing (string file, string entry, string comment)
        {
            string text = this.Read(file).ReplaceLineEndings("\r\n");
            File.WriteAllText(Path.Combine(m_folder, file), text.Replace(entry, $"{comment}\n{entry}"));
            Dictionary<string, string> before = this.ReadEverything();

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            CollectionAssert.AreEquivalent(before, this.ReadEverything());
            StringAssert.Contains(m_errors.ToString(), file);
        }

        [TestMethod]
        public async Task Write_AFileThatIsNotUtf8_FailsRatherThanLoseACharacter ()
        {
            // An e with an acute accent, the way Windows-1252 has it
            const byte kNotUtf8 = 0xE9;
            string path = Path.Combine(m_folder, kLightTable);
            File.WriteAllBytes(path, [.. File.ReadAllBytes(path), (byte)'/', (byte)'/', kNotUtf8]);
            this.Replace(kLightXaml, $"{kListBorder}#555<", $"{kListBorder}#123<");

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            StringAssert.Contains(m_errors.ToString(), kLightTable);
        }

        [TestMethod]
        public async Task Write_AKeyInTwoOfTheKeyFiles_FailsAndNamesBoth ()
        {
            const string kTwice = """<SolidColorBrush x:Key="AJut_X_Y" Color="#123"/>""";
            this.PutAfterKey(kControlXaml, kControlKey, kTwice);
            this.PutAfterKey(kStockXaml, "ToolTipForegroundBrush", kTwice);

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            StringAssert.Contains(m_errors.ToString(), "AJut_X_Y");
            StringAssert.Contains(m_errors.ToString(), WinUI3ThemeReader.kControlKeysFile);
            StringAssert.Contains(m_errors.ToString(), WinUI3ThemeReader.kStockKeysFile);
        }

        [TestMethod]
        public async Task Write_WinUI3GainsABrushOnlyWpfHad_SaysToTakeItOffTheList ()
        {
            this.PutAfterKey(kLightXaml, "AJut_Brush_ChromeButtonHoverBackground", """<SolidColorBrush x:Key="AJut_Brush_ChromeButtonHoverForeground" Color="#FFF"/>""");

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            StringAssert.Contains(m_errors.ToString(), "AJut_Brush_ChromeButtonHoverForeground");
            StringAssert.Contains(m_errors.ToString(), nameof(WpfThemeDifferences));
        }

        [TestMethod]
        [DataRow(kLightXaml, "AJut_Brush_ListBorder", "ms-appx:///AJut.UX.WinUI3/Resources/MoreLightColors.xaml")]
        [DataRow(kLightTouchXaml, "AJut_Brush_ButtonBorder", "ms-appx:///AJut.UX.WinUI3/Resources/MoreLightColors.xaml")]
        public async Task Write_KeysMergedInFromAFileItDoesNotRead_Fails (string file, string after, string source)
        {
            this.PutAfterKey(file, after, $"""<ResourceDictionary.MergedDictionaries><ResourceDictionary Source="{source}"/></ResourceDictionary.MergedDictionaries>""");

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            StringAssert.Contains(m_errors.ToString(), Path.GetFileName(file));
        }

        [TestMethod]
        public async Task Write_AFileThatCannotBeSaved_SaysHowManyWere ()
        {
            string[] saved = [kLightTable];
            this.Replace(kLightXaml, $"{kListBorder}#555<", $"{kListBorder}#123<");
            File.SetAttributes(Path.Combine(m_folder, kWpfLight), FileAttributes.ReadOnly);

            await this.RunAndExpectAsync(eExitCode.Failed, "write");

            foreach (string file in saved)
            {
                StringAssert.Contains(this.Read(file), """{ "AJut_Color_ListBorder", Solid(0xFF112233) },""");
            }

            StringAssert.Contains(m_errors.ToString(), $"{saved.Length} file was written before it");
        }

        [TestMethod]
        [DataRow]
        [DataRow("wirte")]
        [DataRow("write", "check")]
        [DataRow("write", "--show-only")]
        public async Task ACommandLineItDoesNotUnderstand_ChangesNothing (params string[] arguments)
        {
            this.Replace(kLightXaml, $"{kListBorder}#555<", $"{kListBorder}#123<");
            Dictionary<string, string> before = this.ReadEverything();

            await this.RunAndExpectAsync(eExitCode.BadUsage, arguments);

            CollectionAssert.AreEquivalent(before, this.ReadEverything());
        }

        // ===========[ Helper Methods ]===================================
        private async Task RunAndExpectAsync (eExitCode expected, params string[] arguments)
        {
            using NuGetIndex nuget = new NuGetIndex(new FakeNuGet());
            Terminal terminal = new Terminal(TextReader.Null, m_output, m_errors, canAsk: false);
            eExitCode actual = await new CommandLine(terminal, m_folder, nuget).RunAsync(["theme", .. arguments]);
            Assert.AreEqual(expected, actual, m_output.ToString() + m_errors);
        }

        private string Read (string file) => File.ReadAllText(Path.Combine(m_folder, file));

        private string[] ReadLines (string file) => File.ReadAllLines(Path.Combine(m_folder, file));

        private Dictionary<string, string> ReadEverything ()
        {
            return Directory.GetFiles(m_folder, "*", SearchOption.AllDirectories).ToDictionary(file => file, File.ReadAllText);
        }

        private void Replace (string file, string from, string to)
        {
            string text = this.Read(file);
            Assert.IsTrue(text.Contains(from), $"{file} doesn't have {from}");
            File.WriteAllText(Path.Combine(m_folder, file), text.Replace(from, to));
        }

        private void PutAfterKey (string file, string key, string xaml)
        {
            List<string> lines = this.ReadLines(file).ToList();
            lines.Insert(FindKey(lines, key) + 1, xaml);
            File.WriteAllLines(Path.Combine(m_folder, file), lines);
        }

        private void TakeOutKey (string file, string key)
        {
            List<string> lines = this.ReadLines(file).ToList();
            lines.RemoveAt(FindKey(lines, key));
            File.WriteAllLines(Path.Combine(m_folder, file), lines);
        }

        private static int FindKey (List<string> lines, string key)
        {
            int index = lines.FindIndex(line => line.Contains($"x:Key=\"{key}\""));
            Assert.IsTrue(index >= 0 && lines[index].TrimEnd().EndsWith("/>"), $"{key} should be stated on one line");
            return index;
        }
    }
}
