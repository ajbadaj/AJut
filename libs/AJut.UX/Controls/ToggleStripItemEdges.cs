namespace AJut.UX.Controls
{
    /// <summary>
    /// Which edges of one button in a ToggleStrip draw a separator, and which of its corners take the strip's corner
    /// radius, so the buttons read as one control: a separator between each pair of neighbors, and the strip's rounding
    /// only on its two outer ends. The same on every stack, and for either orientation: a horizontal strip's buttons
    /// meet left to right, a vertical strip's top to bottom.
    /// </summary>
    /// <param name="SeparatorLeft">Draw a separator on the left edge</param>
    /// <param name="SeparatorTop">Draw a separator on the top edge</param>
    /// <param name="SeparatorRight">Draw a separator on the right edge</param>
    /// <param name="SeparatorBottom">Draw a separator on the bottom edge</param>
    /// <param name="RoundTopLeft">Round the top left corner with the strip's radius</param>
    /// <param name="RoundTopRight">Round the top right corner with the strip's radius</param>
    /// <param name="RoundBottomRight">Round the bottom right corner with the strip's radius</param>
    /// <param name="RoundBottomLeft">Round the bottom left corner with the strip's radius</param>
    public readonly record struct ToggleStripItemEdges (
        bool SeparatorLeft, bool SeparatorTop, bool SeparatorRight, bool SeparatorBottom,
        bool RoundTopLeft, bool RoundTopRight, bool RoundBottomRight, bool RoundBottomLeft
    )
    {
        /// <summary>
        /// The edges of the button at <paramref name="index"/> among <paramref name="count"/> buttons showing in the strip.
        /// </summary>
        /// <param name="index">The button's place among the buttons showing, in strip order</param>
        /// <param name="count">How many buttons are showing</param>
        /// <param name="isVertical">True for a strip laid out top to bottom, false for left to right</param>
        /// <param name="trailingSeparator">
        /// True when the strip goes on past its last button (into an overflow button): the last button then draws a
        /// separator on its trailing edge and stays square there, since the strip's own border rounds that end.
        /// </param>
        public static ToggleStripItemEdges For (int index, int count, bool isVertical, bool trailingSeparator)
        {
            bool isFirst = index == 0;
            bool isLast = index == count - 1;

            // Along the strip: a separator leads every button but the first, and trails the last one when the strip
            // continues past it. Its leading end rounds on the first button, its trailing end on the last.
            bool separatorLeading = !isFirst;
            bool separatorTrailing = isLast && trailingSeparator;
            bool roundLeading = isFirst;
            bool roundTrailing = isLast && !trailingSeparator;

            // A strip of one row rounds both corners at each end of it.
            return Orient(isVertical, separatorLeading, separatorTrailing, false, roundLeading, roundTrailing, roundLeading, roundTrailing);
        }

        /// <summary>
        /// The edges of a button in a wrapping strip, which lays its buttons out in rows (columns, on a vertical strip),
        /// every row filled to the strip's far end (see <see cref="ToggleStripOverflowCalculator.ComputeWrapFill"/>). Along a
        /// row the buttons meet as they do in a strip of one row. Every row but the last draws a separator across its
        /// trailing side, toward the row after it. The strip's four corners round on the four buttons at its corners: the
        /// first row's first and last buttons, and the last row's.
        /// </summary>
        /// <param name="indexInRow">The button's place in its row</param>
        /// <param name="countInRow">How many buttons are in its row</param>
        /// <param name="row">Which row the button is on, from 0</param>
        /// <param name="rowCount">How many rows the strip has</param>
        /// <param name="isVertical">True for a strip laid out top to bottom, its rows being columns</param>
        public static ToggleStripItemEdges ForWrapped (int indexInRow, int countInRow, int row, int rowCount, bool isVertical)
        {
            bool isFirstInRow = indexInRow == 0;
            bool isLastInRow = indexInRow == countInRow - 1;
            bool isFirstRow = row == 0;
            bool isLastRow = row == rowCount - 1;
            return Orient(
                isVertical,
                separatorLeading: !isFirstInRow,
                separatorTrailing: false,
                separatorCrossTrailing: !isLastRow,
                roundLeadingStart: isFirstInRow && isFirstRow,
                roundTrailingStart: isLastInRow && isFirstRow,
                roundLeadingEnd: isFirstInRow && isLastRow,
                roundTrailingEnd: isLastInRow && isLastRow
            );
        }

        // Turns edges worked out along and across the strip into left, top, right and bottom. Along is left to right on a
        // horizontal strip and top to bottom on a vertical one, so leading is left or top and trailing is right or bottom.
        // Across is top to bottom on a horizontal strip (its rows) and left to right on a vertical one (its columns), so a
        // cross trailing separator is bottom or right. The rounding names a corner by its end along the strip (leading or
        // trailing) and its side across it (start, the first row's side, or end, the last row's).
        private static ToggleStripItemEdges Orient (
            bool isVertical,
            bool separatorLeading,
            bool separatorTrailing,
            bool separatorCrossTrailing,
            bool roundLeadingStart,
            bool roundTrailingStart,
            bool roundLeadingEnd,
            bool roundTrailingEnd
        )
        {
            return isVertical
                ? new ToggleStripItemEdges(
                    SeparatorLeft: false, SeparatorTop: separatorLeading, SeparatorRight: separatorCrossTrailing, SeparatorBottom: separatorTrailing,
                    RoundTopLeft: roundLeadingStart, RoundTopRight: roundLeadingEnd, RoundBottomRight: roundTrailingEnd, RoundBottomLeft: roundTrailingStart
                )
                : new ToggleStripItemEdges(
                    SeparatorLeft: separatorLeading, SeparatorTop: false, SeparatorRight: separatorTrailing, SeparatorBottom: separatorCrossTrailing,
                    RoundTopLeft: roundLeadingStart, RoundTopRight: roundTrailingStart, RoundBottomRight: roundTrailingEnd, RoundBottomLeft: roundLeadingEnd
                );
        }
    }
}
