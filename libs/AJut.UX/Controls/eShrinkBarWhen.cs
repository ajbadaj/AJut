namespace AJut.UX.Controls
{
    /// <summary>When an AJutToolbar's items go small (icon only, the label moving to the tooltip)</summary>
    public enum eShrinkBarWhen
    {
        /// <summary>Items keep their full look, and only hide when the bar runs out of length</summary>
        Never,

        /// <summary>
        /// When the items would not all fit at full size, they go small one at a time, from the end of the bar toward its
        /// start, before any hides. While anything is hidden, every item still shown is small.
        /// </summary>
        OnOverflow,

        /// <summary>
        /// Every item is small while the bar is shorter than its FixedShrinkLength, and full otherwise; anything that still
        /// does not fit hides, at either size. With no FixedShrinkLength set, this acts as <see cref="OnOverflow"/>.
        /// </summary>
        BelowFixedShrinkLength,
    }
}
