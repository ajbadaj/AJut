namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Where each item of a wrapping toggle strip goes, for a stack that places its buttons by frame (AppKit, UIKit and
    /// Android): its row, its place and length along the strip, its offset and depth across it, and its edges. It puts the
    /// shared wrap rules together (<see cref="ToggleStripOverflowCalculator.ComputeWrapRows"/>,
    /// <see cref="ToggleStripOverflowCalculator.ComputeWrapFill"/> and <see cref="ToggleStripItemEdges.ForWrapped"/>), so
    /// those stacks lay a Wrap strip out alike, and the way WinUI3 and WPF do with their own panels. Along is left to right
    /// on a horizontal strip and top to bottom on a vertical one; across is the other way, so a vertical strip's rows are
    /// columns.
    /// </summary>
    public sealed class ToggleStripWrapLayout
    {
        // ===========[ Setup/Construction/Teardown ]===================================
        private ToggleStripWrapLayout (Slot[] slots, int rowCount, double length, double crossLength)
        {
            this.Slots = slots;
            this.RowCount = rowCount;
            this.Length = length;
            this.CrossLength = crossLength;
        }

        // ===========[ Properties ]===================================
        /// <summary>Where each item goes, in strip order.</summary>
        public IReadOnlyList<Slot> Slots { get; }

        /// <summary>How many rows (columns, on a vertical strip) the items take.</summary>
        public int RowCount { get; }

        /// <summary>How far the strip runs along its axis: the length every row is filled to.</summary>
        public double Length { get; }

        /// <summary>How deep the rows are together, across the strip.</summary>
        public double CrossLength { get; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Lays the items out in rows: split against <paramref name="availableLength"/>, every row filled to
        /// <paramref name="fillLength"/> (or to the longest row), and the rows stacked across the strip, each as deep as its
        /// deepest item, with the separator under it when another row follows.
        /// </summary>
        /// <param name="itemLengths">
        /// Each item's length along the strip with room for a separator leading it, whether or not it has one, the way the
        /// frame-based stacks measure them, so an item's separator can't move it between rows
        /// </param>
        /// <param name="itemCrossLengths">Each item's depth across the strip, with no separator</param>
        /// <param name="separatorThickness">The thickness of the line between items, and between rows</param>
        /// <param name="availableLength">The length a row can take; unbounded (or NaN) keeps every item on one row</param>
        /// <param name="fillLength">
        /// The length every row is filled to, the strip's own length once it is laid out; NaN fills to the longest row,
        /// which is what the strip asks for when it is sized by its items
        /// </param>
        /// <param name="isVertical">True for a strip laid out top to bottom, its rows being columns</param>
        public static ToggleStripWrapLayout Compute (
            IReadOnlyList<double> itemLengths,
            IReadOnlyList<double> itemCrossLengths,
            double separatorThickness,
            double availableLength,
            double fillLength,
            bool isVertical
        )
        {
            int count = itemLengths.Count;
            if (count == 0)
            {
                return new ToggleStripWrapLayout(Array.Empty<Slot>(), 0, double.IsNaN(fillLength) ? 0.0 : fillLength, 0.0);
            }

            // 1. Split the rows. Every length has a separator's room in it, and the first item in a row won't use its own, so
            //    a row can take that much more than the strip's length. Without it a row that just fits is a separator over,
            //    and a strip at the length it asks for starts another row.
            double splitLength = double.IsNaN(availableLength) ? double.PositiveInfinity : availableLength + separatorThickness;
            int[] rows = ToggleStripOverflowCalculator.ComputeWrapRows(itemLengths, splitLength);
            int rowCount = rows[count - 1] + 1;

            // 2. Each item's length as it sits in its row (the first in a row draws no leading separator), its place in
            //    its row, and each row's length and depth
            var lengthsInRow = new double[count];
            var indexInRow = new int[count];
            var countInRow = new int[rowCount];
            var rowLengths = new double[rowCount];
            var rowCrossLengths = new double[rowCount];
            for (int i = 0; i < count; ++i)
            {
                int row = rows[i];
                bool isFirstInRow = (i == 0) || (rows[i - 1] != row);
                lengthsInRow[i] = isFirstInRow ? itemLengths[i] - separatorThickness : itemLengths[i];
                indexInRow[i] = countInRow[row]++;
                rowLengths[row] += lengthsInRow[i];
                rowCrossLengths[row] = Math.Max(rowCrossLengths[row], itemCrossLengths[i]);
            }

            // Every row but the last draws the separator under it, inside its items' depth
            for (int row = 0; row < rowCount - 1; ++row)
            {
                rowCrossLengths[row] += separatorThickness;
            }

            // 3. Fill every row to the strip's length
            double longestRow = 0.0;
            foreach (double rowLength in rowLengths)
            {
                longestRow = Math.Max(longestRow, rowLength);
            }

            double length = double.IsNaN(fillLength) ? longestRow : fillLength;
            double[] fill = ToggleStripOverflowCalculator.ComputeWrapFill(lengthsInRow, rows, length);

            // 4. Place each item along its row, and each row across the strip
            var slots = new Slot[count];
            double along = 0.0;
            double across = 0.0;
            for (int i = 0; i < count; ++i)
            {
                int row = rows[i];
                if ((i > 0) && (rows[i - 1] != row))
                {
                    across += rowCrossLengths[rows[i - 1]];
                    along = 0.0;
                }

                double itemLength = lengthsInRow[i] + fill[i];
                ToggleStripItemEdges edges = ToggleStripItemEdges.ForWrapped(indexInRow[i], countInRow[row], row, rowCount, isVertical);
                slots[i] = new Slot(row, along, itemLength, across, rowCrossLengths[row], edges);
                along += itemLength;
            }

            double crossLength = 0.0;
            foreach (double rowCrossLength in rowCrossLengths)
            {
                crossLength += rowCrossLength;
            }

            return new ToggleStripWrapLayout(slots, rowCount, length, crossLength);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Where one item goes in a wrapping strip.</summary>
        /// <param name="Row">The row (column, on a vertical strip) it is on, from 0</param>
        /// <param name="Along">Where it starts along the strip, from the strip's leading end</param>
        /// <param name="Length">How long it is along the strip, with its separators and its share of the row's fill</param>
        /// <param name="Across">Where its row starts across the strip</param>
        /// <param name="CrossLength">How deep it is across the strip: its row's depth, with the separator under the row</param>
        /// <param name="Edges">Which of its edges draw a separator and which of its corners round</param>
        public readonly record struct Slot (int Row, double Along, double Length, double Across, double CrossLength, ToggleStripItemEdges Edges);
    }
}
