namespace AJut.UX.Tests
{
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What an AutoBrushBorder draws from its background, through <see cref="AutoBrushBorderRules"/></summary>
    [TestClass]
    public class AutoBrushBorderRulesTests
    {
        private static readonly ColorArgb kDarkRed = new ColorArgb(0xFF, 0x8B, 0x00, 0x00);
        private static readonly ColorArgb kGold = new ColorArgb(0xFF, 0xFF, 0xD7, 0x00);

        [TestMethod]
        public void TryDerive_SolidColor_IsTheAutoBrushButtonsRestingState ()
        {
            Assert.IsTrue(AutoBrushBorderRules.TryDerive([kDarkRed], out SurfaceStateColors derived));
            Assert.AreEqual(InteractiveSurfaceColors.BuildFromAccent(kDarkRed).Normal, derived, "A pill and a button of one color read alike");
        }

        [TestMethod]
        public void TryDerive_DarkAndLightBackgrounds_PickOppositeTextPolarity ()
        {
            AutoBrushBorderRules.TryDerive([kDarkRed], out SurfaceStateColors onDark);
            AutoBrushBorderRules.TryDerive([kGold], out SurfaceStateColors onLight);

            Assert.AreEqual(new ColorArgb(0xFF, 0xFF, 0xFF, 0xFF), onDark.Foreground, "Light text on a dark background");
            Assert.AreEqual(new ColorArgb(0xFF, 0x00, 0x00, 0x00), onLight.Foreground, "Dark text on a light background");
        }

        [TestMethod]
        public void TryDerive_Gradient_DerivesFromTheAverageOfItsStops ()
        {
            var black = new ColorArgb(0xFF, 0x00, 0x00, 0x00);
            var white = new ColorArgb(0xFF, 0xFF, 0xFF, 0xFF);

            Assert.IsTrue(AutoBrushBorderRules.TryDerive([black, white], out SurfaceStateColors derived));
            Assert.AreEqual(new ColorArgb(0xFF, 0x7F, 0x7F, 0x7F), derived.Background);
        }

        [TestMethod]
        public void TryDerive_NothingToDeriveFrom_Fails ()
        {
            Assert.IsFalse(AutoBrushBorderRules.TryDerive([], out _), "A brush that paints no color, an image for one");
            Assert.IsFalse(AutoBrushBorderRules.TryDerive([new ColorArgb(0x00, 0x8B, 0x00, 0x00)], out _), "A fully transparent background shows what is behind it, which the border cannot know");
        }

        [TestMethod]
        public void TryDerive_GradientWithATransparentStop_StillDerives ()
        {
            Assert.IsTrue(AutoBrushBorderRules.TryDerive([kDarkRed, new ColorArgb(0x00, 0x00, 0x00, 0x00)], out SurfaceStateColors derived));
            Assert.AreEqual(0x7F, derived.Background.A, "The see-through stop counts toward the average");
        }
    }
}
