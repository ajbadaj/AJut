namespace AJut.UX.Helpers
{
    /// <summary>What a piece of text given as an icon looks like, which decides the font it is drawn in (see <see cref="IconText"/>)</summary>
    public enum eIconTextKind
    {
        /// <summary>Plain text, drawn in the control's own font</summary>
        Text,

        /// <summary>One or more glyphs from the Private Use Area (U+E000 to U+F8FF), where Windows' symbol fonts keep their icons</summary>
        SymbolGlyph,

        /// <summary>An emoji, or a sequence of them (joined, flagged, keycapped or skin toned), drawn in the platform's color emoji font</summary>
        Emoji,
    }
}
