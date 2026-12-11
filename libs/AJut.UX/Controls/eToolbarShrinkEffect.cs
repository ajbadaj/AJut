namespace AJut.UX.Controls
{
    /// <summary>
    /// How an AJutToolbar gives way across its width: by removing its items' labels (icon only, the label moving to the
    /// tooltip). Removing labels only saves width, so it is about width whichever way the bar runs: a horizontal bar's
    /// length, or a vertical bar's breadth.
    /// </summary>
    public enum eToolbarShrinkEffect
    {
        /// <summary>Items always keep their labels, and only hide when the bar runs out of length</summary>
        Never,

        /// <summary>
        /// Labels go when the items would not fit the bar's width with them. A horizontal bar removes them one item at a
        /// time, from its end toward its start, before any item hides, and while anything is hidden every item still shown
        /// has none. A vertical bar removes them all together, since it is as wide as its widest item.
        /// </summary>
        RemoveLabelsOnOverflow,

        /// <summary>
        /// Every item's label goes while the bar is narrower than its FixedShrinkWidth, and every item keeps it otherwise;
        /// anything that still does not fit the bar's length hides, either way. With no FixedShrinkWidth set, this acts as
        /// <see cref="RemoveLabelsOnOverflow"/>.
        /// </summary>
        RemoveLabelsBelowFixedWidth,
    }
}
