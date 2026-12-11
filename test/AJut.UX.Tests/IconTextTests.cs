#nullable enable
namespace AJut.UX.Tests
{
    using System.Linq;
    using AJut.UX.Helpers;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Text given as an icon: whether it is a symbol font glyph, an emoji or plain text, which decides its font. Each case
    /// is built from its Unicode code points, which is what the classification reads, so the source holds no emoji.
    /// </summary>
    [TestClass]
    public class IconTextTests
    {
        private const int kCopyGlyph = 0xE8C8;
        private const int kAddGlyph = 0xE710;
        private const int kArtistPalette = 0x1F3A8;
        private const int kStar = 0x2B50;
        private const int kWoman = 0x1F469;
        private const int kLaptop = 0x1F4BB;
        private const int kThumbsUp = 0x1F44D;
        private const int kMediumSkinTone = 0x1F3FD;
        private const int kRegionalIndicatorU = 0x1F1FA;
        private const int kRegionalIndicatorS = 0x1F1F8;
        private const int kHeavyHeart = 0x2764;
        private const int kCopyrightSign = 0x00A9;
        private const int kRightArrow = 0x2192;
        private const int kZeroWidthJoiner = 0x200D;
        private const int kEmojiPresentation = 0xFE0F;
        private const int kTextPresentation = 0xFE0E;
        private const int kKeycap = 0x20E3;

        [TestMethod]
        public void PrivateUseGlyphs_AreSymbolGlyphs ()
        {
            Assert.AreEqual(eIconTextKind.SymbolGlyph, Classify(kCopyGlyph), "Segoe Fluent Icons' Copy");
            Assert.AreEqual(eIconTextKind.SymbolGlyph, Classify(kAddGlyph, kCopyGlyph), "Two glyphs");
        }

        [TestMethod]
        public void EmojiAndTheSequencesThatBuildThem_AreEmoji ()
        {
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kArtistPalette), "Outside the Basic Multilingual Plane");
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kStar), "Inside it");
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kWoman, kZeroWidthJoiner, kLaptop), "Joined: woman technologist");
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kThumbsUp, kMediumSkinTone), "Skin toned thumbs up");
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kRegionalIndicatorU, kRegionalIndicatorS), "A flag from two regional indicators");
        }

        [TestMethod]
        public void TextThatAsksForEmojiPresentation_IsEmoji ()
        {
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kHeavyHeart, kEmojiPresentation), "Red heart");
            Assert.AreEqual(eIconTextKind.Emoji, Classify('1', kEmojiPresentation, kKeycap), "Keycap one");
            Assert.AreEqual(eIconTextKind.Emoji, Classify(kCopyrightSign, kEmojiPresentation), "Copyright sign as emoji");
        }

        [TestMethod]
        public void PlainTextAndMixes_AreText ()
        {
            Assert.AreEqual(eIconTextKind.Text, Classify('B'));
            Assert.AreEqual(eIconTextKind.Text, Classify(kRightArrow), "An arrow is not drawn from an emoji block");
            Assert.AreEqual(eIconTextKind.Text, Classify(kHeavyHeart, kTextPresentation), "A heart that asks for text presentation");
            Assert.AreEqual(eIconTextKind.Text, Classify('A', kArtistPalette), "A letter beside an emoji");
            Assert.AreEqual(eIconTextKind.Text, Classify('A', kCopyGlyph), "A letter beside a glyph");
        }

        [TestMethod]
        public void NothingToClassify_IsText ()
        {
            Assert.AreEqual(eIconTextKind.Text, IconText.Classify(null));
            Assert.AreEqual(eIconTextKind.Text, IconText.Classify(string.Empty));
        }

        private static eIconTextKind Classify (params int[] codePoints)
        {
            return IconText.Classify(string.Concat(codePoints.Select(char.ConvertFromUtf32)));
        }
    }
}
