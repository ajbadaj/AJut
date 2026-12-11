namespace AJut.UX.Controls
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    // ===========[ AJutToolbarRules ]==============================================
    // The layout every stack's AJutToolbar runs: given each item's length along the bar with its label and small (its
    // label removed, icon only), its priority, and which items are separators, decide which items go small, which stay
    // on the bar, and what the overflow menu lists.
    //
    // Removing a label only saves width, since the label sits beside the icon in a bar of either orientation, so the
    // two orientations give way differently:
    //  - A horizontal bar (ComputeHorizontal): its length is its width, so removing labels and hiding items share it.
    //  - A vertical bar (ComputeVertical): its width decides the labels, all together, since the bar is as wide as its
    //    widest item; its height decides only what hides.
    //
    // The order a horizontal bar gives way in:
    //  1. Everything with labels fits: nothing changes, and no room is paid for an overflow button that will not show.
    //  2. Remove labels, per eToolbarShrinkEffect:
    //     - RemoveLabelsOnOverflow: items go small one at a time, from the end of the bar toward its start, until
    //       everything fits.
    //     - RemoveLabelsBelowFixedWidth: every item is small while the bar is narrower than the fixed width, and full
    //       otherwise; nothing goes small one at a time. With no fixed width it acts as RemoveLabelsOnOverflow.
    //     - Never: nothing goes small.
    //  3. Hide: what still does not fit leaves the bar one item at a time, lowest priority first, and among equal
    //     priorities the one nearest the end of the bar first. The overflow button's length is paid from the first hide
    //     on. Under RemoveLabelsOnOverflow every item is small by then, so a bar never hides a command while another shows
    //     its label.
    // A vertical bar decides its labels first, from its width, then hides by priority what does not fit its height.
    //
    // Separators are items too, with a length but no small look and no priority. One shows on the bar only between two
    // shown items, and only the first of several in a row, so the bar never starts, ends or doubles up on one. The
    // overflow menu lists the hidden items in bar order, with a divider wherever a separator lay between two of them,
    // under the same rule.
    //
    // It also gives the smallest a bar can be once everything has given way (ComputeSmallestSize), which every stack
    // holds in its own layout and reports as its bar's SmallestSize.
    public static class AJutToolbarRules
    {
        // Slack when comparing lengths, so a bar measured to exactly its items' length is not judged short by rounding
        private const double kLengthTolerance = 0.001;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Lays out a horizontal toolbar's items along a bar <paramref name="barWidth"/> wide: which go small, which stay on
        /// the bar, and what the overflow menu lists.
        /// </summary>
        /// <param name="items">Every item, in bar order, with its widths</param>
        /// <param name="barWidth">The bar's width; infinity or NaN for a bar with no limit, which shows everything at full size</param>
        /// <param name="overflowButtonWidth">The overflow button's width, paid only while something is hidden; 0 for a bar with none</param>
        /// <param name="shrinkEffect">How items give way across the bar's width</param>
        /// <param name="fixedShrinkWidth">The width below which every item is small, for <see cref="eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth"/>; null or NaN for none</param>
        public static Layout ComputeHorizontal (IReadOnlyList<AJutToolbarItemMeasure> items, double barWidth, double overflowButtonWidth, eToolbarShrinkEffect shrinkEffect, double? fixedShrinkWidth)
        {
            int count = items.Count;
            var isSmall = new bool[count];
            bool[] isOnBar = AllOnBar(count);

            // 1. A bar with no limit shows everything at full size
            if (count == 0 || !IsLimited(barWidth))
            {
                return BuildLayout(items, isSmall, isOnBar);
            }

            // 2. Remove labels. A fixed shrink width decides by itself; otherwise items go small one at a time from the
            //  end, and only once the full size does not fit.
            if (shrinkEffect == eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth && IsSet(fixedShrinkWidth))
            {
                SetAllSmall(items, isSmall, barWidth < fixedShrinkWidth!.Value);
            }
            else if (shrinkEffect != eToolbarShrinkEffect.Never && !Fits(items, isSmall, isOnBar, barWidth, overflowButtonWidth))
            {
                for (int index = count - 1; index >= 0; --index)
                {
                    if (items[index].IsSeparator)
                    {
                        continue;
                    }

                    isSmall[index] = true;
                    if (Fits(items, isSmall, isOnBar, barWidth, overflowButtonWidth))
                    {
                        break;
                    }
                }
            }

            // 3. Hide what still does not fit
            HideUntilFits(items, isSmall, isOnBar, barWidth, overflowButtonWidth);
            return BuildLayout(items, isSmall, isOnBar);
        }

        /// <summary>
        /// Lays out a vertical toolbar's items down a bar <paramref name="barHeight"/> tall and <paramref name="barWidth"/>
        /// wide: its width decides whether the items keep their labels, all together, and its height which stay on the bar
        /// and what the overflow menu lists.
        /// </summary>
        /// <param name="items">Every item, in bar order, with its heights</param>
        /// <param name="barHeight">The bar's height; infinity or NaN for a bar with no limit, on which nothing hides</param>
        /// <param name="overflowButtonHeight">The overflow button's height, paid only while something is hidden; 0 for a bar with none</param>
        /// <param name="barWidth">The bar's width; infinity or NaN for a bar with no limit, on which items keep their labels</param>
        /// <param name="widestFullItemWidth">The width of the widest item with its label</param>
        /// <param name="shrinkEffect">How items give way across the bar's width</param>
        /// <param name="fixedShrinkWidth">The width below which every item is small, for <see cref="eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth"/>; null or NaN for none</param>
        public static Layout ComputeVertical (IReadOnlyList<AJutToolbarItemMeasure> items, double barHeight, double overflowButtonHeight, double barWidth, double widestFullItemWidth, eToolbarShrinkEffect shrinkEffect, double? fixedShrinkWidth)
        {
            int count = items.Count;
            var isSmall = new bool[count];
            bool[] isOnBar = AllOnBar(count);

            // 1. Labels, from the width alone: a fixed shrink width decides by itself; otherwise they go once the widest
            //  item with its label is wider than the bar
            if (IsLimited(barWidth))
            {
                if (shrinkEffect == eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth && IsSet(fixedShrinkWidth))
                {
                    SetAllSmall(items, isSmall, barWidth < fixedShrinkWidth!.Value);
                }
                else if (shrinkEffect != eToolbarShrinkEffect.Never)
                {
                    SetAllSmall(items, isSmall, widestFullItemWidth > barWidth + kLengthTolerance);
                }
            }

            // 2. Hide what does not fit the height. Removing labels saves no height, so it is no way to fit here.
            if (count > 0 && IsLimited(barHeight))
            {
                HideUntilFits(items, isSmall, isOnBar, barHeight, overflowButtonHeight);
            }

            return BuildLayout(items, isSmall, isOnBar);
        }

        /// <summary>
        /// The smallest a toolbar can be once everything that gives way has, its border and padding included: across, its
        /// thickest item in its smallest look, no item under <paramref name="minItemSize"/>, or its overflow button; along,
        /// its overflow button, the one thing left once everything else hides. Each stack measures its own items and
        /// overflow button, and reports the result as its bar's SmallestSize.
        /// </summary>
        /// <param name="items">Every item the bar lays out, in any order, with its <see cref="AJutToolbarItemMeasure.SmallThickness"/></param>
        /// <param name="minItemSize">The least any item (not separator) is across the bar</param>
        /// <param name="overflowButtonLength">The overflow button's length along the bar; 0 for a bar with none</param>
        /// <param name="overflowButtonThickness">The overflow button's size across the bar; 0 for a bar with none</param>
        /// <param name="insetAlong">The bar's border and padding at both of its ends, added up</param>
        /// <param name="insetAcross">The bar's border and padding at both of its sides, added up</param>
        public static BarSize ComputeSmallestSize (IReadOnlyList<AJutToolbarItemMeasure> items, double minItemSize, double overflowButtonLength, double overflowButtonThickness, double insetAlong, double insetAcross)
        {
            // 1. Across: the thickest item in its smallest look, and never under MinItemSize. A separator stretches across
            //  the bar, so it sets nothing.
            double across = 0.0;
            foreach (AJutToolbarItemMeasure item in items)
            {
                if (!item.IsSeparator)
                {
                    across = System.Math.Max(across, System.Math.Max(item.SmallThickness, minItemSize));
                }
            }

            // 2. The overflow button, only on a bar with something it could take: once everything hides, it is all the bar
            //  holds along, and it is as thick as anything across
            double along = 0.0;
            if (items.Count > 0)
            {
                along = overflowButtonLength;
                across = System.Math.Max(across, overflowButtonThickness);
            }

            // 3. The border and padding go around all of it
            return new BarSize(along + insetAlong, across + insetAcross);
        }

        /// <summary>
        /// The initials a label-only item shows once it is small, under <see cref="eToolbarLabelOnlyShrinkEffect.Initials"/>:
        /// the first character of each word, upper cased, so "Reset zoom" becomes "RZ". Words are split on white space, and a
        /// character is a whole text element, so an accented letter or an emoji is never cut in half. Empty for a label with
        /// no words.
        /// </summary>
        public static string InitialsOf (string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return string.Empty;
            }

            var initials = new StringBuilder();
            foreach (string word in label.Split((char[]?)null, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string first = StringInfo.GetNextTextElement(word);
                initials.Append(first.ToUpper(CultureInfo.CurrentCulture));
            }

            return initials.ToString();
        }

        /// <summary>
        /// The least <see cref="eToolbarLabelOnlyShrinkEffect.Ellipsis"/> trims a label to: its first character and an
        /// ellipsis, so "Labeled only" never gets shorter than "L...". An ellipsis alone would read as the bar's overflow
        /// button. The character is a whole text element, after any leading white space. Empty for a label with nothing in it.
        /// </summary>
        public static string ShortestEllipsisOf (string? label)
        {
            // U+2026, the ellipsis a platform draws when it trims text, so what is measured is what is drawn
            const string kEllipsis = "\u2026";

            if (string.IsNullOrWhiteSpace(label))
            {
                return string.Empty;
            }

            return StringInfo.GetNextTextElement(label.TrimStart()) + kEllipsis;
        }

        // ===========[ Helper Methods ]===================================
        private static bool IsLimited (double length) => !double.IsNaN(length) && !double.IsPositiveInfinity(length);

        private static bool IsSet (double? length) => length.HasValue && !double.IsNaN(length.Value);

        private static bool[] AllOnBar (int count)
        {
            var isOnBar = new bool[count];
            for (int index = 0; index < count; ++index)
            {
                isOnBar[index] = true;
            }

            return isOnBar;
        }

        private static void SetAllSmall (IReadOnlyList<AJutToolbarItemMeasure> items, bool[] isSmall, bool small)
        {
            for (int index = 0; index < items.Count; ++index)
            {
                isSmall[index] = small && !items[index].IsSeparator;
            }
        }

        // Hides items, lowest priority first, until what is left fits. Everything hiding leaves only the overflow button.
        private static void HideUntilFits (IReadOnlyList<AJutToolbarItemMeasure> items, bool[] isSmall, bool[] isOnBar, double barLength, double overflowButtonLength)
        {
            if (Fits(items, isSmall, isOnBar, barLength, overflowButtonLength))
            {
                return;
            }

            foreach (int index in HidingOrder(items))
            {
                isOnBar[index] = false;
                if (Fits(items, isSmall, isOnBar, barLength, overflowButtonLength))
                {
                    return;
                }
            }
        }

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
        /// <summary>
        /// Where each of a toolbar's items goes, from <see cref="ComputeHorizontal"/> or <see cref="ComputeVertical"/>. Every
        /// list is indexed or ordered by bar position.
        /// </summary>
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

        /// <summary>A toolbar's size from <see cref="ComputeSmallestSize"/>, along the bar and across it</summary>
        /// <param name="Along">The bar's length: its width when horizontal, its height when vertical</param>
        /// <param name="Across">The bar's thickness: its height when horizontal, its width when vertical</param>
        public readonly record struct BarSize (double Along, double Across);
    }
}
