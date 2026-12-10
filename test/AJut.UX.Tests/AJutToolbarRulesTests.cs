#nullable enable
namespace AJut.UX.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The toolbar layout every stack's AJutToolbar runs: when items go small, which hide and in what order, the room the
    /// overflow button takes, separators on the bar, and what the overflow menu lists.
    /// </summary>
    [TestClass]
    public class AJutToolbarRulesTests
    {
        private const double kFull = 50.0;
        private const double kSmall = 20.0;
        private const double kButton = 24.0;
        private const double kSeparator = 5.0;

        // ===========[ Room to spare ]===================================
        [TestMethod]
        public void EverythingFits_NothingGoesSmallOrHides ()
        {
            AJutToolbarRules.Layout layout = Lay(Items(3), 3 * kFull);

            Assert.IsFalse(layout.IsSmall.Any(_ => _));
            Assert.IsTrue(layout.IsShown.All(_ => _));
            Assert.IsFalse(layout.HasHiddenItems);
            Assert.AreEqual(0, layout.OverflowMenuIndices.Count);
        }

        [TestMethod]
        public void ABarWithNoLimit_ShowsEverythingAtFullSize ()
        {
            foreach (double unlimited in new[] { double.PositiveInfinity, double.NaN })
            {
                AJutToolbarRules.Layout layout = Lay(Items(3), unlimited, eShrinkBarWhen.BelowFixedShrinkLength, 1000.0);

                Assert.IsFalse(layout.IsSmall.Any(_ => _), $"Bar length {unlimited}");
                Assert.IsFalse(layout.HasHiddenItems, $"Bar length {unlimited}");
            }
        }

        // ===========[ OnOverflow ]===================================
        [TestMethod]
        public void OnOverflow_ItemsGoSmallOneAtATime_FromTheEndOfTheBar ()
        {
            // Twelve items, short of full size by two items' savings: the last two go small, the rest stay full
            double barLength = (12 * kFull) - (2 * (kFull - kSmall));

            AJutToolbarRules.Layout layout = Lay(Items(12), barLength);

            bool[] expectedSmall = Enumerable.Range(0, 12).Select(_ => _ >= 10).ToArray();
            CollectionAssert.AreEqual(expectedSmall, layout.IsSmall.ToArray());
            Assert.IsFalse(layout.HasHiddenItems, "Going small made room, so nothing hides");
        }

        [TestMethod]
        public void OnOverflow_StillShortWhenAllAreSmall_HidesLowestPriorityFirst_AndEveryShownItemStaysSmall ()
        {
            // Four small items need 80; 70 holds the button and two small items
            var items = new List<AJutToolbarItemMeasure> { Item(5), Item(0), Item(9), Item(1) };

            AJutToolbarRules.Layout layout = Lay(items, 70.0);

            CollectionAssert.AreEqual(new[] { 1, 3 }, layout.HiddenItemIndices.ToArray(), "Priorities 0 and 1 hide; 5 and 9 stay");
            Assert.IsTrue(layout.IsShown[0] && layout.IsShown[2]);
            Assert.IsTrue(layout.IsSmall[0] && layout.IsSmall[2], "Nothing shows its label while something is hidden");
        }

        [TestMethod]
        public void Hiding_AmongEqualPriorities_TheItemNearestTheEndGoesFirst ()
        {
            // Room for the button and two small items
            AJutToolbarRules.Layout layout = Lay(Items(4), kButton + (2 * kSmall));

            CollectionAssert.AreEqual(new[] { 2, 3 }, layout.HiddenItemIndices.ToArray());
        }

        [TestMethod]
        public void TheOverflowButton_TakesRoomOnlyOnceSomethingHides ()
        {
            // Exactly three small items: they fit with no button
            AJutToolbarRules.Layout exact = Lay(Items(3), 3 * kSmall);
            Assert.IsFalse(exact.HasHiddenItems);

            // One short of that: hiding one item frees 20, but the button costs 24, so a second item hides too
            AJutToolbarRules.Layout oneShort = Lay(Items(3), (3 * kSmall) - 1.0);
            CollectionAssert.AreEqual(new[] { 1, 2 }, oneShort.HiddenItemIndices.ToArray());
        }

        [TestMethod]
        public void TooShortForAnyItem_EveryItemHides ()
        {
            AJutToolbarRules.Layout layout = Lay(Items(3), kButton);

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, layout.HiddenItemIndices.ToArray());
            Assert.IsFalse(layout.IsShown.Any(_ => _));
        }

        [TestMethod]
        public void AnItemWithNoSmallLook_KeepsItsLength_AndStillHidesInTurn ()
        {
            // The middle item has no icon, so small is no shorter for it
            var items = new List<AJutToolbarItemMeasure> { Item(1), new AJutToolbarItemMeasure(kFull, kFull, 0, false), Item(1) };

            AJutToolbarRules.Layout layout = Lay(items, kButton + (2 * kSmall));

            CollectionAssert.AreEqual(new[] { 1 }, layout.HiddenItemIndices.ToArray());
        }

        // ===========[ Never ]===================================
        [TestMethod]
        public void Never_HidesWithoutGoingSmall ()
        {
            AJutToolbarRules.Layout layout = Lay(Items(4), kButton + (2 * kFull), eShrinkBarWhen.Never);

            Assert.IsFalse(layout.IsSmall.Any(_ => _));
            CollectionAssert.AreEqual(new[] { 2, 3 }, layout.HiddenItemIndices.ToArray());
        }

        // ===========[ BelowFixedShrinkLength ]===================================
        [TestMethod]
        public void BelowFixedShrinkLength_ShorterThanIt_EveryItemIsSmall_EvenWithRoomForFullSize ()
        {
            AJutToolbarRules.Layout layout = Lay(Items(3), 500.0, eShrinkBarWhen.BelowFixedShrinkLength, 600.0);

            Assert.IsTrue(layout.IsSmall.All(_ => _));
            Assert.IsFalse(layout.HasHiddenItems);
        }

        [TestMethod]
        public void BelowFixedShrinkLength_AtOrAboveIt_EveryItemIsFull_AndWhatDoesNotFitHidesAtFullSize ()
        {
            // At the fixed length: full size, though small would fit every item
            AJutToolbarRules.Layout layout = Lay(Items(4), 150.0, eShrinkBarWhen.BelowFixedShrinkLength, 150.0);

            Assert.IsFalse(layout.IsSmall.Any(_ => _));
            CollectionAssert.AreEqual(new[] { 2, 3 }, layout.HiddenItemIndices.ToArray());
        }

        [TestMethod]
        public void BelowFixedShrinkLength_WithNoLengthSet_ActsAsOnOverflow ()
        {
            double barLength = (12 * kFull) - (2 * (kFull - kSmall));
            AJutToolbarRules.Layout onOverflow = Lay(Items(12), barLength);

            foreach (double? unset in new double?[] { null, double.NaN })
            {
                AJutToolbarRules.Layout layout = Lay(Items(12), barLength, eShrinkBarWhen.BelowFixedShrinkLength, unset);

                CollectionAssert.AreEqual(onOverflow.IsSmall.ToArray(), layout.IsSmall.ToArray(), $"Fixed length {unset}");
            }
        }

        // ===========[ Separators ]===================================
        [TestMethod]
        public void Separators_OnTheBar_NeverLeadTrailOrDoubleUp ()
        {
            // | A | | B |
            var items = new List<AJutToolbarItemMeasure> { Sep(), Item(0), Sep(), Sep(), Item(0), Sep() };

            AJutToolbarRules.Layout layout = Lay(items, double.PositiveInfinity);

            CollectionAssert.AreEqual(new[] { false, true, true, false, true, false }, layout.IsShown.ToArray());
        }

        [TestMethod]
        public void ASeparatorLeftAtTheEnd_ByAHiddenItem_TakesNoRoom ()
        {
            // A | B: once B hides, the separator would trail, so it neither shows nor counts against the bar
            var items = new List<AJutToolbarItemMeasure> { Item(1), Sep(), Item(0) };

            AJutToolbarRules.Layout layout = Lay(items, kButton + kSmall);

            CollectionAssert.AreEqual(new[] { 2 }, layout.HiddenItemIndices.ToArray());
            CollectionAssert.AreEqual(new[] { true, false, false }, layout.IsShown.ToArray());
        }

        [TestMethod]
        public void ASeparatorBetweenTwoShownItems_CountsAgainstTheBar ()
        {
            // A | B at small size is 45: one short of that, and B hides
            var items = new List<AJutToolbarItemMeasure> { Item(1), Sep(), Item(0) };

            AJutToolbarRules.Layout fits = Lay(items, (2 * kSmall) + kSeparator);
            AJutToolbarRules.Layout oneShort = Lay(items, (2 * kSmall) + kSeparator - 1.0);

            Assert.IsFalse(fits.HasHiddenItems);
            Assert.IsTrue(oneShort.HasHiddenItems);
        }

        // ===========[ The overflow menu ]===================================
        [TestMethod]
        public void TheOverflowMenu_ListsHiddenItemsInBarOrder_WithADividerBetweenGroups ()
        {
            // A B | C D | E F, with B, E and F the lowest priority: the menu is B | E F, the two separators between B and E
            //  making one divider
            var items = new List<AJutToolbarItemMeasure>
            {
                Item(5), Item(0), Sep(), Item(5), Item(5), Sep(), Item(0), Item(0),
            };

            // Room for the button, A, C and D small, and the separator between A and C
            AJutToolbarRules.Layout layout = Lay(items, kButton + (3 * kSmall) + kSeparator);

            CollectionAssert.AreEqual(new[] { 1, 6, 7 }, layout.HiddenItemIndices.ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 6, 7 }, layout.OverflowMenuIndices.ToArray());
        }

        [TestMethod]
        public void TheOverflowMenu_NeverStartsOrEndsOnADivider ()
        {
            // A | B | C with only A and C hidden: the menu is A | C, with no divider before A or after C
            var items = new List<AJutToolbarItemMeasure> { Sep(), Item(0), Sep(), Item(5), Sep(), Item(0), Sep() };

            AJutToolbarRules.Layout layout = Lay(items, kButton + kSmall);

            CollectionAssert.AreEqual(new[] { 1, 5 }, layout.HiddenItemIndices.ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 5 }, layout.OverflowMenuIndices.ToArray());
        }

        // ===========[ Helper Methods ]===================================
        private static AJutToolbarRules.Layout Lay (List<AJutToolbarItemMeasure> items, double barLength, eShrinkBarWhen shrinkWhen = eShrinkBarWhen.OnOverflow, double? fixedShrinkLength = null)
        {
            return AJutToolbarRules.Compute(items, barLength, kButton, shrinkWhen, fixedShrinkLength);
        }

        private static AJutToolbarItemMeasure Item (int priority) => new AJutToolbarItemMeasure(kFull, kSmall, priority, false);

        private static AJutToolbarItemMeasure Sep () => new AJutToolbarItemMeasure(kSeparator, kSeparator, 0, true);

        private static List<AJutToolbarItemMeasure> Items (int count) => Enumerable.Range(0, count).Select(_ => Item(0)).ToList();
    }
}
