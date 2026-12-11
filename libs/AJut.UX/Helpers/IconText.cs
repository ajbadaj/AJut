namespace AJut.UX.Helpers
{
    using System.Collections.Generic;
    using System.Linq;

    // ===========[ IconText ]======================================================
    // Text can stand in for an icon: a symbol font glyph such as Segoe Fluent Icons' "" (Copy), an emoji, or a
    // word. Each needs its own font to draw right, so a control that takes text as an icon asks Classify which it is.
    //
    // How it decides, from the text's Unicode scalar values (runes), not its UTF-16 chars, since most emoji sit outside
    // the Basic Multilingual Plane and take two chars each:
    //  - Every rune in the Private Use Area (U+E000 to U+F8FF): a symbol glyph. Windows' symbol fonts (Segoe Fluent Icons,
    //    Segoe MDL2 Assets) keep their icons there, and no ordinary text lives there.
    //  - Every rune an emoji, or a part that only builds one (the zero width joiner, the emoji presentation selector
    //    U+FE0F, skin tone modifiers, the keycap mark, tag characters), with at least one emoji: an emoji. A rune counts as
    //    an emoji when it sits in the blocks emoji are drawn from, or when U+FE0F follows it, which asks for emoji
    //    presentation of a character that is text by default (a heart, a digit before a keycap, a copyright sign).
    //  - Anything else, including text with U+FE0E (which asks for text presentation): plain text.
    // The emoji blocks are the ones Unicode's emoji data draws from, not every symbol Unicode has, so an arrow or a math
    // sign stays text. This is a judgment about the look, not a full emoji parser: an unusual sequence may come back as
    // text, which only means it is drawn in the control's own font.
    public static class IconText
    {
        private const int kPrivateUseFirst = 0xE000;
        private const int kPrivateUseLast = 0xF8FF;
        private const int kTextPresentation = 0xFE0E;
        private const int kEmojiPresentation = 0xFE0F;
        private const int kZeroWidthJoiner = 0x200D;
        private const int kKeycap = 0x20E3;
        private const int kTagFirst = 0xE0020;
        private const int kTagLast = 0xE007F;

        // The blocks emoji are drawn from: Mahjong and Domino tiles through Symbols and Pictographs Extended-A (regional
        //  indicator flags and skin tone modifiers included), Miscellaneous Technical (watches, hourglasses), Miscellaneous
        //  Symbols and Dingbats, and Miscellaneous Symbols and Arrows (the star and large squares)
        private static readonly UnicodeBlock[] kEmojiBlocks =
        {
            new UnicodeBlock(0x1F000, 0x1FAFF),
            new UnicodeBlock(0x2300, 0x23FF),
            new UnicodeBlock(0x2600, 0x27BF),
            new UnicodeBlock(0x2B00, 0x2BFF),
        };

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Says whether text given as an icon is a symbol font glyph, an emoji, or plain text</summary>
        public static eIconTextKind Classify (string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return eIconTextKind.Text;
            }

            List<int> runes = text.EnumerateRunes().Select(rune => rune.Value).ToList();
            if (runes.All(value => value >= kPrivateUseFirst && value <= kPrivateUseLast))
            {
                return eIconTextKind.SymbolGlyph;
            }

            return IsEmojiSequence(runes) ? eIconTextKind.Emoji : eIconTextKind.Text;
        }

        // ===========[ Helper Methods ]===================================
        private static bool IsEmojiSequence (List<int> runes)
        {
            bool hasEmoji = false;
            for (int index = 0; index < runes.Count; ++index)
            {
                int value = runes[index];
                if (value == kTextPresentation)
                {
                    return false;
                }

                if (IsEmojiBuildingPart(value))
                {
                    continue;
                }

                bool asksForEmoji = (index + 1 < runes.Count) && (runes[index + 1] == kEmojiPresentation);
                if (!asksForEmoji && !IsInEmojiBlock(value))
                {
                    return false;
                }

                hasEmoji = true;
            }

            return hasEmoji;
        }

        private static bool IsEmojiBuildingPart (int value)
        {
            return value == kZeroWidthJoiner
                || value == kEmojiPresentation
                || value == kKeycap
                || (value >= kTagFirst && value <= kTagLast);
        }

        private static bool IsInEmojiBlock (int value) => kEmojiBlocks.Any(block => value >= block.First && value <= block.Last);

        // ===========[ Subclasses/structs ]===================================
        private readonly record struct UnicodeBlock (int First, int Last);
    }
}
