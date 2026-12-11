#nullable enable
namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The toolbar layout every stack's AJutToolbar runs: when items lose their labels, horizontally and vertically,
    /// which hide and in what order, the room the overflow button takes, separators on the bar, what the overflow menu
    /// lists, and the smallest the bar can be.
    /// </summary>
    [TestClass]
    public class AJutToolbarRulesTests
    {
        private const double kFull = 50.0;
        private const double kSmall = 20.0;
        private const double kButton = 24.0;
        private const double kButtonThickness = 30.0;
        private const double kMinItemSize = 30.0;
        private const double kInsetAlong = 6.0;
        private const double kInsetAcross = 12.0;
        private const double kSeparator = 5.0;
        private const double kVerticalItem = 30.0;
        private const double kWidestItem = 120.0;
        private const double kNarrowBar = 100.0;
        private const double kWideBar = 200.0;
        private const eToolbarShrinkEffect kBelowFixedWidth = eToolbarShrinkEffect.RemoveLabelsBelowFixedWidth;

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
                AJutToolbarRules.Layout layout = Lay(Items(3), unlimited, kBelowFixedWidth, 1000.0);

                Assert.IsFalse(layout.IsSmall.Any(_ => _), $"Bar length {unlimited}");
                Assert.IsFalse(layout.HasHiddenItems, $"Bar length {unlimited}");
            }
        }

        // ===========[ Horizontal: RemoveLabelsOnOverflow ]===================================
        [TestMethod]
        public void RemoveLabelsOnOverflow_ItemsGoSmallOneAtATime_FromTheEndOfTheBar ()
        {
            // Twelve items, short of full size by two items' savings: the last two go small, the rest stay full
            double barLength = (12 * kFull) - (2 * (kFull - kSmall));

            AJutToolbarRules.Layout layout = Lay(Items(12), barLength);

            bool[] expectedSmall = Enumerable.Range(0, 12).Select(_ => _ >= 10).ToArray();
            CollectionAssert.AreEqual(expectedSmall, layout.IsSmall.ToArray());
            Assert.IsFalse(layout.HasHiddenItems, "Going small made room, so nothing hides");
        }

        [TestMethod]
        public void RemoveLabelsOnOverflow_StillShortWhenAllAreSmall_HidesLowestPriorityFirst_AndEveryShownItemStaysSmall ()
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

        // ===========[ Horizontal: Never ]===================================
        [TestMethod]
        public void Never_HidesWithoutGoingSmall ()
        {
            AJutToolbarRules.Layout layout = Lay(Items(4), kButton + (2 * kFull), eToolbarShrinkEffect.Never);

            Assert.IsFalse(layout.IsSmall.Any(_ => _));
            CollectionAssert.AreEqual(new[] { 2, 3 }, layout.HiddenItemIndices.ToArray());
        }

        // ===========[ Horizontal: RemoveLabelsBelowFixedWidth ]===================================
        [TestMethod]
        public void RemoveLabelsBelowFixedWidth_NarrowerThanIt_EveryItemIsSmall_EvenWithRoomForFullSize ()
        {
            AJutToolbarRules.Layout layout = Lay(Items(3), 500.0, kBelowFixedWidth, 600.0);

            Assert.IsTrue(layout.IsSmall.All(_ => _));
            Assert.IsFalse(layout.HasHiddenItems);
        }

        [TestMethod]
        public void RemoveLabelsBelowFixedWidth_AtOrAboveIt_EveryItemIsFull_AndWhatDoesNotFitHidesAtFullSize ()
        {
            // At the fixed width: full size, though small would fit every item
            AJutToolbarRules.Layout layout = Lay(Items(4), 150.0, kBelowFixedWidth, 150.0);

            Assert.IsFalse(layout.IsSmall.Any(_ => _));
            CollectionAssert.AreEqual(new[] { 2, 3 }, layout.HiddenItemIndices.ToArray());
        }

        [TestMethod]
        public void RemoveLabelsBelowFixedWidth_WithNoWidthSet_ActsAsRemoveLabelsOnOverflow ()
        {
            double barLength = (12 * kFull) - (2 * (kFull - kSmall));
            AJutToolbarRules.Layout onOverflow = Lay(Items(12), barLength);

            foreach (double? unset in new double?[] { null, double.NaN })
            {
                AJutToolbarRules.Layout layout = Lay(Items(12), barLength, kBelowFixedWidth, unset);

                CollectionAssert.AreEqual(onOverflow.IsSmall.ToArray(), layout.IsSmall.ToArray(), $"Fixed width {unset}");
            }
        }

        // ===========[ Vertical ]===================================
        [TestMethod]
        public void Vertical_WidestItemWiderThanTheBar_EveryLabelGoes_ThoughTheHeightHasRoom ()
        {
            var items = new List<AJutToolbarItemMeasure> { VItem(0), Sep(), VItem(0), VItem(0) };

            AJutToolbarRules.Layout layout = LayVertical(items, 1000.0, kNarrowBar);

            CollectionAssert.AreEqual(new[] { true, false, true, true }, layout.IsSmall.ToArray(), "Every item but the separator");
            Assert.IsFalse(layout.HasHiddenItems);
        }

        [TestMethod]
        public void Vertical_RunningOutOfHeight_HidesByPriority_AndKeepsLabelsWhileTheBarIsWideEnough ()
        {
            // Removing a label saves no height, so a vertical bar short of height goes straight to hiding
            var items = new List<AJutToolbarItemMeasure> { VItem(5), VItem(0), VItem(9), VItem(1) };

            AJutToolbarRules.Layout layout = LayVertical(items, kButton + (2 * kVerticalItem), kWideBar);

            CollectionAssert.AreEqual(new[] { 1, 3 }, layout.HiddenItemIndices.ToArray());
            Assert.IsFalse(layout.IsSmall.Any(_ => _));
        }

        [TestMethod]
        public void Vertical_RemoveLabelsBelowFixedWidth_TheFixedWidthAloneDecides ()
        {
            // Narrower than the fixed width: no labels, though the widest item fits
            AJutToolbarRules.Layout narrower = LayVertical(Items(3, VItem), 1000.0, kWideBar, kBelowFixedWidth, kWideBar + 1.0);
            Assert.IsTrue(narrower.IsSmall.All(_ => _));

            // At the fixed width: labels, though the widest item does not fit
            AJutToolbarRules.Layout atIt = LayVertical(Items(3, VItem), 1000.0, kNarrowBar, kBelowFixedWidth, kNarrowBar);
            Assert.IsFalse(atIt.IsSmall.Any(_ => _));
        }

        [TestMethod]
        public void Vertical_Never_KeepsLabelsOnANarrowBar ()
        {
            AJutToolbarRules.Layout layout = LayVertical(Items(3, VItem), 1000.0, kNarrowBar, eToolbarShrinkEffect.Never);

            Assert.IsFalse(layout.IsSmall.Any(_ => _));
        }

        [TestMethod]
        public void Vertical_ABarWithNoWidthLimit_KeepsLabels ()
        {
            foreach (eToolbarShrinkEffect effect in new[] { eToolbarShrinkEffect.RemoveLabelsOnOverflow, kBelowFixedWidth })
            {
                foreach (double unlimited in new[] { double.PositiveInfinity, double.NaN })
                {
                    AJutToolbarRules.Layout layout = LayVertical(Items(3, VItem), 1000.0, unlimited, effect, kWideBar);

                    Assert.IsFalse(layout.IsSmall.Any(_ => _), $"{effect}, bar width {unlimited}");
                }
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

        // ===========[ Initials ]===================================
        [TestMethod]
        public void InitialsOf_EachWordsFirstLetter_UpperCased ()
        {
            Assert.AreEqual("RZ", AJutToolbarRules.InitialsOf("Reset zoom"));
            Assert.AreEqual("P", AJutToolbarRules.InitialsOf("Paste"));
        }

        [TestMethod]
        public void InitialsOf_ExtraWhiteSpace_AddsNoInitials ()
        {
            Assert.AreEqual("ZI", AJutToolbarRules.InitialsOf("  zoom \t  in  "));
        }

        [TestMethod]
        public void InitialsOf_NoWords_IsEmpty ()
        {
            Assert.AreEqual(string.Empty, AJutToolbarRules.InitialsOf(null));
            Assert.AreEqual(string.Empty, AJutToolbarRules.InitialsOf("   "));
        }

        [TestMethod]
        public void InitialsOf_AWordStartingWithACombinedCharacter_KeepsItWhole ()
        {
            // An E with a combining acute accent is two chars and one letter; taking one char would drop the accent
            string accented = "E\u0301cole";
            Assert.AreEqual("E\u0301", AJutToolbarRules.InitialsOf(accented));
        }

        [TestMethod]
        public void ShortestEllipsisOf_IsTheFirstLetterAndAnEllipsis ()
        {
            Assert.AreEqual("L\u2026", AJutToolbarRules.ShortestEllipsisOf("Labeled only"));
            Assert.AreEqual("E\u0301\u2026", AJutToolbarRules.ShortestEllipsisOf("  E\u0301cole"), "The first letter is a whole text element, after any leading white space");
            Assert.AreEqual(string.Empty, AJutToolbarRules.ShortestEllipsisOf("   "));
        }

        // ===========[ Smallest size ]===================================
        [TestMethod]
        public void SmallestSize_IsTheThickestSmallItemAcross_AndTheOverflowButtonAlong_InsideTheInsets ()
        {
            var items = new List<AJutToolbarItemMeasure>
            {
                Item(0) with { SmallThickness = 32.0 },
                Item(0) with { SmallThickness = 40.0 },
                Sep(),
            };

            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(items, kMinItemSize, kButton, kButtonThickness, kInsetAlong, kInsetAcross);

            Assert.AreEqual(kButton + kInsetAlong, smallest.Along);
            Assert.AreEqual(40.0 + kInsetAcross, smallest.Across);
        }

        [TestMethod]
        public void SmallestSize_NoItemIsThinnerThanMinItemSize ()
        {
            var items = new List<AJutToolbarItemMeasure> { Item(0) with { SmallThickness = 12.0 } };

            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(items, kMinItemSize, 0.0, 0.0, 0.0, 0.0);

            Assert.AreEqual(kMinItemSize, smallest.Across);
        }

        [TestMethod]
        public void SmallestSize_ASeparatorSetsNothingAcross ()
        {
            var items = new List<AJutToolbarItemMeasure> { Item(0) with { SmallThickness = 20.0 }, Sep() with { SmallThickness = 80.0 } };

            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(items, kMinItemSize, 0.0, 0.0, 0.0, 0.0);

            Assert.AreEqual(kMinItemSize, smallest.Across);
        }

        [TestMethod]
        public void SmallestSize_AThickerOverflowButton_SetsTheBarsThickness ()
        {
            var items = new List<AJutToolbarItemMeasure> { Item(0) with { SmallThickness = 20.0 } };

            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(items, 0.0, kButton, 44.0, 0.0, 0.0);

            Assert.AreEqual(44.0, smallest.Across);
        }

        [TestMethod]
        public void SmallestSize_WithNoOverflowButton_IsNothingAlongButTheInsets ()
        {
            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(Items(3), kMinItemSize, 0.0, 0.0, kInsetAlong, kInsetAcross);

            Assert.AreEqual(kInsetAlong, smallest.Along);
            Assert.AreEqual(kMinItemSize + kInsetAcross, smallest.Across);
        }

        [TestMethod]
        public void SmallestSize_OfAnEmptyBar_IsItsInsets_WithNoRoomForTheOverflowButton ()
        {
            AJutToolbarRules.BarSize smallest = AJutToolbarRules.ComputeSmallestSize(new List<AJutToolbarItemMeasure>(), kMinItemSize, kButton, kButtonThickness, kInsetAlong, kInsetAcross);

            Assert.AreEqual(kInsetAlong, smallest.Along);
            Assert.AreEqual(kInsetAcross, smallest.Across);
        }

        // ===========[ Helper Methods ]===================================
        private static AJutToolbarRules.Layout Lay (List<AJutToolbarItemMeasure> items, double barLength, eToolbarShrinkEffect shrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow, double? fixedShrinkWidth = null)
        {
            return AJutToolbarRules.ComputeHorizontal(items, barLength, kButton, shrinkEffect, fixedShrinkWidth);
        }

        // A vertical bar whose widest item with its label is kWidestItem wide
        private static AJutToolbarRules.Layout LayVertical (List<AJutToolbarItemMeasure> items, double barHeight, double barWidth, eToolbarShrinkEffect shrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow, double? fixedShrinkWidth = null)
        {
            return AJutToolbarRules.ComputeVertical(items, barHeight, kButton, barWidth, kWidestItem, shrinkEffect, fixedShrinkWidth);
        }

        // In a vertical bar the label sits beside the icon, so an item is as tall small as full
        private static AJutToolbarItemMeasure VItem (int priority) => new AJutToolbarItemMeasure(kVerticalItem, kVerticalItem, priority, false);

        private static List<AJutToolbarItemMeasure> Items (int count, Func<int, AJutToolbarItemMeasure> make)
        {
            return Enumerable.Range(0, count).Select(_ => make(0)).ToList();
        }

        private static AJutToolbarItemMeasure Item (int priority) => new AJutToolbarItemMeasure(kFull, kSmall, priority, false);

        private static AJutToolbarItemMeasure Sep () => new AJutToolbarItemMeasure(kSeparator, kSeparator, 0, true);

        private static List<AJutToolbarItemMeasure> Items (int count) => Enumerable.Range(0, count).Select(_ => Item(0)).ToList();
    }
}
