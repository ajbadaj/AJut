namespace AJut.UX.Tests
{
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Where a wrapping toggle strip's items go on the stacks that place them by frame. Each item is 50 long and 20 deep,
    /// measured with a separator's room of 1 leading it, so two fit a row of 110 and a third does not.
    /// </summary>
    [TestClass]
    public class ToggleStripWrapLayoutTests
    {
        private const double kSeparator = 1.0;
        private const double kItemLength = 51.0;
        private const double kItemDepth = 20.0;
        private const double kRowRoom = 110.0;

        [TestMethod]
        public void WrapLayout_ItemsPastARowsRoom_GoOnTheNextRow_InOrder ()
        {
            ToggleStripWrapLayout layout = Lay(count: 5, kRowRoom, fillLength: double.NaN);

            CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 2 }, layout.Slots.Select(slot => slot.Row).ToArray());
            Assert.AreEqual(3, layout.RowCount);
        }

        [TestMethod]
        public void WrapLayout_SizedByItsItems_EveryRowEndsAtTheLongestRow ()
        {
            // Two rows of two and a last row of one: the last fills out to the length of the others
            ToggleStripWrapLayout layout = Lay(count: 5, kRowRoom, fillLength: double.NaN);

            Assert.AreEqual((2 * kItemLength) - kSeparator, layout.Length, "The strip is as long as its longest row");
            AssertEveryRowEndsAt(layout, layout.Length);
        }

        [TestMethod]
        public void WrapLayout_GivenALongerLength_EveryRowEndsThere ()
        {
            ToggleStripWrapLayout layout = Lay(count: 5, kRowRoom, fillLength: kRowRoom);

            Assert.AreEqual(kRowRoom, layout.Length);
            AssertEveryRowEndsAt(layout, kRowRoom);
        }

        [TestMethod]
        public void WrapLayout_RowsStackAcross_EachAsDeepAsItsItems_WithTheSeparatorUnderEveryRowButTheLast ()
        {
            ToggleStripWrapLayout layout = Lay(count: 5, kRowRoom, fillLength: double.NaN);

            CollectionAssert.AreEqual(
                new[] { 0.0, 0.0, kItemDepth + kSeparator, kItemDepth + kSeparator, 2 * (kItemDepth + kSeparator) },
                layout.Slots.Select(slot => slot.Across).ToArray(),
                "Each row starts where the one before it ends"
            );
            Assert.AreEqual(kItemDepth + kSeparator, layout.Slots[0].CrossLength, "A row with another after it takes the separator under it");
            Assert.AreEqual(kItemDepth, layout.Slots[4].CrossLength, "The last row has no separator under it");
            Assert.AreEqual((3 * kItemDepth) + (2 * kSeparator), layout.CrossLength);
        }

        [TestMethod]
        public void WrapLayout_ARowOfDifferentDepths_IsAsDeepAsItsDeepest ()
        {
            ToggleStripWrapLayout layout = ToggleStripWrapLayout.Compute(
                new[] { kItemLength, kItemLength, kItemLength },
                new[] { 20.0, 30.0, 20.0 },
                kSeparator,
                kRowRoom,
                double.NaN,
                isVertical: false
            );

            Assert.AreEqual(30.0 + kSeparator, layout.Slots[0].CrossLength, "The first row is as deep as its deeper item");
            Assert.AreEqual(30.0 + kSeparator, layout.Slots[2].Across, "The second row starts under it");
        }

        [TestMethod]
        public void WrapLayout_UnboundedRoom_KeepsOneRow ()
        {
            ToggleStripWrapLayout layout = Lay(count: 5, double.PositiveInfinity, fillLength: double.NaN);

            Assert.AreEqual(1, layout.RowCount);
            Assert.AreEqual((5 * kItemLength) - kSeparator, layout.Length);
            Assert.AreEqual(kItemDepth, layout.CrossLength);
        }

        [TestMethod]
        public void WrapLayout_NoItems_TakesNoRoom ()
        {
            ToggleStripWrapLayout layout = Lay(count: 0, kRowRoom, fillLength: double.NaN);

            Assert.AreEqual(0, layout.Slots.Count);
            Assert.AreEqual(0.0, layout.Length);
            Assert.AreEqual(0.0, layout.CrossLength);
        }

        // ===========[ Helper Methods ]===================================
        private static ToggleStripWrapLayout Lay (int count, double availableLength, double fillLength)
        {
            return ToggleStripWrapLayout.Compute(
                Enumerable.Repeat(kItemLength, count).ToArray(),
                Enumerable.Repeat(kItemDepth, count).ToArray(),
                kSeparator,
                availableLength,
                fillLength,
                isVertical: false
            );
        }

        // Each row runs from the strip's leading end, item after item with no gap, to the length given
        private static void AssertEveryRowEndsAt (ToggleStripWrapLayout layout, double length)
        {
            const double kTolerance = 0.0001;
            for (int row = 0; row < layout.RowCount; ++row)
            {
                ToggleStripWrapLayout.Slot[] inRow = layout.Slots.Where(slot => slot.Row == row).ToArray();
                Assert.AreEqual(0.0, inRow[0].Along, kTolerance, $"Row {row} starts at the leading end");
                for (int i = 1; i < inRow.Length; ++i)
                {
                    Assert.AreEqual(inRow[i - 1].Along + inRow[i - 1].Length, inRow[i].Along, kTolerance, $"Row {row} item {i} starts where the one before it ends");
                }

                ToggleStripWrapLayout.Slot last = inRow[inRow.Length - 1];
                Assert.AreEqual(length, last.Along + last.Length, kTolerance, $"Row {row} ends at {length}");
            }
        }
    }
}
