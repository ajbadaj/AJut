namespace AJut.UX.Controls
{
    // ===========[ eToggleStripChoice ]=========================================
    // What a toggle strip item stands for. None and All are views of the selection, never part of it: a lit None means
    // nothing is selected and lights alone, and a lit All means every item is, and lights beside them. They are the
    // choices the strip adds (AddNone, AddAll), or a [Flags] enum's own zero member and its member that combines every
    // shown flag.

    public enum eToggleStripChoice
    {
        /// <summary>An ordinary item: one of the strip's values.</summary>
        Item,

        /// <summary>The None choice: lit while nothing is selected, and picking it deselects everything.</summary>
        None,

        /// <summary>The All choice: lit while every item is selected, and picking it selects every item.</summary>
        All,
    }
}
