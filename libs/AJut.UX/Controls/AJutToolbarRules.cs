namespace AJut.UX.Controls
{
    using System.Collections.Generic;

    // ===========[ AJutToolbarRules ]==============================================
    // The layout every stack's AJutToolbar runs: given each item's length along the bar at full size and small (icon
    // only), its priority, and which items are separators, decide which items go small, which stay on the bar, and
    // what the overflow menu lists. The math is one dimensional, so it serves a bar of either orientation: a
    // horizontal bar passes widths, a vertical one heights.
    //
    // The order things give way in:
    //  1. Everything at full size fits: nothing changes, and no room is paid for an overflow button that will not show.
    //  2. Shrink, per eShrinkBarWhen:
    //     - OnOverflow: items go small one at a time, from the end of the bar toward its start, until everything fits.
    //     - BelowFixedShrinkLength: every item is small while the bar is shorter than the fixed length, and full
    //       otherwise; nothing goes small one at a time. With no fixed length it acts as OnOverflow.
    //     - Never: nothing goes small.
    //  3. Hide: what still does not fit leaves the bar one item at a time, lowest priority first, and among equal
    //     priorities the one nearest the end of the bar first. The overflow button's length is paid from the first hide
    //     on. Under OnOverflow every item is small by then, so a bar never hides a command while another shows its label.
    //
    // Separators are items too, with a length but no small look and no priority. One shows on the bar only between two
    // shown items, and only the first of several in a row, so the bar never starts, ends or doubles up on one. The
    // overflow menu lists the hidden items in bar order, with a divider wherever a separator lay between two of them,
    // under the same rule.
    public static class AJutToolbarRules
    {
        // Slack when comparing lengths, so a bar measured to exactly its items' length is not judged short by rounding
        private const double kLengthTolerance = 0.001;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Lays out a toolbar's items along a bar of <paramref name="barLength"/>: which go small, which stay on the bar,
        /// and what the overflow menu lists.
        /// </summary>
        /// <param name="items">Every item, in bar order</param>
        /// <param name="barLength">The bar's length; infinity or NaN for a bar with no limit, which shows everything at full size</param>
        /// <param name="overflowButtonLength">The overflow button's length, paid only while something is hidden; 0 for a bar with none</param>
        /// <param name="shrinkWhen">When items go small</param>
        /// <param name="fixedShrinkLength">The length below which every item is small, for <see cref="eShrinkBarWhen.BelowFixedShrinkLength"/>; null or NaN for none</param>
        public static Layout Compute (IReadOnlyList<AJutToolbarItemMeasure> items, double barLength, double overflowButtonLength, eShrinkBarWhen shrinkWhen, double? fixedShrinkLength)
        {
            int count = items.Count;
            var isSmall = new bool[count];
            var isOnBar = new bool[count];
            for (int index = 0; index < count; ++index)
            {
                isOnBar[index] = true;
            }

            // 1. A bar with no limit shows everything at full size
            bool isLimited = !double.IsNaN(barLength) && !double.IsPositiveInfinity(barLength);
            if (count == 0 || !isLimited)
            {
                return BuildLayout(items, isSmall, isOnBar);
            }

            // 2. Shrink. A fixed shrink length decides the size by itself; otherwise items go small one at a time from the
            //  end, and only once the full size does not fit.
            bool hasFixedShrinkLength = fixedShrinkLength.HasValue && !double.IsNaN(fixedShrinkLength.Value);
            if (shrinkWhen == eShrinkBarWhen.BelowFixedShrinkLength && hasFixedShrinkLength)
            {
                if (barLength < fixedShrinkLength!.Value)
                {
                    for (int index = 0; index < count; ++index)
                    {
                        isSmall[index] = !items[index].IsSeparator;
                    }
                }
            }
            else if (shrinkWhen != eShrinkBarWhen.Never && !Fits(items, isSmall, isOnBar, barLength, overflowButtonLength))
            {
                for (int index = count - 1; index >= 0; --index)
                {
                    if (items[index].IsSeparator)
                    {
                        continue;
                    }

                    isSmall[index] = true;
                    if (Fits(items, isSmall, isOnBar, barLength, overflowButtonLength))
                    {
                        break;
                    }
                }
            }

            // 3. Hide, lowest priority first, until what is left fits. Everything hiding leaves only the overflow button.
            if (!Fits(items, isSmall, isOnBar, barLength, overflowButtonLength))
            {
                foreach (int index in HidingOrder(items))
                {
                    isOnBar[index] = false;
                    if (Fits(items, isSmall, isOnBar, barLength, overflowButtonLength))
                    {
                        break;
                    }
                }
            }

            return BuildLayout(items, isSmall, isOnBar);
        }

        // ===========[ Helper Methods ]===================================
        private static bool Fits (IReadOnlyList<AJutToolbarItemMeasure> items, bool[] isSmall, bool[] isOnBar, double barLength, double overflowButtonLength)
        {
            double length = WalkIncluded(items, isOnBar, isSmall, null);
            if (HasHiddenItem(items, isOnBar))
            {
                length += overflowButtonLength;
            }

            return length <= barLength + kLengthTolerance;
        }

        private static bool HasHiddenItem (IReadOnlyList<AJutToolbarItemMeasure> items, bool[] isOnBar)
        {
            for (int index = 0; index < items.Count; ++index)
            {
                if (!items[index].IsSeparator && !isOnBar[index])
                {
                    return true;
                }
            }

            return false;
        }

        // Walks the items a pass includes (the ones on the bar, or the ones in the menu), adding up their lengths and
        //  the separators that show between them: a separator shows only once an included item is behind it and another
        //  is ahead of it, and only the first of several in a row. Marks those separators in separatorShown when given.
        //  The one walk serves both the length check and the final layout, so they can never disagree.
        private static double WalkIncluded (IReadOnlyList<AJutToolbarItemMeasure> items, bool[] isIncluded, bool[]? isSmall, bool[]? separatorShown)
        {
            double length = 0.0;
            bool hasIncludedBehind = false;
            int pendingSeparator = -1;
            for (int index = 0; index < items.Count; ++index)
            {
                AJutToolbarItemMeasure item = items[index];
                if (item.IsSeparator)
                {
                    if (hasIncludedBehind && pendingSeparator < 0)
                    {
                        pendingSeparator = index;
                    }

                    continue;
                }

                if (!isIncluded[index])
                {
                    continue;
                }

                if (pendingSeparator >= 0)
                {
                    length += items[pendingSeparator].FullLength;
                    if (separatorShown != null)
                    {
                        separatorShown[pendingSeparator] = true;
                    }

                    pendingSeparator = -1;
                }

                length += ((isSmall != null) && isSmall[index]) ? item.SmallLength : item.FullLength;
                hasIncludedBehind = true;
            }

            return length;
        }

        // Every item (not separator), lowest priority first, and among equal priorities the one nearest the end first
        private static List<int> HidingOrder (IReadOnlyList<AJutToolbarItemMeasure> items)
        {
            var order = new List<int>(items.Count);
            for (int index = 0; index < items.Count; ++index)
            {
                if (!items[index].IsSeparator)
                {
                    order.Add(index);
                }
            }

            order.Sort(
                (left, right) =>
                {
                    int byPriority = items[left].Priority.CompareTo(items[right].Priority);
                    return byPriority != 0 ? byPriority : right.CompareTo(left);
                }
            );

            return order;
        }

        private static Layout BuildLayout (IReadOnlyList<AJutToolbarItemMeasure> items, bool[] isSmall, bool[] isOnBar)
        {
            int count = items.Count;

            // The bar: items as decided, separators by the walk over what is on it
            var isShown = new bool[count];
            WalkIncluded(items, isOnBar, null, isShown);

            // The menu: the hidden items, and the separators the walk over them shows
            var isInMenu = new bool[count];
            var menuSeparators = new bool[count];
            var hidden = new List<int>();
            for (int index = 0; index < count; ++index)
            {
                if (items[index].IsSeparator)
                {
                    continue;
                }

                isShown[index] = isOnBar[index];
                isInMenu[index] = !isOnBar[index];
                if (isInMenu[index])
                {
                    hidden.Add(index);
                }
            }

            WalkIncluded(items, isInMenu, null, menuSeparators);
            var menu = new List<int>();
            for (int index = 0; index < count; ++index)
            {
                if (isInMenu[index] || menuSeparators[index])
                {
                    menu.Add(index);
                }
            }

            return new Layout(isSmall, isShown, hidden, menu);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Where each of a toolbar's items goes, from <see cref="Compute"/>. Every list is indexed or ordered by bar position.</summary>
        public sealed class Layout
        {
            internal Layout (bool[] isSmall, bool[] isShown, List<int> hiddenItemIndices, List<int> overflowMenuIndices)
            {
                this.IsSmall = isSmall;
                this.IsShown = isShown;
                this.HiddenItemIndices = hiddenItemIndices;
                this.OverflowMenuIndices = overflowMenuIndices;
            }

            /// <summary>Whether each item is small (icon only). Always false for a separator.</summary>
            public IReadOnlyList<bool> IsSmall { get; }

            /// <summary>Whether each item, separators included, shows on the bar</summary>
            public IReadOnlyList<bool> IsShown { get; }

            /// <summary>The items (never separators) that are off the bar, in bar order</summary>
            public IReadOnlyList<int> HiddenItemIndices { get; }

            /// <summary>What the overflow menu lists, in bar order: the hidden items, and the separators that divide their groups</summary>
            public IReadOnlyList<int> OverflowMenuIndices { get; }

            public bool HasHiddenItems => this.HiddenItemIndices.Count > 0;
        }
    }
}
