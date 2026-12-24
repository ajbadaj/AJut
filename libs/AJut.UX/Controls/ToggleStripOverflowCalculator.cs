namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;

    // ===========[ ToggleStripOverflowCalculator ]==============================
    // Pure layout math shared by every stack's ToggleStrip: given each item's length along the strip,
    // which items are selected, the length available, and the room to reserve for the overflow button,
    // decide which items stay in the strip and which move to the overflow popup.
    //
    // The math is one dimensional, so it serves a strip of either orientation: a horizontal strip passes
    // widths, a vertical one passes heights. Nothing here knows or cares which.
    //
    // Rules (this is the "leading-window" behavior - items never reorder):
    //  1. If every item fits in the available length, nothing overflows and the reserved button
    //     space is irrelevant (no room is paid for a button that is not going to show).
    //  2. Otherwise the item just picked (the strip's SelectedItem) gets first claim on the budget, so
    //     an item picked from the overflow popup comes into the strip even when other items were
    //     selected before it. Then the other selected items (in positional order), then the leftover
    //     budget is filled with unselected items (also in positional order). Selection only changes
    //     which items make the cut - the visible items keep their original order.
    //  3. The strip is never left completely empty when at least one item exists: the item just
    //     picked shows if there is one, otherwise the shortest.

    public static class ToggleStripOverflowCalculator
    {
        /// <summary>
        /// Splits a strip's items between the strip and its overflow popup. Every length is measured along the strip:
        /// widths for a horizontal strip, heights for a vertical one.
        /// </summary>
        /// <param name="itemLengths">Each item's length along the strip, in strip order</param>
        /// <param name="isSelected">Whether each item is selected, in strip order; selected items are kept first</param>
        /// <param name="availableLength">The strip's length</param>
        /// <param name="reservedOverflowLength">The overflow button's length, reserved only when something overflows</param>
        public static ToggleStripOverflowResult Compute (IReadOnlyList<double> itemLengths, IReadOnlyList<bool> isSelected, double availableLength, double reservedOverflowLength)
        {
            return Compute(itemLengths, isSelected, availableLength, reservedOverflowLength, -1);
        }

        /// <summary>
        /// Splits a strip's items between the strip and its overflow popup, with the item just picked claiming the strip
        /// first. Every length is measured along the strip: widths for a horizontal strip, heights for a vertical one.
        /// </summary>
        /// <param name="itemLengths">Each item's length along the strip, in strip order</param>
        /// <param name="isSelected">Whether each item is selected, in strip order; selected items are kept first</param>
        /// <param name="availableLength">The strip's length</param>
        /// <param name="reservedOverflowLength">The overflow button's length, reserved only when something overflows</param>
        /// <param name="pickedIndex">
        /// The item just picked (the strip's SelectedItem), kept ahead of every other item; -1, or an item that is not
        /// selected, for none
        /// </param>
        public static ToggleStripOverflowResult Compute (IReadOnlyList<double> itemLengths, IReadOnlyList<bool> isSelected, double availableLength, double reservedOverflowLength, int pickedIndex)
        {
            int count = itemLengths?.Count ?? 0;
            var visible = new List<int>(count);
            var overflow = new List<int>(count);

            // 1. Everything fits (or there is nothing to place): no overflow.
            double totalLength = 0.0;
            for (int i = 0; i < count; ++i)
            {
                totalLength += itemLengths[i];
            }

            if (count == 0 || totalLength <= availableLength)
            {
                for (int i = 0; i < count; ++i)
                {
                    visible.Add(i);
                }

                return new ToggleStripOverflowResult(visible, overflow);
            }

            // 2. Overflow is happening - leave room for the overflow button.
            double budget = availableLength - reservedOverflowLength;
            var keep = new bool[count];
            double used = 0.0;

            // 2a. The item just picked claims first, then the other selected items (positional order).
            bool hasPicked = (pickedIndex >= 0) && (pickedIndex < count) && IsItemSelected(isSelected, pickedIndex);
            if (hasPicked && (itemLengths[pickedIndex] <= budget))
            {
                keep[pickedIndex] = true;
                used += itemLengths[pickedIndex];
            }

            for (int i = 0; i < count; ++i)
            {
                if (!keep[i]
                    && IsItemSelected(isSelected, i)
                    && (used + itemLengths[i] <= budget))
                {
                    keep[i] = true;
                    used += itemLengths[i];
                }
            }

            // 2b. Fill the rest of the budget with unselected items (positional order).
            for (int i = 0; i < count; ++i)
            {
                if (keep[i] || IsItemSelected(isSelected, i))
                {
                    continue;
                }

                if (used + itemLengths[i] <= budget)
                {
                    keep[i] = true;
                    used += itemLengths[i];
                }
            }

            // 2c. Never show an empty strip - fall back to the item just picked, or else the shortest single item.
            if (used == 0.0 && hasPicked)
            {
                keep[pickedIndex] = true;
            }
            else if (used == 0.0)
            {
                int shortest = 0;
                for (int i = 1; i < count; ++i)
                {
                    if (itemLengths[i] < itemLengths[shortest])
                    {
                        shortest = i;
                    }
                }

                keep[shortest] = true;
            }

            // 3. Partition, preserving positional order in both lists.
            for (int i = 0; i < count; ++i)
            {
                if (keep[i])
                {
                    visible.Add(i);
                }
                else
                {
                    overflow.Add(i);
                }
            }

            return new ToggleStripOverflowResult(visible, overflow);
        }

        /// <summary>
        /// Whether a strip's length along its axis is set by its layout rather than by its items, which is when its items can
        /// be split against that length. A strip sized by its items is as long as the items it shows, so splitting against
        /// its own length moves an item to the overflow, which shortens the strip, which splits again: it shrinks to one item,
        /// or its toolkit gives up on the layout (WinUI3 throws a LayoutCycleException). A strip sized by its items never
        /// overflows, and shows every item, clipped by whatever holds it.
        /// </summary>
        /// <param name="hasSetLength">
        /// The strip was given its length along its axis: a Width or Height of its own, or an exact size from its parent
        /// </param>
        /// <param name="isStretched">The strip stretches along its axis to the length its parent offers</param>
        /// <param name="offeredLength">
        /// The length the strip's parent offers it along its axis; infinite when the parent sizes to its content along that
        /// axis, as a StackPanel does along its own, where stretching has nothing to stretch to
        /// </param>
        public static bool IsLengthSetByLayout (bool hasSetLength, bool isStretched, double offeredLength)
        {
            return hasSetLength
                || (isStretched && !double.IsInfinity(offeredLength) && !double.IsNaN(offeredLength));
        }

        /// <summary>
        /// The row each item of a wrapping strip goes on (a column, on a vertical strip), in strip order. Items flow along
        /// the strip and the next one starts a new row when it would run past <paramref name="availableLength"/>; the first
        /// item on a row never wraps, even when it alone is longer. Wrapping hides nothing and moves nothing out of order,
        /// so every item, selected or not, stays in the strip. An unbounded length puts everything on one row.
        /// </summary>
        /// <param name="itemLengths">Each item's length along the strip, in strip order</param>
        /// <param name="availableLength">
        /// The length a row can take: the strip's inside length along its axis, and a separator more when each item's length has
        /// room for a separator leading it, since the first item on a row draws none
        /// </param>
        public static int[] ComputeWrapRows (IReadOnlyList<double> itemLengths, double availableLength)
        {
            // The flow is SimpleWrapLayout's, every stack's wrap panel's, run along the strip's axis. Each item is given a
            // cross size of exactly one with no spacing, so the line an item lands on is its slot's Y.
            const double kLineThickness = 1.0;

            // Lengths that aren't whole numbers round as they are added up, so a row that fits exactly can come out over by the
            // last digit of a double. This is far more than that, and far less than anyone can see.
            const double kRoundingRoom = 0.001;
            int count = itemLengths?.Count ?? 0;
            var sizes = new WrapItemSize[count];
            for (int i = 0; i < count; ++i)
            {
                sizes[i] = new WrapItemSize(itemLengths[i], kLineThickness);
            }

            SimpleWrapLayout layout = SimpleWrapLayout.Compute(sizes, availableLength + kRoundingRoom, 0.0, 0.0);
            var rows = new int[count];
            for (int i = 0; i < count; ++i)
            {
                rows[i] = (int)Math.Round(layout.Slots[i].Y / kLineThickness);
            }

            return rows;
        }

        /// <summary>
        /// The length each item of a wrapping strip grows by so every row ends flush with the strip's far end, the last row
        /// too: a row shorter than <paramref name="stripLength"/> shares what it is short by equally among its items, the way
        /// justified text spreads its spaces, so no row leaves empty strip after it. A row already as long takes nothing.
        /// </summary>
        /// <param name="itemLengths">Each item's length as it sits in its row, in strip order</param>
        /// <param name="rows">The row each item is on, from <see cref="ComputeWrapRows"/></param>
        /// <param name="stripLength">
        /// How far the strip runs along its axis inside its frame: the length its layout sets, or its longest row when it is
        /// sized by its items
        /// </param>
        public static double[] ComputeWrapFill (IReadOnlyList<double> itemLengths, IReadOnlyList<int> rows, double stripLength)
        {
            int count = itemLengths?.Count ?? 0;
            var fill = new double[count];
            if ((count == 0) || double.IsInfinity(stripLength) || double.IsNaN(stripLength))
            {
                return fill;
            }

            // 1. How long each row runs, and how many items it holds
            int rowCount = rows[count - 1] + 1;
            var rowLengths = new double[rowCount];
            var rowItemCounts = new int[rowCount];
            for (int i = 0; i < count; ++i)
            {
                rowLengths[rows[i]] += itemLengths[i];
                ++rowItemCounts[rows[i]];
            }

            // 2. Each item takes an equal share of what its row is short by
            for (int i = 0; i < count; ++i)
            {
                int row = rows[i];
                fill[i] = Math.Max(0.0, stripLength - rowLengths[row]) / rowItemCounts[row];
            }

            return fill;
        }

        private static bool IsItemSelected (IReadOnlyList<bool> isSelected, int index)
            => isSelected != null && index < isSelected.Count && isSelected[index];
    }

    public readonly struct ToggleStripOverflowResult
    {
        public ToggleStripOverflowResult (IReadOnlyList<int> visibleIndices, IReadOnlyList<int> overflowIndices)
        {
            this.VisibleIndices = visibleIndices;
            this.OverflowIndices = overflowIndices;
        }

        public IReadOnlyList<int> VisibleIndices { get; }
        public IReadOnlyList<int> OverflowIndices { get; }
        public bool HasOverflow => this.OverflowIndices.Count > 0;
    }
}
