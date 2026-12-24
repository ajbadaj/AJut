namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using ButtonPadding = AJut.UX.Controls.AJutButton.ButtonPadding;

    /// <summary>AutoGrid on GTK: where its children go, the least they can be given, and its resizers under a real pointer</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AutoGridTests
    {
        private const int kWidth = 600;
        private const int kHeight = 200;

        private ErrorLog m_errors;
        private TestWindow m_window;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ThemedColors.UnloadTheme();
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Cells ]===================================
        [TestMethod]
        public void Children_FillTheirCells_InsideTheBorderAndPadding ()
        {
            Gtk.Widget[] tiles = MakeTiles(6);
            this.Show(tiles, g =>
            {
                g.FixedColumnCount = 3;
                g.BorderThickness = new ButtonPadding(2, 4, 6, 8);
                g.Padding = new ButtonPadding(8, 6, 14, 12);
            });

            // 570 by 170 inside, in three columns and two rows
            AssertBounds(tiles[0], 10, 10, 190, 85);
            AssertBounds(tiles[2], 390, 10, 190, 85);
            AssertBounds(tiles[4], 200, 95, 190, 85);
        }

        [TestMethod]
        public void RightToLeft_ColumnZeroIsOnTheRight ()
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            this.Show(tiles, g => g.SetDirection(Gtk.TextDirection.Rtl));
            AssertBounds(tiles[0], 400, 0, 200, kHeight);
            AssertBounds(tiles[2], 0, 0, 200, kHeight);
        }

        [TestMethod]
        public void BothCountsFixed_ChildPastTheLastCell_IsNotShown_UntilThereIsACell ()
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            AutoGrid grid = this.Show(tiles, g =>
            {
                g.FixedColumnCount = 2;
                g.FixedRowCount = 1;
            });
            Assert.IsFalse(GtkTestThread.Run(tiles[2].GetMapped));
            Assert.IsFalse(GtkTestThread.Run(() => grid.GetIsInRange(tiles[2])));

            GtkTestThread.Run(() => grid.FixedRowCount = 2);
            GtkTestThread.WaitUntil(tiles[2].GetMapped, "the third tile has a cell");
            Assert.IsTrue(GtkTestThread.Run(() => grid.GetIsInRange(tiles[2])));
            AssertBounds(tiles[2], 0, 100, 300, 100);
        }

        [TestMethod]
        public void Child_Hidden_KeepsItsCell_AndOneTakenOut_LetsTheRestMoveUp ()
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            AutoGrid grid = this.Show(tiles);
            GtkTestThread.Run(() => tiles[0].SetVisible(false));
            GtkTestThread.WaitUntil(() => !tiles[0].GetMapped(), "the first tile is hidden");
            AssertBounds(tiles[1], 200, 0, 200, kHeight);

            GtkTestThread.Run(() => grid.Remove(tiles[0]));
            AssertBounds(tiles[1], 0, 0, 300, kHeight);
        }

        [TestMethod]
        public void Size_IsEachColumnsWidestAndEachRowsTallest () => GtkTestThread.Run(() =>
        {
            AutoGrid grid = AutoGrid.New();
            grid.FixedColumnCount = 2;
            foreach ((int width, int height) in new[] { (30, 10), (100, 25), (60, 40), (5, 5) })
            {
                Gtk.Widget tile = Gtk.Label.New(null);
                tile.SetSizeRequest(width, height);
                grid.Append(tile);
            }

            grid.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out int natural, out _, out _);
            Assert.AreEqual(160, minimum);
            Assert.AreEqual(160, natural);
            grid.Measure(Gtk.Orientation.Vertical, -1, out minimum, out _, out _, out _);
            Assert.AreEqual(65, minimum);
        });

        [TestMethod]
        public void Child_ThatNeedsMoreThanItsShare_GetsWhatItNeeds ()
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            this.Show(tiles, g => tiles[1].SetSizeRequest(400, -1));
            AssertBounds(tiles[0], 0, 0, 100, kHeight);
            AssertBounds(tiles[1], 100, 0, 400, kHeight);
            AssertBounds(tiles[2], 500, 0, 100, kHeight);
        }

        [TestMethod]
        public void Text_InANarrowColumn_MakesItsRowTaller () => GtkTestThread.Run(() =>
        {
            AutoGrid grid = AutoGrid.New();
            Gtk.Label text = Gtk.Label.New(String.Join(' ', Enumerable.Repeat("Several words", 12)));
            text.SetWrap(true);
            grid.Append(text);
            grid.Append(Gtk.Label.New("Short"));

            grid.Measure(Gtk.Orientation.Vertical, 1600, out _, out int wide, out _, out _);
            grid.Measure(Gtk.Orientation.Vertical, 300, out _, out int narrow, out _, out _);
            Assert.IsTrue(narrow > wide, $"{narrow} tall when narrow, {wide} when wide");
        });

        // ===========[ Shares ]===================================
        [TestMethod]
        public void TargetShares_SetTheOneTrack_AndTheRestShareTheOthers ()
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            AutoGrid grid = this.Show(tiles);
            GtkTestThread.Run(() => grid.SetTargetSizePercentageFor(-1, 0, -1, 0.5));
            AssertBounds(tiles[0], 0, 0, 300, kHeight);
            AssertBounds(tiles[1], 300, 0, 150, kHeight);

            GtkTestThread.Run(() => grid.SetTargetFixedSizeFor(-1, 0, 200, -1));
            AssertBounds(tiles[0], 0, 0, 200, kHeight);
            Assert.AreEqual(1.0, GtkTestThread.Run(() => grid.ColumnShares.Sum()), 0.0001);
        }

        // ===========[ Resizers ]===================================
        [TestMethod]
        [DataRow(false, false, DisplayName = "A column resizer, unthemed")]
        [DataRow(true, false, DisplayName = "A column resizer, themed")]
        [DataRow(false, true, DisplayName = "A column resizer, right to left")]
        public void ColumnResizer_Dragged_TradesWidthWithTheNext (bool isThemed, bool isRightToLeft)
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            AutoGrid grid = this.Show(tiles, g =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                g.AddColumnResizers = true;
                g.SetDirection(isRightToLeft ? Gtk.TextDirection.Rtl : Gtk.TextDirection.Ltr);
            });

            Drag(grid, isRightToLeft ? 401 : 199, 100, isRightToLeft ? 351 : 249, 100);
            GtkTestThread.WaitUntil(() => tiles[0].GetWidth() == 250, "the first column grew by as much as the resizer was dragged");
            Assert.AreEqual(150, GtkTestThread.Run(tiles[1].GetWidth));
            Assert.AreEqual(200, GtkTestThread.Run(tiles[2].GetWidth), "The column that isn't beside the resizer stayed as it was");
        }

        [TestMethod]
        public void RowResizer_DraggedPastTheLeastARowCanBe_StopsThere_AndComesBack ()
        {
            const int kLeast = 40;
            Gtk.Widget[] tiles = MakeTiles(2);
            AutoGrid grid = this.Show(tiles, g =>
            {
                g.FixedColumnCount = 1;
                g.AddRowResizers = true;
                tiles[1].SetSizeRequest(-1, kLeast);
            });

            MoveTo(grid, 300, 99);
            HiddenPointer.Press();
            MoveTo(grid, 300, 195);
            GtkTestThread.WaitUntil(() => tiles[1].GetHeight() == kLeast, "the second row is as small as what is in it");
            MoveTo(grid, 300, 119);
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => tiles[0].GetHeight() == 120, "the resizer is back under the pointer");
        }

        [TestMethod]
        public void Drag_BesideAColumnHeldAtItsLeast_LeavesTheOtherColumnsAlone ()
        {
            Gtk.Widget[] tiles = MakeTiles(3);
            AutoGrid grid = this.Show(tiles, g =>
            {
                g.AddColumnResizers = true;
                tiles[2].SetSizeRequest(400, -1);
            });
            AssertBounds(tiles[1], 100, 0, 100, kHeight);

            Drag(grid, 99, 100, 139, 100);
            GtkTestThread.WaitUntil(() => tiles[0].GetWidth() == 140, "the first column grew");
            AssertBounds(tiles[1], 140, 0, 60, kHeight);
            AssertBounds(tiles[2], 200, 0, 400, kHeight);
        }

        [TestMethod]
        public void Buttons_InACellWithResizersOverIt_StillTakeTheirClicks_AndADisabledGridDoesNotDrag ()
        {
            int clicks = 0;
            Gtk.Widget[] tiles = GtkTestThread.Run(() =>
            {
                AJutButton button = AJutButton.New();
                button.Clicked += (sender, e) => ++clicks;
                return new Gtk.Widget[] { button, Gtk.Label.New(null) };
            });
            AutoGrid grid = this.Show(tiles, g =>
            {
                g.AddColumnResizers = true;
                g.Enabled = false;
            });

            Drag(grid, 299, 100, 400, 100);
            HiddenPointer.Click(tiles[0]);
            GtkTestThread.WaitUntil(() => clicks == 1, "the button under the resizers' widget was clicked");
            Assert.AreEqual(300, GtkTestThread.Run(tiles[0].GetWidth));
        }

        // ===========[ Drawing, and letting go ]===================================
        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Border_IsDrawnInItsKey_AndNullDrawsNone (bool isThemed)
        {
            AutoGrid grid = this.Show(MakeTiles(1), g =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                g.BorderThickness = new ButtonPadding(1, 1, 1, 1);
            });
            GtkTestThread.WaitUntil(() => _HasBorder(), "the border was drawn");
            GtkTestThread.Run(() => grid.BorderColorKey = null);
            GtkTestThread.WaitUntil(() => !_HasBorder(), "the border went");

            bool _HasBorder () => DrawnNodes.Read(grid).Contains(DrawnNodes.ColorText(ThemedColors.Get(ThemedColorKeys.AutoGrid_Border)), StringComparison.Ordinal);
        }

        [TestMethod]
        public void AutoGrid_OutOfItsWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(
                () =>
                {
                    AutoGrid grid = AutoGrid.New();
                    grid.SetSizeRequest(kWidth, kHeight);
                    grid.AddColumnResizers = true;
                    grid.Append(AJutButton.New());
                    grid.Append(AJutButton.New());
                    return grid;
                },
                grid => Drag(grid, 299, 100, 350, 100)
            );
        }

        // ===========[ Helper Methods ]===================================
        private AutoGrid Show (Gtk.Widget[] children, Action<AutoGrid> style = null) => GtkTestThread.Run(() =>
        {
            AutoGrid grid = AutoGrid.New();
            grid.SetSizeRequest(kWidth, kHeight);
            foreach (Gtk.Widget child in children)
            {
                grid.Append(child);
            }

            style?.Invoke(grid);
            CollectionAssert.AreEqual(children, grid.GridChildren);
            m_window = new TestWindow(grid);
            return grid;
        });

        private static Gtk.Widget[] MakeTiles (int count) => GtkTestThread.Run(() => Enumerable.Range(0, count).Select(_ => (Gtk.Widget)Gtk.Label.New(null)).ToArray());

        private static void AssertBounds (Gtk.Widget child, int x, int y, int width, int height)
        {
            GtkTestThread.WaitUntil(
                () => child.GetMapped()
                    && child.ComputeBounds(child.GetParent(), out Graphene.Rect bounds)
                    && (bounds.GetX() == x)
                    && (bounds.GetY() == y)
                    && (bounds.GetWidth() == width)
                    && (bounds.GetHeight() == height),
                $"the child is at {x}, {y} and is {width} by {height}"
            );
        }

        private static void Drag (AutoGrid grid, int fromX, int fromY, int toX, int toY)
        {
            MoveTo(grid, fromX, fromY);
            HiddenPointer.Press();
            MoveTo(grid, toX, toY);
            HiddenPointer.Release();
        }

        private static void MoveTo (AutoGrid grid, int x, int y) => HiddenPointer.MoveTo(grid, (x + 0.5) / kWidth, (y + 0.5) / kHeight);
    }
}
