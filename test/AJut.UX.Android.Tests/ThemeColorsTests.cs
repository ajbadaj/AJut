namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Graphics.Drawables;
    using Android.Views;
    using Android.Widget;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using AndroidColor = Android.Graphics.Color;

    [TestClass]
    public class ThemeColorsTests
    {
        private static readonly ThemedColor kProbe = ThemedColor.FromArgb(AJutThemeKeys.ColorEditIngressControl_HighlightBorderBrush, 0xFF010203, 0xFF040506);
        private static readonly ThemedColor kButtonBackground = ThemedColor.FromArgb("ButtonBackground", 0xFF010203, 0xFF040506);

        // An app's own colors
        private static readonly ThemedColor kHighlight = ThemedColor.FromArgb("AJut_Color_PrimaryHighlight", 0xFF112233, 0xFF445566);
        private static readonly ThemedGradient kStripGradient = new ThemedGradient(
            AJutThemeKeys.ToggleStripButton_CheckedBackground,
            Light: new[] { ThemedGradient.Stop(0.0, 0xFF010203), ThemedGradient.Stop(1.0, 0xFF040506) },
            Dark: new[] { ThemedGradient.Stop(0.0, 0xFF070809), ThemedGradient.Stop(1.0, 0xFF0A0B0C) }
        );

        // Read before any test here changes it, so it can be put back
        private static readonly bool kUsesTouchVariantAtStart = ThemeColors.UsesTouchVariant;

        [TestCleanup]
        public void Teardown ()
        {
            ThemeColors.IsThemeLoaded = false;
            ThemeColors.UsesTouchVariant = kUsesTouchVariantAtStart;
            ThemeColors.RemoveThemedColor(kHighlight.Key);
            ThemeColors.RemoveThemedColor(kStripGradient.Key);
        }

        [TestMethod]
        public void Unthemed_PaintsTheLiteralForTheNightMode ()
        {
            ThemeColors.IsThemeLoaded = false;
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.AreEqual(isDark ? kProbe.Dark : kProbe.Light, ThemeColors.Resolve(TestHost.RequiredContext, kProbe));
        }

        [TestMethod]
        public void Themed_PaintsThePaletteValue ()
        {
            ThemeColors.IsThemeLoaded = true;
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.IsTrue(AJutPalette.For(isDark, ThemeColors.UsesTouchVariant).TryGetColor(kProbe.Key, out ColorArgb themed), "The palette has a color for the probe's key, so the check below means something");
            Assert.AreEqual(themed, ThemeColors.Resolve(TestHost.RequiredContext, kProbe));
        }

        [TestMethod]
        public void Themed_KeyThePaletteLacksFallsBackToTheLiteral ()
        {
            ThemeColors.IsThemeLoaded = true;
            var unknown = ThemedColor.FromArgb("AJut_NoSuchControl_NoSuchBrush", 0xFF010203, 0xFF040506);
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.AreEqual(isDark ? unknown.Dark : unknown.Light, ThemeColors.Resolve(TestHost.RequiredContext, unknown));
        }

        [TestMethod]
        public void Themed_TouchVariant_PaintsTheTouchPalette ()
        {
            ThemeColors.IsThemeLoaded = true;
            ThemeColors.UsesTouchVariant = true;
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.IsTrue(AJutPalette.For(isDark, isTouch: true).TryGetColor("ButtonBackground", out ColorArgb touch));
            Assert.IsTrue(AJutPalette.For(isDark, isTouch: false).TryGetColor("ButtonBackground", out ColorArgb desktop));
            Assert.AreNotEqual(desktop, touch, "The touch palette has its own button fill, so the check below means something");

            Assert.AreEqual(touch, ThemeColors.Resolve(TestHost.RequiredContext, kButtonBackground));
        }

        [TestMethod]
        public void Themed_NoTouchVariant_PaintsTheDesktopPalette ()
        {
            ThemeColors.IsThemeLoaded = true;
            ThemeColors.UsesTouchVariant = false;
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.IsTrue(AJutPalette.For(isDark, isTouch: false).TryGetColor("ButtonBackground", out ColorArgb desktop));
            Assert.AreEqual(desktop, ThemeColors.Resolve(TestHost.RequiredContext, kButtonBackground));
        }

        [TestMethod]
        public void Unthemed_TouchVariantChangesNothing ()
        {
            ThemeColors.IsThemeLoaded = false;
            ThemeColors.UsesTouchVariant = true;
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.AreEqual(isDark ? kButtonBackground.Dark : kButtonBackground.Light, ThemeColors.Resolve(TestHost.RequiredContext, kButtonBackground));
        }

        // ===========[ An app's own colors ]===================================
        [TestMethod]
        public void Themed_AppColorSet_EveryWayToAColorTakesIt () => AssertEveryWayToAColorTakesTheAppsColor(usesTouch: false);

        [TestMethod]
        public void Themed_TouchVariant_AppColorSet_EveryWayToAColorTakesIt () => AssertEveryWayToAColorTakesTheAppsColor(usesTouch: true);

        private static void AssertEveryWayToAColorTakesTheAppsColor (bool usesTouch)
        {
            Context context = TestHost.RequiredContext;
            ThemeColors.IsThemeLoaded = true;
            ThemeColors.UsesTouchVariant = usesTouch;
            ThemeColors.SetThemedColor(kHighlight);
            ColorArgb expected = ThemeColors.IsDark(context) ? kHighlight.Dark : kHighlight.Light;

            // 1. A key that leads to it, the accent a button takes with none of its own, and a stock widget
            Assert.AreEqual(expected, ThemeColors.Resolve(context, ThemedColor.FromArgb("AJut_Brush_PrimaryHighlight", 0, 0)));
            Assert.AreEqual(expected, AJutButtonAccent(context));
            Assert.AreEqual(expected, TrackOfAStockSwitchThatIsOn(context));

            // 2. And all of them give it back
            ThemeColors.RemoveThemedColor(kHighlight.Key);
            Assert.IsTrue(AJutPalette.For(ThemeColors.IsDark(context), ThemeColors.UsesTouchVariant).TryGetColor(kHighlight.Key, out ColorArgb ajuts));
            Assert.AreNotEqual(expected, ajuts);
            Assert.AreEqual(ajuts, ThemeColors.Resolve(context, ThemedColor.FromArgb("AJut_Brush_PrimaryHighlight", 0, 0)));
            Assert.AreEqual(ajuts, AJutButtonAccent(context));
            Assert.AreEqual(ajuts, TrackOfAStockSwitchThatIsOn(context));
        }

        [TestMethod]
        public void Themed_AppGradientSet_IsWhatTheKeyPaints ()
        {
            Context context = TestHost.RequiredContext;
            ThemeColors.IsThemeLoaded = true;
            ThemeColors.SetThemedGradient(kStripGradient);

            var none = new ThemedGradient(kStripGradient.Key, new[] { ThemedGradient.Stop(0.0, 0) }, new[] { ThemedGradient.Stop(0.0, 0) });
            CollectionAssert.AreEqual(
                (ThemeColors.IsDark(context) ? kStripGradient.Dark : kStripGradient.Light).ToArray(),
                ThemeColors.Resolve(context, none).ToArray()
            );
        }

        [TestMethod]
        public void Unthemed_AppColorSet_ChangesNothing ()
        {
            Context context = TestHost.RequiredContext;
            ThemeColors.IsThemeLoaded = false;
            ThemeColors.SetThemedColor(kHighlight);

            var asked = ThemedColor.FromArgb(kHighlight.Key, 0xFF010101, 0xFF020202);
            Assert.AreEqual(ThemeColors.IsDark(context) ? asked.Dark : asked.Light, ThemeColors.Resolve(context, asked));
        }

        private static ColorArgb TrackOfAStockSwitchThatIsOn (Context context)
        {
            var toggle = new Switch(context);
            StockControlTint.Apply(toggle);
            int[] isOn = { Android.Resource.Attribute.StateEnabled, Android.Resource.Attribute.StateChecked };
            return new AndroidColor(toggle.TrackTintList!.GetColorForState(isOn, AndroidColor.Transparent)).ToColorArgb();
        }

        // The obsolete AutoBrushButton keeps the default accent it shipped with
#pragma warning disable CS0618
        private static ColorArgb AJutButtonAccent (Context context) => new AutoBrushButton(context).PropagatedAccentColor.ToColorArgb();

        [TestMethod]
        public void Themed_AutoBrushButtonWithNoAccent_DerivesFromTheThemesAccent ()
        {
            ThemeColors.IsThemeLoaded = true;
            bool isDark = ThemeColors.IsDark(TestHost.RequiredContext);
            Assert.IsTrue(AJutPalette.For(isDark, ThemeColors.UsesTouchVariant).TryGetColor("SystemAccentColor", out ColorArgb accent));

            var button = new AutoBrushButton(TestHost.RequiredContext);
            Assert.AreEqual(accent, button.PropagatedAccentColor.ToColorArgb(), "The accent is the theme's");

            var surface = (GradientDrawable)button.Background!;
            Assert.AreEqual(InteractiveSurfaceColors.BuildFromAccent(accent).Normal.Background, new AndroidColor(surface.Color!.DefaultColor).ToColorArgb(), "And the surface is derived from it");
        }

        [TestMethod]
        public void Themed_AutoBrushButtonAccentFromItsLayout_IsKept ()
        {
            ThemeColors.IsThemeLoaded = true;
            View root = LayoutInflater.From(TestHost.RequiredContext)!.Inflate(Resource.Layout.brush_buttons_test, null)!;
            var button = root.FindViewById<AutoBrushButton>(Resource.Id.auto_brush_button)!;
            Assert.AreEqual(unchecked((int)0xFF7A1FA2), button.PropagatedAccentColor.ToArgb());
        }

        [TestMethod]
        public void Unthemed_AutoBrushButtonWithNoAccent_TakesTheSystemAccent ()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                Assert.Inconclusive("The system accent palette is Android 12 and later");
                return;
            }

            ThemeColors.IsThemeLoaded = false;
            Context context = TestHost.RequiredContext;
            int systemAccent = context.Resources!.GetColor(Android.Resource.Color.SystemAccent1500, context.Theme);
            var button = new AutoBrushButton(context);
            Assert.AreEqual(systemAccent, button.PropagatedAccentColor.ToArgb());
        }
#pragma warning restore CS0618
    }
}
