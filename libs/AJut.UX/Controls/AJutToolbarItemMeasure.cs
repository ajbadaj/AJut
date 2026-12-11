namespace AJut.UX.Controls
{
    /// <summary>
    /// One AJutToolbar item as <see cref="AJutToolbarRules"/> lays it out. Lengths are along the bar: widths for a
    /// horizontal bar, heights for a vertical one.
    /// </summary>
    /// <param name="FullLength">The item's length with its label</param>
    /// <param name="SmallLength">The item's length when small (label removed, icon only); the same as its full length when it has no small look</param>
    /// <param name="Priority">Higher stays on the bar longer; ignored for a separator</param>
    /// <param name="IsSeparator">True for a separator, which has no small look and shows only between two shown items</param>
    public readonly record struct AJutToolbarItemMeasure (double FullLength, double SmallLength, int Priority, bool IsSeparator);
}
