namespace AJut.UX.Controls
{
    /// <summary>
    /// How an AJutToolbar item with a label and no icon gives way when the bar makes it small. Removing its label would leave
    /// nothing, so its label shrinks instead, to the bar's MinItemSize unless its initials need more. The text always keeps
    /// clear of the item's padding, and the whole label becomes the item's tooltip.
    /// </summary>
    public enum eToolbarLabelOnlyShrinkEffect
    {
        /// <summary>The label's initials, "RZ" for "Reset zoom", or the item's own Initials when it sets them</summary>
        Initials,

        /// <summary>
        /// As much of the label as fits, ending in an ellipsis: "Reset zo...", and never less than its first letter and the
        /// ellipsis, "R...", since an ellipsis alone would read as the bar's overflow button
        /// </summary>
        Ellipsis,

        /// <summary>As much of the label as fits, cut off at the item's padding with no mark</summary>
        Clip,
    }
}
