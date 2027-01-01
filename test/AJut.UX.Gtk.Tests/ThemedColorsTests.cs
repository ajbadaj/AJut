namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>Which color a key shows, themed and not</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ThemedColorsTests
    {
        private const string kHighlight = "AJut_Color_PrimaryHighlight";
        private const string kGradientKey = "AJut_Brush_PopOutControlBackground";

        // Keys that lead to the highlight: the accent, a button's look, and an AJut control's
        private static readonly string[] kKeysThatTakeTheHighlight = ["AJut_Brush_PrimaryHighlight", "SystemAccentColor", "ToggleButtonBackgroundChecked", AJutThemeKeys.NumericEditor_FocusBorderBrush];

        private static readonly ColorArgb kLight = new ColorArgb(0xFF, 1, 2, 3);
        private static readonly ColorArgb kDark = new ColorArgb(0xFF, 4, 5, 6);

        [TestCleanup]
        public void Teardown () => GtkTestThread.Run(() =>
        {
            foreach (string key in new[] { kHighlight, "AJut_Color_PrimaryHighlightTint", kGradientKey })
            {
                ThemedColors.RemoveThemedColor(key);
            }

            ThemedColors.UnloadTheme();
            ThemedColors.UsesTouchVariant = false;
            ThemedColors.ChosenIsDark = null;
        });

        [TestMethod]
        public void Get_EveryKeyAnAJutButtonDrawsWith_HasAnUnthemedDefault ()
        {
            var errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                foreach (string key in EveryButtonKey().Distinct())
                {
                    ThemedColors.Get(key);
                }
            });
            errors.AssertIsClean();
        }

        [TestMethod]
        public void Get_KeyOfAnAppsOwn_FollowsLightDarkAndTheTheme ()
        {
            const string kKey = "ThemedColorsTests_Own";
            GtkTestThread.Run(() =>
            {
                ThemedColors.SetUnthemedDefault(kKey, kLight, kDark);
                ThemedColors.SetThemedAlias(kKey, "AJut_Color_PrimaryHighlight");

                Assert.AreEqual(kLight, ThemedColors.Get(kKey), "Unthemed, light");
                ThemedColors.ChosenIsDark = true;
                Assert.AreEqual(kDark, ThemedColors.Get(kKey), "Unthemed, dark");
                ThemedColors.LoadTheme();
                Assert.IsTrue(AJutPalette.Dark.TryGetColor("AJut_Color_PrimaryHighlight", out ColorArgb darkHighlight));
                Assert.AreEqual(darkHighlight, ThemedColors.Get(kKey), "Themed, dark");
                ThemedColors.SetThemedAlias(kKey, null);
                Assert.AreEqual(kDark, ThemedColors.Get(kKey), "Themed, with nothing in the palette for it");
            });
        }

        [TestMethod]
        public void SetThemedColor_PaletteKey_EveryKeyThatTakesItFollowsThroughEveryTheme () => GtkTestThread.Run(() =>
        {
            ThemedColors.ChosenIsDark = false;
            List<ColorArgb> unthemed = _ReadUnthemed();
            ThemedColors.SetThemedColor(kHighlight, kLight, kDark);
            CollectionAssert.AreEqual(unthemed, _ReadUnthemed(), "It is the theme's color, and none is loaded");

            ThemedColors.LoadTheme();
            _AssertAllAre(kLight);
            ThemedColors.ChosenIsDark = true;
            _AssertAllAre(kDark);
            ThemedColors.UsesTouchVariant = true;
            _AssertAllAre(kDark);
            ThemedColors.ChosenIsDark = false;
            _AssertAllAre(kLight);
            ThemedColors.UsesTouchVariant = false;
            ThemedColors.SetThemedColor(kHighlight, kDark, kLight);
            _AssertAllAre(kDark);

            ThemedColors.RemoveThemedColor(kHighlight);
            ThemedColors.RemoveThemedColor(kHighlight);
            Assert.IsTrue(AJutPalette.Light.TryGetColor(kHighlight, out ColorArgb original));
            _AssertAllAre(original);

            void _AssertAllAre (ColorArgb expected)
            {
                foreach (string key in kKeysThatTakeTheHighlight)
                {
                    Assert.AreEqual(expected, ThemedColors.Get(key), key);
                }
            }

            // A palette key has no unthemed default to read
            List<ColorArgb> _ReadUnthemed () => kKeysThatTakeTheHighlight.Skip(1).Select(ThemedColors.Get).ToList();
        });

        [TestMethod]
        public void SetThemedColor_GradientKeysAndStops_TakeIt () => GtkTestThread.Run(() =>
        {
            ThemedColors.LoadTheme();
            ThemedColors.SetThemedColor("AJut_Color_PrimaryHighlightTint", kLight, kDark);
            Assert.IsTrue(ThemedColors.TryGetThemedGradient(AJutThemeKeys.ToggleStripButton_CheckedBackground, out IReadOnlyList<AJutGradientStop> stops));
            Assert.AreEqual(ThemedColors.IsDark ? kDark : kLight, stops[^1].Color);

            Assert.IsTrue(ThemedColors.TryGetThemedGradient(kGradientKey, out _));
            ThemedColors.SetThemedColor(kGradientKey, kLight, kLight);
            Assert.IsFalse(ThemedColors.TryGetThemedGradient(kGradientKey, out _), "One color now");
            Assert.AreEqual(kLight, ThemedColors.Get(kGradientKey));
        });

        [TestMethod]
        public void SetThemedColor_KeyWithAnAlias_ComesAheadOfIt () => GtkTestThread.Run(() =>
        {
            const string kKey = "ThemedColorsTests_Aliased";
            ThemedColors.LoadTheme();
            ThemedColors.SetUnthemedDefault(kKey, kDark, kDark);
            ThemedColors.SetThemedAlias(kKey, kHighlight);
            ThemedColors.SetThemedColor(kHighlight, kLight, kLight);
            Assert.AreEqual(kLight, ThemedColors.Get(kKey), "Through the alias");
            ThemedColors.SetThemedColor(kKey, kDark, kDark);
            Assert.AreEqual(kDark, ThemedColors.Get(kKey));
            ThemedColors.RemoveThemedColor(kKey);
            Assert.AreEqual(kLight, ThemedColors.Get(kKey));
        });

        [TestMethod]
        [DataRow(null, DisplayName = "Null")]
        [DataRow(" ", DisplayName = "Blank")]
        public void SetThemedColor_NoKey_IsReportedAndChangesNothing (string key)
        {
            var errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                ThemedColors.LoadTheme();
                ThemedColors.SetThemedColor(key, kLight, kDark);
                ThemedColors.RemoveThemedColor(key);
            });
            StringAssert.Contains(errors.Read(), "[ThemedColors]");
        }

        [TestMethod]
        public void SetThemedColor_KeyNothingKnows_IsReportedAndStillHolds ()
        {
            const string kMisspelled = "AJut_Color_PrimaryHilight";
            const string kOwn = "ThemedColorsTests_Known";
            var errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                ThemedColors.LoadTheme();
                ThemedColors.SetUnthemedDefault(kOwn, kLight, kDark);
                ThemedColors.SetThemedColor(kOwn, kLight, kLight);
                ThemedColors.RemoveThemedColor(kOwn);
                errors.AssertIsClean();

                ThemedColors.SetThemedColor(kMisspelled, kLight, kLight);
                Assert.AreEqual(kLight, ThemedColors.Get(kMisspelled));
                ThemedColors.RemoveThemedColor(kMisspelled);
            });
            StringAssert.Contains(errors.Read(), $"'{kMisspelled}'");
        }

        [TestMethod]
        public void SetThemedColor_WhileShowing_EveryKindOfWidgetIsDrawnInIt ()
        {
            TestWindow window = null;
            var errors = new ErrorLog();
            try
            {
                Gtk.Widget[] widgets = GtkTestThread.Run(() =>
                {
                    ThemedColors.LoadTheme();
                    ThemedColors.ChosenIsDark = false;
                    AJutToggleButton toggle = AJutToggleButton.New();
                    toggle.IsChecked = true;
                    Gtk.Switch stockSwitch = Gtk.Switch.New();
                    stockSwitch.SetActive(true);
                    AutoBrushBorder pill = AutoBrushBorder.New();
                    pill.Text = "The accent";
                    ThemedView panel = ThemedView.New();
                    panel.BackgroundColorKey = "AJut_Brush_PrimaryHighlight";
                    panel.Child = Gtk.Label.New("Panel");
                    var made = new Gtk.Widget[] { toggle, stockSwitch, pill, panel };
                    window = new TestWindow(made);
                    return made;
                });

                GtkTestThread.Run(() => ThemedColors.SetThemedColor(kHighlight, kLight, kDark));
                _WaitForAll(kLight);
                GtkTestThread.Run(() => ThemedColors.ChosenIsDark = true);
                _WaitForAll(kDark);

                void _WaitForAll (ColorArgb color)
                {
                    foreach (Gtk.Widget widget in widgets)
                    {
                        GtkTestThread.WaitUntil(() => DrawnNodes.Read(widget).Contains(DrawnNodes.ColorText(color), StringComparison.Ordinal), $"{widget.GetType().Name} was drawn in {color}");
                    }
                }
            }
            finally
            {
                GtkTestThread.Run(() => window?.Dispose());
            }

            errors.AssertIsClean();
        }

        // ===========[ Helper Methods ]===================================
        private static IEnumerable<string> EveryButtonKey ()
        {
            foreach (eAJutButtonLook look in Enum.GetValues<eAJutButtonLook>())
            {
                foreach (eManagedButtonState state in Enum.GetValues<eManagedButtonState>())
                {
                    foreach (eButtonSlotRole role in Enum.GetValues<eButtonSlotRole>())
                    {
                        yield return AJutButtonKeys.For(look, false, state, false, role);
                        yield return AJutButtonKeys.For(look, true, state, false, role);
                        yield return AJutButtonKeys.For(look, true, state, true, role);
                    }
                }
            }
        }
    }
}
