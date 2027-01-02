namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Globalization;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Windows.Foundation;

    /// <summary>What dragging a <see cref="GridSplitter"/> does to the rows or columns beside it, whatever they are sized by</summary>
    [TestClass]
    public class GridSplitterTests
    {
        private const double kGridLength = 400.0;
        private const double kAutoLength = 80.0;
        private const double kSplitterLength = 10.0;
        private const double kTolerance = 0.01;

        // Every splitter is made on one XAML thread, for all the tests here: a control type first made on one test's thread
        //  does not work on another's
        private static readonly Lazy<Outcomes> g_outcomes = new Lazy<Outcomes>(() => XamlTestThread.Run(DragSplitters));

        [TestMethod]
        public void GridSplitter_BetweenAPixelSizeAndAStar_ResizesThePixelSizeInPixels ()
        {
            AssertDrag("120, 10, 1*", new[] { 120.0, 10.0, 270.0 }, g_outcomes.Value.PixelThenStar);
            AssertDrag("1*, 10, 80", new[] { 310.0, 10.0, 80.0 }, g_outcomes.Value.StarThenPixel);
            AssertDrag("120, 10, 1*", new[] { 120.0, 10.0, 270.0 }, g_outcomes.Value.PixelRowThenStar);
        }

        [TestMethod]
        public void GridSplitter_BetweenTwoPixelSizes_TradesPixelsBetweenThem ()
        {
            AssertDrag("120, 10, 130, 1*", new[] { 120.0, 10.0, 130.0, 140.0 }, g_outcomes.Value.TwoPixels);
        }

        [TestMethod]
        public void GridSplitter_BesideAnAutoSize_TurnsItIntoAPixelSize ()
        {
            AssertDrag("100, 10, 1*", new[] { 100.0, 10.0, 290.0 }, g_outcomes.Value.AutoThenStar);
            AssertDrag("120, 10, 60, 1*", new[] { 120.0, 10.0, 60.0, 210.0 }, g_outcomes.Value.PixelThenAuto);
        }

        [TestMethod]
        public void GridSplitter_PressedWithoutMoving_LeavesAnAutoSizeAuto ()
        {
            AssertDrag("Auto, 10, 1*", new[] { 80.0, 10.0, 310.0 }, g_outcomes.Value.AutoNotMoved);
        }

        [TestMethod]
        public void GridSplitter_BetweenStars_KeepsThemStars ()
        {
            AssertDrag("1.2*, 10, 0.8*", new[] { 234.0, 10.0, 156.0 }, g_outcomes.Value.Stars);
        }

        [TestMethod]
        public void GridSplitter_DraggedPastTheMinimum_StopsAtIt ()
        {
            Assert.AreEqual(30.0, g_outcomes.Value.StarsPastTheMinimum.Lengths[0], kTolerance, "The star column dragged closed");
            Assert.AreEqual(30.0, g_outcomes.Value.PixelPastTheMinimum.Lengths[0], kTolerance, "The pixel column dragged closed");
            Assert.AreEqual(30.0, g_outcomes.Value.StarPastTheMinimum.Lengths[2], kTolerance, "The star column a pixel column was dragged over");
        }

        [TestMethod]
        public void GridSplitter_DraggedPastAColumnsOwnLimits_StopsAtThem ()
        {
            AssertDrag("180, 10, 70, 1*", new[] { 180.0, 10.0, 70.0, 140.0 }, g_outcomes.Value.PastAColumnsMaximum);
            AssertDrag("50, 10, 200, 1*", new[] { 50.0, 10.0, 200.0, 140.0 }, g_outcomes.Value.PastAColumnsMinimum);
        }

        [TestMethod]
        public void GridSplitter_DraggedPastTheFarColumnsLimits_StopsAtThem ()
        {
            AssertDrag("130, 10, 120, 1*", new[] { 130.0, 10.0, 120.0, 140.0 }, g_outcomes.Value.PastTheFarColumnsMinimum);
            AssertDrag("90, 10, 160, 1*", new[] { 90.0, 10.0, 160.0, 140.0 }, g_outcomes.Value.PastTheFarColumnsMaximum);
        }

        [TestMethod]
        public void GridSplitter_DraggedOutAndBack_EndsWhereItStarted ()
        {
            AssertDrag("80, 10, 1*", new[] { 80.0, 10.0, 310.0 }, g_outcomes.Value.OutAndBack);
        }

        [TestMethod]
        public void GridSplitter_WithAnotherStarInTheGrid_LeavesItAlone ()
        {
            AssertDrag("120, 10, 0.862*, 1*", new[] { 120.0, 10.0, 125.0, 145.0 }, g_outcomes.Value.PixelBesideTwoStars);
            AssertDrag("215, 10, 0.207*, 1*", new[] { 215.0, 10.0, 30.0, 145.0 }, g_outcomes.Value.PixelBesideTwoStarsPastTheMinimum);
            AssertDrag("1.143*, 10, 80, 10, 1*", new[] { 160.0, 10.0, 80.0, 10.0, 140.0 }, g_outcomes.Value.PixelBetweenTwoStars);
            AssertDrag("200, 10, 11.667*, 1*", new[] { 200.0, 10.0, 175.0, 15.0 }, g_outcomes.Value.PixelBesideASmallStar);
        }

        [TestMethod]
        public void GridSplitter_BesideAStarAtItsMaximum_StillResizesThePixelSize ()
        {
            AssertDrag("30, 10, 1*", new[] { 30.0, 10.0, 200.0 }, g_outcomes.Value.ClosedBesideAStarAtItsMaximum);
            AssertDrag("360, 10, 1*", new[] { 360.0, 10.0, 30.0 }, g_outcomes.Value.OpenedBesideAStarAtItsMaximum);
        }

        [TestMethod]
        public void GridSplitter_BetweenStarsWithOneHeldAtItsMinimum_MovesWithThePointer ()
        {
            AssertDrag("1.692*, 10, 0.577*, 0.731*", new[] { 220.0, 10.0, 75.0, 95.0 }, g_outcomes.Value.StarHeldAtItsMinimum);
            AssertDrag("2.038*, 10, 0.231*, 0.731*", new[] { 265.0, 10.0, 30.0, 95.0 }, g_outcomes.Value.StarHeldAtItsMinimumPastTheMinimum);
        }

        [TestMethod]
        public void GridSplitter_BesideStarsAllAtTheirMaximum_StopsAtTheMinimum ()
        {
            AssertDrag("260, 10, 0.3*, 1*", new[] { 260.0, 10.0, 30.0, 100.0 }, g_outcomes.Value.PixelBesideStarsAtTheirMaximum);
            AssertDrag("30, 10, 1*, 1*", new[] { 30.0, 10.0, 100.0, 100.0 }, g_outcomes.Value.PixelClosedBesideStarsAtTheirMaximum);
            AssertDrag("260, 10, 1.5*, 5*", new[] { 260.0, 10.0, 30.0, 100.0 }, g_outcomes.Value.PixelBesideUnevenStarsAtTheirMaximum);
        }

        [TestMethod]
        public void GridSplitter_DraggedAgainWithEveryStarAtALimit_StillLeavesTheOthersAlone ()
        {
            AssertDrag("160, 10, 0.931*, 0.621*, 0.828*", new[] { 160.0, 10.0, 90.0, 60.0, 80.0 }, g_outcomes.Value.DraggedAgainWithEveryStarAtALimit);
        }

        [TestMethod]
        public void GridSplitter_BetweenTheOnlyTwoStars_KeepsTheirSum ()
        {
            AssertDrag("2.769*, 10, 1.231*", new[] { 270.0, 10.0, 120.0 }, g_outcomes.Value.OnlyTwoStarsWithOneAtItsMinimum);
            AssertDrag("1.846*, 10, 2.154*", new[] { 180.0, 10.0, 210.0 }, g_outcomes.Value.OnlyTwoStarsWithOneAtItsMaximum);
            AssertDrag("3*, 10, 1*", new[] { 200.0, 10.0, 190.0 }, g_outcomes.Value.OnlyTwoStarsOutAndBack);
            AssertDrag("1.004*, 10, 0.996*", new[] { 100.0, 10.0, 100.0 }, g_outcomes.Value.OnlyTwoStarsAtTheirMaximum);
            AssertDrag("0.133*, 10, 1.867*", new[] { 90.0, 10.0, 300.0 }, g_outcomes.Value.OnlyTwoStarsWithOneClosed);
        }

        [TestMethod]
        public void GridSplitter_EveryStarClosed_CanBeOpenedAgain ()
        {
            Assert.AreEqual("", g_outcomes.Value.OpenedAfterEveryStarClosed.Failure);
            Assert.AreEqual(340.0, g_outcomes.Value.OpenedAfterEveryStarClosed.Lengths[0], kTolerance, "The pixel column");
            Assert.AreEqual(50.0, g_outcomes.Value.OpenedAfterEveryStarClosed.Lengths[2], kTolerance, "The star column that had been closed");
        }

        [TestMethod]
        public void GridSplitter_StarsSqueezedToNothing_KeepTheirSharesWhenThereIsRoomAgain ()
        {
            AssertDrag("290, 10, 1*, 1*", new[] { 290.0, 10.0, 50.0, 50.0 }, g_outcomes.Value.StarsSqueezedToNothing);
        }

        [TestMethod]
        public void GridSplitter_BesideAStarWithNoValue_OpensIt ()
        {
            AssertDrag("50, 10, 1*, 1*", new[] { 50.0, 10.0, 340.0, 0.0 }, g_outcomes.Value.StarWithNoValue);
            AssertDrag("100, 10, 0*, 1*", new[] { 100.0, 10.0, 0.0, 0.0 }, g_outcomes.Value.StarWithNoValueOutAndBack);
        }

        [TestMethod]
        public void GridSplitter_WithAnotherStarHidden_LeavesTheHiddenOneItsShare ()
        {
            AssertDrag("1.205*, 10, 0.795*, 1*", new[] { 235.0, 10.0, 155.0, 0.0 }, g_outcomes.Value.DraggedTwiceWithAHiddenStar);
        }

        [TestMethod]
        public void GridSplitter_AnotherStarSetDuringADrag_KeepsWhatItWasSetTo ()
        {
            AssertDrag("120, 10, 0.862*, 0*", new[] { 120.0, 10.0, 270.0, 0.0 }, g_outcomes.Value.AnotherStarSetDuringADrag);
        }

        [TestMethod]
        public void GridSplitter_AnotherStarSqueezedToASliver_KeepsItsValue ()
        {
            Assert.AreEqual("0.677*, 10, 40, 1*, 3.446*", g_outcomes.Value.AnotherStarSqueezedToASliver.Sizes);
        }

        [TestMethod]
        public void GridSplitter_DraggedAfterTheGridShrankUnderAPixelSize_MovesWithThePointer ()
        {
            // The app made the pixel size 750, and the window goes from 1000 to 400. The star is held at its minimum, and the
            //  pixel size runs 460 past the end of the grid.
            AssertDrag("1*, 10, 750", new[] { 100.0, 10.0, 750.0 }, g_outcomes.Value.ShrunkNotMoved);
            AssertDrag("1*, 10, 270", new[] { 120.0, 10.0, 270.0 }, g_outcomes.Value.ShrunkThenDragged);
            AssertDrag("1*, 10, 270", new[] { 120.0, 10.0, 270.0 }, g_outcomes.Value.ShrunkThenDraggedRows);
            AssertDrag("1*, 10, 30", new[] { 360.0, 10.0, 30.0 }, g_outcomes.Value.ShrunkThenDraggedPastTheMinimum);

            // The grid's own margin and padding are room it doesn't have
            AssertDrag("1*, 10, 230", new[] { 120.0, 10.0, 230.0 }, g_outcomes.Value.ShrunkWithAMarginAndPaddingThenDragged);
        }

        [TestMethod]
        public void GridSplitter_PressedOrDraggedBackAfterTheGridShrank_KeepsThePixelSize ()
        {
            // So that the window maximized again shows the panel at the size it had
            AssertDrag("1*, 10, 750", new[] { 100.0, 10.0, 750.0 }, g_outcomes.Value.ShrunkThenDraggedTowardTheStar);
            AssertDrag("1*, 10, 750", new[] { 100.0, 10.0, 750.0 }, g_outcomes.Value.ShrunkThenDraggedOutAndBack);
        }

        [TestMethod]
        public void GridSplitter_GridShrinksUnderADraggedSize_ShrinksItToFit ()
        {
            AssertSizes(g_outcomes.Value.PanelBeforeRestored, "290, 10, 1*");
            AssertSizes(g_outcomes.Value.PanelAfterRestored, "1*, 10, 290");
            AssertSizes(g_outcomes.Value.PanelRowRestored, "290, 10, 1*");

            // As narrow as that, the star has no room to give, so the next step is all the panel's
            AssertSizes(g_outcomes.Value.PanelNarrowedTwice, "290, 10, 1*", "190, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_GridGrowsAgain_GivesADraggedSizeBack ()
        {
            AssertSizes(g_outcomes.Value.PanelMaximizedAgain, "290, 10, 1*", "590, 10, 1*", "750, 10, 1*", "750, 10, 1*");
            AssertSizes(g_outcomes.Value.PanelAfterMaximizedAgain, "1*, 10, 290", "1*, 10, 750");
        }

        [TestMethod]
        public void GridSplitter_GridShrinksButADraggedSizeStillFits_LeavesIt ()
        {
            AssertSizes(g_outcomes.Value.PanelStillFits, "750, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_GridTooSmallForBothPanels_StopsAtTheMinimum ()
        {
            AssertSizes(g_outcomes.Value.PanelWithNoRoom, "30, 10, 1*", "750, 10, 1*");
            AssertSizes(g_outcomes.Value.PanelWithNoRoomForItsOwnMinimum, "120, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_StarWithNoMinimum_KeepsTheSmallestPanelSize ()
        {
            AssertSizes(g_outcomes.Value.PanelBesideAStarWithNoMinimum, "360, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_GridWithOtherRowsAndEdges_LeavesThemTheirRoom ()
        {
            // 400 less 20 of margin, 20 of padding, 80 of Auto, 10 of splitter, and the star's 100
            AssertSizes(g_outcomes.Value.PanelUnderAHeaderRow, "Auto, 170, 10, 1*", "Auto, 750, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_SizeTheAppSet_IsLeftAlone ()
        {
            AssertSizes(g_outcomes.Value.AppSizeNeverDragged, "750, 10, 1*");
            AssertSizes(g_outcomes.Value.AppSizeSetAfterTheDrag, "600, 10, 1*", "600, 10, 1*");
            AssertSizes(g_outcomes.Value.AppSizeSetWhileShrunk, "200, 10, 1*", "200, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_DraggedWhileShrunk_RemembersTheNewSize ()
        {
            AssertSizes(g_outcomes.Value.DraggedWhileShrunk, "200, 10, 1*", "200, 10, 1*");
            AssertSizes(g_outcomes.Value.PressedWhileShrunk, "290, 10, 1*", "750, 10, 1*");
            AssertSizes(g_outcomes.Value.DraggedOutAndBackWhileShrunk, "290, 10, 1*", "750, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_ADraggedSizeOnEachSide_BothFitAndBothComeBack ()
        {
            AssertSizes(g_outcomes.Value.TwoPanels, "350, 10, 1*, 10, 130", "30, 10, 1*, 10, 50", "750, 10, 1*, 10, 130");
        }

        [TestMethod]
        public void GridSplitter_ADraggedSizeThatIsNoWholeNumber_IsStillRememberedAfterItShrinks ()
        {
            // The panel gets what the other one leaves, which has more digits than XAML keeps of a length
            string[] others = ["120.1", "120.2", "120.3", "120.4", "120.6", "120.7"];
            for (int index = 0; index < others.Length; ++index)
            {
                double other = double.Parse(others[index], CultureInfo.InvariantCulture);
                AssertSizes(
                    g_outcomes.Value.TwoPanelsOfParts[index],
                    FormattableString.Invariant($"{480 - other:0.###}, 10, 1*, 10, {other}"),
                    FormattableString.Invariant($"{380 - other:0.###}, 10, 1*, 10, {other}"),
                    FormattableString.Invariant($"750, 10, 1*, 10, {other}")
                );
            }
        }

        [TestMethod]
        public void GridSplitter_TheOtherPanelDraggedSmaller_LeavesTheRoomToTheStar ()
        {
            AssertSizes(g_outcomes.Value.TwoPanelsWithTheOtherDragged, "350, 10, 1*, 10, 80", "750, 10, 1*, 10, 80");
        }

        [TestMethod]
        public void GridSplitter_AnAutoRowGrowsAndShrinks_TakesTheRoomAndGivesItBack ()
        {
            AssertSizes(g_outcomes.Value.PanelUnderAGrowingHeader, "Auto, 150, 10, 1*", "Auto, 210, 10, 1*");
        }

        [TestMethod]
        public void GridSplitter_DraggedBetweenStars_StaysShares ()
        {
            AssertSizes(g_outcomes.Value.DraggedStarsRestored, "1.515*, 10, 0.485*");
        }

        [TestMethod]
        public void GridSplitter_WithNothingOnOneSide_TakesNoDrag ()
        {
            Assert.IsTrue(g_outcomes.Value.PixelThenStar.DidBegin, "A splitter with columns on both sides takes the drag");
            AssertNoDrag("10, 1*", g_outcomes.Value.InTheFirstColumn);
            AssertNoDrag("1*, 10", g_outcomes.Value.InTheLastColumn);
            AssertNoDrag("1*, 1*", g_outcomes.Value.OnTheFarEdgeOfTheLastColumn);
        }

        [TestMethod]
        public void GridSplitter_ColumnsTakenAwayDuringADrag_LeavesTheRestAlone ()
        {
            Assert.AreEqual("", g_outcomes.Value.ColumnsTakenAway.Failure);
            Assert.AreEqual("1*, 10", g_outcomes.Value.ColumnsTakenAway.Sizes);
        }

        // ===========[ Helper Methods ]========================================
        private static void AssertDrag (string expectedSizes, double[] expectedLengths, DragOutcome actual)
        {
            Assert.AreEqual("", actual.Failure);
            Assert.AreEqual(expectedSizes, actual.Sizes);
            CollectionAssert.AreEqual(expectedLengths, actual.Lengths.Select(length => Math.Round(length, 2)).ToArray(), $"Lengths were {string.Join(", ", actual.Lengths)}");
        }

        private static void AssertSizes (string[] actual, params string[] expected) => CollectionAssert.AreEqual(expected, actual, $"Sizes were {string.Join(" | ", actual)}");

        private static void AssertNoDrag (string expectedSizes, DragOutcome actual)
        {
            Assert.AreEqual("", actual.Failure);
            Assert.IsFalse(actual.DidBegin, "The splitter took the drag");
            Assert.AreEqual(expectedSizes, actual.Sizes);
        }

        private static Outcomes DragSplitters ()
        {
            GridLength star = new GridLength(1, GridUnitType.Star);
            GridLength splitter = new GridLength(kSplitterLength);
            GridLength hundred = new GridLength(100);

            return new Outcomes(
                PixelThenStar: Drag([hundred, splitter, star], 1, 20),
                StarThenPixel: Drag([star, splitter, hundred], 1, 20),
                PixelRowThenStar: Drag([hundred, splitter, star], 1, 20, isRows: true),
                TwoPixels: Drag([hundred, splitter, new GridLength(150), star], 1, 20),
                AutoThenStar: Drag([GridLength.Auto, splitter, star], 1, 20),
                PixelThenAuto: Drag([hundred, splitter, GridLength.Auto, star], 1, 20),
                AutoNotMoved: Drag([GridLength.Auto, splitter, star], 1, 0),
                Stars: Drag([star, splitter, star], 1, 39),
                StarsPastTheMinimum: Drag([star, splitter, star], 1, -1000),
                PixelPastTheMinimum: Drag([hundred, splitter, star], 1, -1000),
                StarPastTheMinimum: Drag([hundred, splitter, star], 1, 1000),
                PastAColumnsMaximum: Drag([hundred, splitter, new GridLength(150), star], 1, 1000, beforePress: grid => LimitColumn(grid, 0, 50, 180)),
                PastAColumnsMinimum: Drag([hundred, splitter, new GridLength(150), star], 1, -1000, beforePress: grid => LimitColumn(grid, 0, 50, 180)),
                PastTheFarColumnsMinimum: Drag([hundred, splitter, new GridLength(150), star], 1, 1000, beforePress: grid => LimitColumn(grid, 2, 120, 160)),
                PastTheFarColumnsMaximum: Drag([hundred, splitter, new GridLength(150), star], 1, -1000, beforePress: grid => LimitColumn(grid, 2, 120, 160)),
                OutAndBack: Drag([GridLength.Auto, splitter, star], 1, 0, firstDelta: 20),
                PixelBesideTwoStars: Drag([hundred, splitter, star, star], 1, 20),
                PixelBesideTwoStarsPastTheMinimum: Drag([hundred, splitter, star, star], 1, 1000),
                PixelBetweenTwoStars: Drag([star, splitter, hundred, splitter, star], 1, 20),
                ClosedBesideAStarAtItsMaximum: Drag([hundred, splitter, star], 1, -1000, beforePress: grid => LimitColumn(grid, 2, 0, 200)),
                OpenedBesideAStarAtItsMaximum: Drag([hundred, splitter, star], 1, 1000, beforePress: grid => LimitColumn(grid, 2, 0, 200)),
                StarHeldAtItsMinimum: Drag([star, splitter, star, star], 1, 20, beforePress: grid => LimitColumn(grid, 0, 200, 1000)),
                StarHeldAtItsMinimumPastTheMinimum: Drag([star, splitter, star, star], 1, 1000, beforePress: grid => LimitColumn(grid, 0, 200, 1000)),
                PixelBesideStarsAtTheirMaximum: Drag([hundred, splitter, star, star], 1, 1000, beforePress: LimitTheStars),
                PixelClosedBesideStarsAtTheirMaximum: Drag([hundred, splitter, star, star], 1, -1000, beforePress: LimitTheStars),
                OnlyTwoStarsWithOneAtItsMinimum: Drag([star, splitter, new GridLength(3, GridUnitType.Star)], 1, 20, beforePress: grid => LimitColumn(grid, 0, 250, 1000)),
                OnlyTwoStarsWithOneAtItsMaximum: Drag([new GridLength(3, GridUnitType.Star), splitter, star], 1, -20, beforePress: grid => LimitColumn(grid, 0, 0, 200)),
                OnlyTwoStarsOutAndBack: Drag([new GridLength(3, GridUnitType.Star), splitter, star], 1, 0, firstDelta: -20, beforePress: grid => LimitColumn(grid, 0, 0, 200)),
                PixelBesideUnevenStarsAtTheirMaximum: Drag([hundred, splitter, new GridLength(9, GridUnitType.Star), star], 1, 1000, beforePress: LimitTheStars),
                DraggedAgainWithEveryStarAtALimit: Drag([hundred, splitter, star, star, star], 1, 1000, secondDragDelta: -40, beforePress: grid =>
                {
                    LimitColumn(grid, 2, 50, 1000);
                    LimitColumn(grid, 3, 0, 60);
                    LimitColumn(grid, 4, 0, 80);
                }),
                OnlyTwoStarsAtTheirMaximum: Drag([star, splitter, star], 1, 5, beforePress: grid =>
                {
                    // Layout rounds this down, which leaves each star a little room and the rest of the grid unused
                    LimitColumn(grid, 0, 0, 100.4);
                    LimitColumn(grid, 2, 0, 100.4);
                }),
                OnlyTwoStarsWithOneClosed: Drag([new GridLength(0, GridUnitType.Star), splitter, new GridLength(2, GridUnitType.Star)], 1, 20, beforePress: grid => LimitColumn(grid, 2, 0, 300)),
                OpenedAfterEveryStarClosed: Drag([hundred, splitter, star, star], 1, 1000, secondDragDelta: -50, minPanelSize: 0, beforePress: grid => LimitColumn(grid, 3, 0, 0)),
                AnotherStarSetDuringADrag: Drag([hundred, splitter, star, star], 1, 20, beforeMove: grid => grid.ColumnDefinitions[3].Width = new GridLength(0, GridUnitType.Star)),
                AnotherStarSqueezedToASliver: Drag([new GridLength(3, GridUnitType.Star), splitter, new GridLength(50), star, star], 1, 10, beforePress: grid => LimitColumn(grid, 4, 280, 1000)),
                StarsSqueezedToNothing: Drag([new GridLength(390), splitter, star, star], 1, -100),
                StarWithNoValue: Drag([hundred, splitter, new GridLength(0, GridUnitType.Star), star], 1, -50, beforePress: grid => LimitColumn(grid, 3, 0, 0)),
                DraggedTwiceWithAHiddenStar: Drag([star, splitter, star, star], 1, 20, secondDragDelta: 20, beforePress: grid => LimitColumn(grid, 3, 0, 0)),
                PixelBesideASmallStar: Drag([new GridLength(300), splitter, new GridLength(5, GridUnitType.Star), star], 1, -100),
                StarWithNoValueOutAndBack: Drag([hundred, splitter, new GridLength(0, GridUnitType.Star), star], 1, 0, firstDelta: -50, beforePress: grid => LimitColumn(grid, 3, 0, 0)),
                InTheFirstColumn: Drag([splitter, star], 0, 20),
                InTheLastColumn: Drag([star, splitter], 1, 20),
                OnTheFarEdgeOfTheLastColumn: Drag([star, star], 1, 20, alignment: HorizontalAlignment.Right),
                ShrunkNotMoved: DragAfterShrinking(0),
                ShrunkThenDragged: DragAfterShrinking(20),
                ShrunkThenDraggedRows: DragAfterShrinking(20, isRows: true),
                ShrunkThenDraggedPastTheMinimum: DragAfterShrinking(1000),
                ShrunkWithAMarginAndPaddingThenDragged: DragAfterShrinking(20, edge: 10),
                ShrunkThenDraggedTowardTheStar: DragAfterShrinking(-20),
                ShrunkThenDraggedOutAndBack: DragAfterShrinking(0, firstDelta: 20),
                PanelBeforeRestored: DragThenResize(grid => grid.Window(400)),
                PanelAfterRestored: DragThenResize(new WindowGridSetup { IsPanelAfter = true }, grid => grid.Window(400)),
                PanelRowRestored: DragThenResize(new WindowGridSetup { IsRows = true }, grid => grid.Window(400)),
                PanelNarrowedTwice: DragThenResize(grid => grid.Window(400), grid => grid.Window(300)),
                PanelMaximizedAgain: DragThenResize(grid => grid.Window(400), grid => grid.Window(700), grid => grid.Window(1000), grid => grid.Window(1200)),
                PanelAfterMaximizedAgain: DragThenResize(new WindowGridSetup { IsPanelAfter = true }, grid => grid.Window(400), grid => grid.Window(1000)),
                PanelStillFits: DragThenResize(grid => grid.Window(900)),
                PanelWithNoRoom: DragThenResize(grid => grid.Window(100), grid => grid.Window(1000)),
                PanelWithNoRoomForItsOwnMinimum: DragThenResize(new WindowGridSetup { PanelMinimum = 120 }, grid => grid.Window(100)),
                PanelBesideAStarWithNoMinimum: DragThenResize(new WindowGridSetup { StarMinimum = 0 }, grid => grid.Window(400)),
                PanelUnderAHeaderRow: DragThenResize(new WindowGridSetup { IsRows = true, HasHeader = true, Edge = 10, MaximizedLength = 1200 }, grid => grid.Window(400), grid => grid.Window(1200)),
                AppSizeNeverDragged: DragThenResize(new WindowGridSetup { IsDragged = false }, grid => grid.Window(400)),
                AppSizeSetAfterTheDrag: DragThenResize(grid => grid.SetPanel(600), grid => grid.Window(400)),
                AppSizeSetWhileShrunk: DragThenResize(grid => { grid.Window(400); grid.SetPanel(200); }, grid => grid.Window(1000)),
                DraggedWhileShrunk: DragThenResize(grid => { grid.Window(400); grid.DragBy(-90); }, grid => grid.Window(1000)),
                PressedWhileShrunk: DragThenResize(grid => { grid.Window(400); grid.DragBy(0); }, grid => grid.Window(1000)),
                DraggedOutAndBackWhileShrunk: DragThenResize(grid => { grid.Window(400); grid.DragBy(-90, 0); }, grid => grid.Window(1000)),
                TwoPanels: DragThenResize(new WindowGridSetup { HasSecondPanel = true }, grid => { grid.DragOtherBy(-30); grid.Window(600); }, grid => grid.Window(200), grid => grid.Window(1000)),
                TwoPanelsOfParts: new[] { -20.1, -20.2, -20.3, -20.4, -20.6, -20.7 }.Select(delta => DragThenResize(
                    new WindowGridSetup { HasSecondPanel = true },
                    grid => { grid.DragOtherBy(delta); grid.Window(600); },
                    grid => grid.Window(500),
                    grid => grid.Window(1100)
                )).ToArray(),
                TwoPanelsWithTheOtherDragged: DragThenResize(new WindowGridSetup { HasSecondPanel = true }, grid => { grid.DragOtherBy(-30); grid.Window(600); grid.DragOtherBy(50); }, grid => grid.Window(1000)),
                PanelUnderAGrowingHeader: DragThenResize(new WindowGridSetup { IsRows = true, HasHeader = true, MaximizedLength = 1200 }, grid => { grid.Window(400); grid.SetHeader(140); }, grid => grid.SetHeader(kAutoLength)),
                DraggedStarsRestored: DragThenResize(new WindowGridSetup { IsBetweenStars = true }, grid => grid.Window(400)),
                ColumnsTakenAway: Drag([star, splitter, star], 1, 20, beforeMove: grid => grid.ColumnDefinitions.RemoveAt(2))
            );
        }

        private static void LimitTheStars (Grid grid)
        {
            LimitColumn(grid, 2, 0, 100);
            LimitColumn(grid, 3, 0, 100);
        }

        private static void LimitColumn (Grid grid, int index, double minimum, double maximum)
        {
            grid.ColumnDefinitions[index].MinWidth = minimum;
            grid.ColumnDefinitions[index].MaxWidth = maximum;
        }

        /// <summary>
        /// Lays out a grid with these sizes, an <see cref="kAutoLength"/> element in every Auto one, and drags the splitter at
        /// <paramref name="splitterIndex"/> until it is <paramref name="delta"/> from its start, by way of
        /// <paramref name="firstDelta"/> when there is one, and then again by <paramref name="secondDragDelta"/>
        /// </summary>
        private static DragOutcome Drag (GridLength[] sizes, int splitterIndex, double delta, bool isRows = false, HorizontalAlignment alignment = HorizontalAlignment.Stretch, double? firstDelta = null, double? secondDragDelta = null, double minPanelSize = 30, Action<Grid> beforePress = null, Action<Grid> beforeMove = null)
        {
            var grid = new Grid { Width = kGridLength, Height = kGridLength };
            for (int index = 0; index < sizes.Length; ++index)
            {
                if (isRows)
                {
                    grid.RowDefinitions.Add(new RowDefinition { Height = sizes[index] });
                }
                else
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = sizes[index] });
                }

                if (sizes[index].IsAuto)
                {
                    var content = new Border { Width = kAutoLength, Height = kAutoLength };
                    Grid.SetColumn(content, isRows ? 0 : index);
                    Grid.SetRow(content, isRows ? index : 0);
                    grid.Children.Add(content);
                }
            }

            var splitter = new GridSplitter { HorizontalAlignment = alignment, MinPanelSize = minPanelSize };
            Grid.SetColumn(splitter, isRows ? 0 : splitterIndex);
            Grid.SetRow(splitter, isRows ? splitterIndex : 0);
            grid.Children.Add(splitter);
            beforePress?.Invoke(grid);
            LayOut(grid);

            // Off the visual tree the splitter can't find its own parent, so it's told
            splitter.DetectAndApply(grid, isRows ? eGridSplitterOrientation.Rows : eGridSplitterOrientation.Columns);

            bool didBegin = false;
            string failure = "";
            try
            {
                didBegin = splitter.TryBeginResize(new Point(200, 200));
                if (didBegin)
                {
                    beforeMove?.Invoke(grid);
                    if (firstDelta != null)
                    {
                        splitter.ContinueResize(new Point(200 + firstDelta.Value, 200 + firstDelta.Value));
                        LayOut(grid);
                    }

                    splitter.ContinueResize(new Point(200 + delta, 200 + delta));
                    if (secondDragDelta != null)
                    {
                        LayOut(grid);
                        splitter.TryBeginResize(new Point(200, 200));
                        splitter.ContinueResize(new Point(200 + secondDragDelta.Value, 200 + secondDragDelta.Value));
                    }
                }
            }
            catch (Exception e)
            {
                failure = e.GetType().Name;
            }

            LayOut(grid);
            return ReadOutcome(grid, isRows, didBegin, failure);
        }

        /// <summary>
        /// A star of at least 100 beside a pixel size the app set, in a grid that fills its window: dragged by
        /// <paramref name="delta"/> once the window is restored to less than the pixel size
        /// </summary>
        private static DragOutcome DragAfterShrinking (double delta, bool isRows = false, double? firstDelta = null, double edge = 0)
        {
            const double kMaximizedLength = 1000.0;
            const double kStarMinimum = 100.0;
            GridLength[] sizes = [new GridLength(1, GridUnitType.Star), new GridLength(kSplitterLength), new GridLength(750)];

            // 1. Lay it out maximized, then restored
            var grid = new Grid { Margin = new Thickness(edge), Padding = new Thickness(edge) };
            foreach (GridLength size in sizes)
            {
                double minimum = size.IsStar ? kStarMinimum : 0.0;
                if (isRows)
                {
                    grid.RowDefinitions.Add(new RowDefinition { Height = size, MinHeight = minimum });
                }
                else
                {
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = size, MinWidth = minimum });
                }
            }

            var splitter = new GridSplitter();
            Grid.SetColumn(splitter, isRows ? 0 : 1);
            Grid.SetRow(splitter, isRows ? 1 : 0);
            grid.Children.Add(splitter);
            LayOut(grid, kMaximizedLength);
            splitter.DetectAndApply(grid, isRows ? eGridSplitterOrientation.Rows : eGridSplitterOrientation.Columns);

            LayOut(grid);

            // 2. Drag
            bool didBegin = splitter.TryBeginResize(new Point(200, 200));
            if (firstDelta != null)
            {
                splitter.ContinueResize(new Point(200 + firstDelta.Value, 200 + firstDelta.Value));
                LayOut(grid);
            }

            splitter.ContinueResize(new Point(200 + delta, 200 + delta));
            LayOut(grid);
            return ReadOutcome(grid, isRows, didBegin, failure: "");
        }

        /// <summary>
        /// A panel of 250 beside a star, in a grid that fills a maximized window, dragged to 750: its sizes after each of
        /// <paramref name="steps"/>, which resize the window and so on
        /// </summary>
        private static string[] DragThenResize (params Action<WindowGrid>[] steps) => DragThenResize(new WindowGridSetup(), steps);

        private static string[] DragThenResize (WindowGridSetup setup, params Action<WindowGrid>[] steps)
        {
            var grid = new WindowGrid(setup);
            if (setup.IsDragged)
            {
                grid.DragBy(setup.IsPanelAfter ? -500 : setup.IsBetweenStars ? 255 : 500);
            }
            else
            {
                grid.SetPanel(750);
            }

            return steps.Select(step =>
            {
                step(grid);
                return grid.Sizes;
            }).ToArray();
        }

        private static DragOutcome ReadOutcome (Grid grid, bool isRows, bool didBegin, string failure)
        {
            return isRows
                ? new DragOutcome(didBegin, failure, string.Join(", ", grid.RowDefinitions.Select(row => Describe(row.Height))), grid.RowDefinitions.Select(row => row.ActualHeight).ToArray())
                : new DragOutcome(didBegin, failure, string.Join(", ", grid.ColumnDefinitions.Select(column => Describe(column.Width))), grid.ColumnDefinitions.Select(column => column.ActualWidth).ToArray());
        }

        private static void LayOut (Grid grid, double length = kGridLength)
        {
            grid.InvalidateMeasure();
            grid.Measure(new Size(length, length));
            grid.Arrange(new Rect(0, 0, length, length));
        }

        private static string Describe (GridLength size)
        {
            string value = FormattableString.Invariant($"{Math.Round(size.Value, 3)}");
            return size.IsAuto ? "Auto" : size.IsStar ? value + "*" : value;
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record WindowGridSetup
        {
            public bool IsPanelAfter { get; init; }
            public bool IsRows { get; init; }
            public bool IsDragged { get; init; } = true;
            public bool IsBetweenStars { get; init; }
            public bool HasHeader { get; init; }

            /// <summary>Another splitter and a panel of 100, on the far side of the star</summary>
            public bool HasSecondPanel { get; init; }
            public double Edge { get; init; }
            public double PanelMinimum { get; init; }
            public double StarMinimum { get; init; } = 100;
            public double MaximizedLength { get; init; } = 1000;
        }

        /// <summary>A grid with a splitter in it that fills a window, maximized to start with</summary>
        private sealed class WindowGrid
        {
            private readonly Grid m_grid;
            private readonly GridSplitter m_splitter;
            private readonly GridSplitter m_otherSplitter;
            private readonly Border m_header;
            private readonly bool m_isRows;
            private readonly int m_panelIndex;
            private double m_windowLength;

            public WindowGrid (WindowGridSetup setup)
            {
                m_isRows = setup.IsRows;
                m_windowLength = setup.MaximizedLength;
                m_grid = new Grid { Margin = new Thickness(setup.Edge), Padding = new Thickness(setup.Edge) };
                if (setup.HasHeader)
                {
                    this.AddDefinition(GridLength.Auto, 0);
                    m_header = new Border { Width = kAutoLength, Height = kAutoLength };
                    m_grid.Children.Add(m_header);
                }

                int first = this.DefinitionCount;
                GridLength star = new GridLength(1, GridUnitType.Star);
                GridLength panel = setup.IsBetweenStars ? star : new GridLength(250);
                this.AddDefinition(setup.IsPanelAfter ? star : panel, setup.IsPanelAfter ? setup.StarMinimum : setup.PanelMinimum);
                this.AddDefinition(new GridLength(kSplitterLength), 0);
                this.AddDefinition(setup.IsPanelAfter ? panel : star, setup.IsPanelAfter ? setup.PanelMinimum : setup.StarMinimum);
                m_panelIndex = setup.IsPanelAfter ? first + 2 : first;

                m_splitter = this.AddSplitter(first + 1);
                if (setup.HasSecondPanel)
                {
                    this.AddDefinition(new GridLength(kSplitterLength), 0);
                    this.AddDefinition(new GridLength(100), 0);
                    m_otherSplitter = this.AddSplitter(first + 3);
                }

                this.Window(m_windowLength);
            }

            public string Sizes => string.Join(", ", m_isRows ? m_grid.RowDefinitions.Select(row => Describe(row.Height)) : m_grid.ColumnDefinitions.Select(column => Describe(column.Width)));
            private int DefinitionCount => m_isRows ? m_grid.RowDefinitions.Count : m_grid.ColumnDefinitions.Count;

            public void Window (double length)
            {
                m_windowLength = length;
                LayOut(m_grid, length);

                // No layout events come off the visual tree, so the splitters are told of each layout. In a window each change
                //  brings another layout, and it has to end.
                string before;
                int layouts = 0;
                do
                {
                    before = this.Sizes;
                    m_splitter.FitDraggedSize();
                    m_otherSplitter?.FitDraggedSize();
                    LayOut(m_grid, length);
                }
                while (this.Sizes != before && ++layouts < 20);
                if (this.Sizes != before)
                {
                    throw new InvalidOperationException($"The layout never settled at {length}: {before}, then {this.Sizes}");
                }
            }

            public void SetHeader (double length)
            {
                m_header.Height = length;
                this.Window(m_windowLength);
            }

            public void SetPanel (double length)
            {
                if (m_isRows)
                {
                    m_grid.RowDefinitions[m_panelIndex].Height = new GridLength(length);
                }
                else
                {
                    m_grid.ColumnDefinitions[m_panelIndex].Width = new GridLength(length);
                }

                this.Window(m_windowLength);
            }

            public void DragBy (params double[] deltas) => this.Drag(m_splitter, deltas);
            public void DragOtherBy (params double[] deltas) => this.Drag(m_otherSplitter, deltas);

            private GridSplitter AddSplitter (int index)
            {
                var splitter = new GridSplitter();
                Grid.SetColumn(splitter, m_isRows ? 0 : index);
                Grid.SetRow(splitter, m_isRows ? index : 0);
                m_grid.Children.Add(splitter);
                splitter.DetectAndApply(m_grid, m_isRows ? eGridSplitterOrientation.Rows : eGridSplitterOrientation.Columns);
                return splitter;
            }

            private void Drag (GridSplitter splitter, double[] deltas)
            {
                splitter.TryBeginResize(new Point(0, 0));
                foreach (double delta in deltas)
                {
                    splitter.ContinueResize(new Point(delta, delta));
                    this.Window(m_windowLength);
                }

                splitter.EndResize();
                this.Window(m_windowLength);
            }

            private void AddDefinition (GridLength length, double minimum)
            {
                if (m_isRows)
                {
                    m_grid.RowDefinitions.Add(new RowDefinition { Height = length, MinHeight = minimum });
                }
                else
                {
                    m_grid.ColumnDefinitions.Add(new ColumnDefinition { Width = length, MinWidth = minimum });
                }
            }
        }

        private sealed record DragOutcome (bool DidBegin, string Failure, string Sizes, double[] Lengths);

        private sealed record Outcomes (
            DragOutcome PixelThenStar,
            DragOutcome StarThenPixel,
            DragOutcome PixelRowThenStar,
            DragOutcome TwoPixels,
            DragOutcome AutoThenStar,
            DragOutcome PixelThenAuto,
            DragOutcome AutoNotMoved,
            DragOutcome Stars,
            DragOutcome StarsPastTheMinimum,
            DragOutcome PixelPastTheMinimum,
            DragOutcome StarPastTheMinimum,
            DragOutcome PastAColumnsMaximum,
            DragOutcome PastAColumnsMinimum,
            DragOutcome PastTheFarColumnsMinimum,
            DragOutcome PastTheFarColumnsMaximum,
            DragOutcome OutAndBack,
            DragOutcome PixelBesideTwoStars,
            DragOutcome PixelBesideTwoStarsPastTheMinimum,
            DragOutcome PixelBetweenTwoStars,
            DragOutcome ClosedBesideAStarAtItsMaximum,
            DragOutcome OpenedBesideAStarAtItsMaximum,
            DragOutcome StarHeldAtItsMinimum,
            DragOutcome StarHeldAtItsMinimumPastTheMinimum,
            DragOutcome PixelBesideStarsAtTheirMaximum,
            DragOutcome PixelClosedBesideStarsAtTheirMaximum,
            DragOutcome OnlyTwoStarsWithOneAtItsMinimum,
            DragOutcome OnlyTwoStarsWithOneAtItsMaximum,
            DragOutcome OnlyTwoStarsOutAndBack,
            DragOutcome PixelBesideUnevenStarsAtTheirMaximum,
            DragOutcome DraggedAgainWithEveryStarAtALimit,
            DragOutcome OnlyTwoStarsAtTheirMaximum,
            DragOutcome OnlyTwoStarsWithOneClosed,
            DragOutcome OpenedAfterEveryStarClosed,
            DragOutcome AnotherStarSetDuringADrag,
            DragOutcome AnotherStarSqueezedToASliver,
            DragOutcome StarsSqueezedToNothing,
            DragOutcome StarWithNoValue,
            DragOutcome DraggedTwiceWithAHiddenStar,
            DragOutcome PixelBesideASmallStar,
            DragOutcome StarWithNoValueOutAndBack,
            DragOutcome InTheFirstColumn,
            DragOutcome InTheLastColumn,
            DragOutcome OnTheFarEdgeOfTheLastColumn,
            DragOutcome ShrunkNotMoved,
            DragOutcome ShrunkThenDragged,
            DragOutcome ShrunkThenDraggedRows,
            DragOutcome ShrunkThenDraggedPastTheMinimum,
            DragOutcome ShrunkWithAMarginAndPaddingThenDragged,
            DragOutcome ShrunkThenDraggedTowardTheStar,
            DragOutcome ShrunkThenDraggedOutAndBack,
            string[] PanelBeforeRestored,
            string[] PanelAfterRestored,
            string[] PanelRowRestored,
            string[] PanelNarrowedTwice,
            string[] PanelMaximizedAgain,
            string[] PanelAfterMaximizedAgain,
            string[] PanelStillFits,
            string[] PanelWithNoRoom,
            string[] PanelWithNoRoomForItsOwnMinimum,
            string[] PanelBesideAStarWithNoMinimum,
            string[] PanelUnderAHeaderRow,
            string[] AppSizeNeverDragged,
            string[] AppSizeSetAfterTheDrag,
            string[] AppSizeSetWhileShrunk,
            string[] DraggedWhileShrunk,
            string[] PressedWhileShrunk,
            string[] DraggedOutAndBackWhileShrunk,
            string[] TwoPanels,
            string[][] TwoPanelsOfParts,
            string[] TwoPanelsWithTheOtherDragged,
            string[] PanelUnderAGrowingHeader,
            string[] DraggedStarsRestored,
            DragOutcome ColumnsTakenAway
        );
    }
}
