namespace AJut.UX.Controls
{
    // ===========[ eToggleStripChoicePlacement ]================================
    // Where a ToggleStrip puts a None or All choice it adds (AddNone, AddAll). The None choice always comes before the All
    // choice, so with both at the same end the strip reads None, All at the start or None, All at the end. A [Flags]
    // enum's own None or All member is never moved: it stays where the enum declares it.

    public enum eToggleStripChoicePlacement
    {
        /// <summary>Before the strip's items.</summary>
        First,

        /// <summary>After the strip's items.</summary>
        Last,
    }
}
