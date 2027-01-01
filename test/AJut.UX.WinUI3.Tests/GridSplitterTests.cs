namespace AJut.UX.WinUI3.Tests
{
    using System;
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
            // The pixel size is dragged to 750 in a window of 1000, which is then restored to 400. The star is held at its
            //  minimum, and the pixel size runs 460 past the end of the grid.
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
            // So that the window maximized again shows the panel at the size it was dragged to
            AssertDrag("1*, 10, 750", new[] { 100.0, 10.0, 750.0 }, g_outcomes.Value.ShrunkThenDraggedTowardTheStar);
            AssertDrag("1*, 10, 750", new[] { 100.0, 10.0, 750.0 }, g_outcomes.Value.ShrunkThenDraggedOutAndBack);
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
        /// A star of at least 100 beside a pixel size, in a grid that fills its window: dragged while the window is maximized,
        /// and by <paramref name="delta"/> once it is restored
        /// </summary>
        private static DragOutcome DragAfterShrinking (double delta, bool isRows = false, double? firstDelta = null, double edge = 0)
        {
            const double kMaximizedLength = 1000.0;
            const double kStarMinimum = 100.0;
            GridLength[] sizes = [new GridLength(1, GridUnitType.Star), new GridLength(kSplitterLength), new GridLength(250)];

            // 1. Lay it out maximized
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

            // 2. Drag the pixel size up to 750, then restore
            splitter.TryBeginResize(new Point(500, 500));
            splitter.ContinueResize(new Point(0, 0));
            LayOut(grid, kMaximizedLength);
            LayOut(grid);

            // 3. Drag again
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
            DragOutcome ColumnsTakenAway
        );
    }
}
