#nullable enable
namespace AJut.UX.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The colors an app lays over AJut's palettes: what follows them, and that everything else stays AJut's</summary>
    [TestClass]
    public class AJutPaletteOverlayTests
    {
        private const string kHighlight = "AJut_Color_PrimaryHighlight";
        private const string kHighlightBrush = "AJut_Brush_PrimaryHighlight";
        private static readonly ColorArgb kLight = new ColorArgb(0xFF, 1, 2, 3);
        private static readonly ColorArgb kDark = new ColorArgb(0xFF, 4, 5, 6);

        // ===========[ With nothing set ]===================================
        [TestMethod]
        public void NothingSet_ThePalettesAreAJutsOwn ()
        {
            AssertIsAJutsOwn(new AJutPaletteOverlay());
        }

        [TestMethod]
        public void EverythingRemovedAgain_ThePalettesAreAJutsOwn ()
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor(kHighlight, kLight, kDark);
            overlay.For(isDark: true, isTouch: false);
            overlay.Remove(kHighlight);
            overlay.Remove("AJut_Color_NeverSet");

            AssertIsAJutsOwn(overlay);
        }

        [TestMethod]
        [DataRow(false, false, DisplayName = "Light")]
        [DataRow(true, false, DisplayName = "Dark")]
        [DataRow(false, true, DisplayName = "Light, touch")]
        [DataRow(true, true, DisplayName = "Dark, touch")]
        public void KeySetToTheColorItHas_EveryKeyPaintsAsItDid (bool isDark, bool isTouch)
        {
            AJutPalette.Table palette = AJutPalette.For(isDark, isTouch);
            Assert.IsTrue(palette.TryGetColor(kHighlight, out ColorArgb highlight));
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor(kHighlight, highlight, highlight);

            AJutPalette.Table changed = overlay.For(isDark, isTouch);
            Assert.AreNotSame(palette, changed, "The color is laid over the palette, so the check below means something");
            foreach (string key in palette.Keys.Concat(AJutThemeKeys.All))
            {
                bool hadPaint = palette.TryGetPaint(key, out AJutThemePaint? before);
                Assert.AreEqual(hadPaint, changed.TryGetPaint(key, out AJutThemePaint? after), key);
                if (hadPaint)
                {
                    Assert.AreEqual(before!.IsGradient, after!.IsGradient, key);
                    Assert.AreEqual(before.Color, after.Color, key);
                    CollectionAssert.AreEqual(before.GradientStops.ToArray(), after.GradientStops.ToArray(), key);
                }
            }
        }

        // ===========[ Colors ]===================================
        [TestMethod]
        public void ColorSet_LightAndDarkEachTakeTheirOwn_AndTouchTakesItToo ()
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor(kHighlight, kLight, kDark);

            AssertHighlight(overlay, kLight, kDark);
        }

        [TestMethod]
        public void ColorSet_AnAliasKeepsItsOpacity_AndAGradientTakesItForAStop ()
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor("AJut_Color_PrimaryHighlightDark", kLight, kDark);
            overlay.SetColor("AJut_Color_PrimaryHighlightTint", kLight, kDark);

            AJutPalette.Table dark = overlay.For(isDark: true, isTouch: true);
            Assert.AreEqual(kDark.WithAlpha(76), GetColor(dark, "AJut_SymbolButton_BackgroundCheckedDisabled"), "30%, as the alias says");
            Assert.AreEqual(kDark, GetStops(dark, AJutThemeKeys.ToggleStripButton_CheckedBackground)[^1].Color);
        }

        [TestMethod]
        public void ColorSetAgain_AfterEveryPaletteWasUsed_NoneIsLeftOnTheOldOne ()
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor(kHighlight, kLight, kDark);
            AssertHighlight(overlay, kLight, kDark);

            var newLight = new ColorArgb(0xFF, 7, 8, 9);
            var newDark = new ColorArgb(0xFF, 10, 11, 12);
            overlay.SetColor(kHighlight, newLight, newDark);
            AssertHighlight(overlay, newLight, newDark);

            // A second key keeps the first one's color
            overlay.SetColor("AJut_Color_PanelBackground", kLight, kDark);
            AssertHighlight(overlay, newLight, newDark);
            Assert.AreEqual(kDark, GetColor(overlay.For(isDark: true, isTouch: false), "AJut_Brush_PanelBackground"));
        }

        [TestMethod]
        public void KeyOfTheAppsOwn_IsThere ()
        {
            const string kAppKey = "AnApp_Brand";
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor(kAppKey, kLight, kDark);

            Assert.AreEqual(kLight, GetColor(overlay.For(isDark: false, isTouch: false), kAppKey));
            Assert.AreEqual(kDark, GetColor(overlay.For(isDark: true, isTouch: false), kAppKey));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow(" ")]
        public void BlankKey_ChangesNothing (string? key)
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetColor(key, kLight, kDark);
            overlay.Remove(key);

            AssertIsAJutsOwn(overlay);
        }

        // ===========[ Gradients ]===================================
        [TestMethod]
        public void GradientSet_IsWhatTheKeyPaints_AndSoDoesOneThatLeadsToIt ()
        {
            var light = new List<AJutGradientStop> { new AJutGradientStop(0.0, kLight), new AJutGradientStop(1.0, kDark) };
            AJutGradientStop[] dark = [new AJutGradientStop(0.0, kDark), new AJutGradientStop(0.5, kLight), new AJutGradientStop(1.0, kDark)];
            AJutGradientStop[] lightAsGiven = light.ToArray();
            var overlay = new AJutPaletteOverlay();
            overlay.SetGradient("AJut_Brush_PopOutControlBackground", light, dark);

            // The list is the app's, and it may use it again
            light.Clear();

            CollectionAssert.AreEqual(lightAsGiven, GetStops(overlay.For(isDark: false, isTouch: false), "AJut_Brush_PopOutControlBackground"));
            CollectionAssert.AreEqual(dark, GetStops(overlay.For(isDark: true, isTouch: true), "AJut_Brush_PopOutControlBackground"));
            CollectionAssert.AreEqual(dark, GetStops(overlay.For(isDark: true, isTouch: false), "ComboBoxBackground"));
        }

        [TestMethod]
        public void GradientOfOneStop_IsASolidColor ()
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetGradient(kHighlight, [new AJutGradientStop(0.0, kLight)], [new AJutGradientStop(0.0, kDark)]);

            AssertHighlight(overlay, kLight, kDark);
        }

        [TestMethod]
        public void GradientWithNoStops_ChangesNothing ()
        {
            var overlay = new AJutPaletteOverlay();
            overlay.SetGradient(kHighlight, [], [new AJutGradientStop(0.0, kDark)]);
            overlay.SetGradient(kHighlight, [new AJutGradientStop(0.0, kLight)], null);

            AssertIsAJutsOwn(overlay);
        }

        // ===========[ Helper Methods ]===================================
        private static void AssertIsAJutsOwn (AJutPaletteOverlay overlay)
        {
            Assert.AreSame(AJutPalette.Light, overlay.For(isDark: false, isTouch: false));
            Assert.AreSame(AJutPalette.Dark, overlay.For(isDark: true, isTouch: false));
            Assert.AreSame(AJutPalette.LightTouch, overlay.For(isDark: false, isTouch: true));
            Assert.AreSame(AJutPalette.DarkTouch, overlay.For(isDark: true, isTouch: true));
        }

        // The key itself, and a brush, the accent and a checked button that lead to it
        private static void AssertHighlight (AJutPaletteOverlay overlay, ColorArgb light, ColorArgb dark)
        {
            foreach (bool isTouch in new[] { false, true })
            {
                foreach (string key in new[] { kHighlight, kHighlightBrush, "SystemAccentColor", "ToggleButtonBackgroundChecked" })
                {
                    Assert.AreEqual(light, GetColor(overlay.For(isDark: false, isTouch), key), $"{key}, light, touch {isTouch}");
                    Assert.AreEqual(dark, GetColor(overlay.For(isDark: true, isTouch), key), $"{key}, dark, touch {isTouch}");
                }
            }
        }

        private static ColorArgb GetColor (AJutPalette.Table palette, string key)
        {
            Assert.IsTrue(palette.TryGetColor(key, out ColorArgb color), key);
            return color;
        }

        private static AJutGradientStop[] GetStops (AJutPalette.Table palette, string key)
        {
            Assert.IsTrue(palette.TryGetPaint(key, out AJutThemePaint? paint), key);
            return paint.GradientStops.ToArray();
        }
    }
}
