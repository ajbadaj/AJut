namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>ThemedSplitView: how it shares its length out, and its dividers under a real pointer and keyboard</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ThemedSplitViewTests
    {
        private const int kLength = 602;
        private const int kDepth = 120;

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

        // ===========[ Sharing the length out ]===================================
        [TestMethod]
        [DataRow(new[] { 1.0, 1.0, 1.0 }, new[] { 0, 0, 0 }, 100, new[] { 33, 34, 33 }, DisplayName = "Rounded, and still adds up")]
        [DataRow(new[] { 0.0, 0.0 }, new[] { 0, 0 }, 90, new[] { 45, 45 }, DisplayName = "No shares at all is equal shares")]
        [DataRow(new[] { 1.0, 9.0 }, new[] { 40, 0 }, 100, new[] { 40, 60 }, DisplayName = "One held at its minimum")]
        [DataRow(new[] { 1.0, 4.0, 5.0 }, new[] { 30, 38, 0 }, 100, new[] { 30, 38, 32 }, DisplayName = "Holding one leaves another short")]
        [DataRow(new[] { 1.0, 1.0 }, new[] { 60, 60 }, 100, new[] { 60, 60 }, DisplayName = "Less room than the minimums")]
        public void Distribute_GivesNobodyLessThanTheirMinimum (double[] shares, int[] minimums, int available, int[] expected)
        {
            CollectionAssert.AreEqual(expected, ThemedSplitView.Distribute(shares, minimums, available));
        }

        [TestMethod]
        [DataRow(50, 50, DisplayName = "Room to move")]
        [DataRow(-90, -70, DisplayName = "Stops at the pane before")]
        [DataRow(200, 170, DisplayName = "Stops at the pane after")]
        public void LimitMove_StopsAtThePaneItMovesInto (int asked, int expected)
        {
            Assert.AreEqual(expected, ThemedSplitView.LimitMove(asked, lengthBefore: 100, smallestBefore: 30, lengthAfter: 200, smallestAfter: 30));
        }

        [TestMethod]
        public void LimitMove_PaneAlreadyTooSmall_IsNotGrown ()
        {
            Assert.AreEqual(0, ThemedSplitView.LimitMove(-5, lengthBefore: 10, smallestBefore: 30, lengthAfter: 200, smallestAfter: 30));
        }

        // ===========[ In a window ]===================================
        [TestMethod]
        public void InitialSplitRatio_PlacesTheFirstDivider_AndTheRestShare ()
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 3, s => s.InitialSplitRatio = 0.5);
            AssertLengths(split, 300, 150, 150);
        }

        [TestMethod]
        [DataRow(true, false, DisplayName = "Side by side, unthemed")]
        [DataRow(false, true, DisplayName = "Stacked, themed")]
        public void Divider_Dragged_ResizesOnlyThePanesBesideIt (bool isVertical, bool isThemed)
        {
            int resizes = 0;
            ThemedSplitView split = this.Show(isVertical, paneCount: 3, s =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                s.SetPaneLengths(new[] { 200.0, 200.0, 200.0 });
                s.PanesResizedByUser += (sender, e) => ++resizes;
            });
            AssertLengths(split, 200, 200, 200);

            Drag(split, isVertical, fromPixel: 200, toPixel: 260);
            GtkTestThread.WaitUntil(() => split.PaneLengths[0] == 260, "the first pane grew to where the divider was let go");
            AssertLengths(split, 260, 140, 200);
            Assert.IsTrue(resizes > 0);
        }

        [TestMethod]
        public void Divider_DraggedPastAPane_StopsAtMinPanelSize_AndComesBackWithThePointer ()
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 3, s =>
            {
                s.MinPanelSize = 50.0;
                s.SetPaneLengths(new[] { 200.0, 200.0, 200.0 });
            });
            AssertLengths(split, 200, 200, 200);

            MoveTo(split, isVertical: true, 200);
            HiddenPointer.Press();
            MoveTo(split, isVertical: true, 550);
            GtkTestThread.WaitUntil(() => split.PaneLengths[1] == 50, "the second pane is as small as it goes");
            MoveTo(split, isVertical: true, 300);
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => split.PaneLengths[0] == 300, "the divider is back under the pointer");
            AssertLengths(split, 300, 100, 200);
        }

        [TestMethod]
        public void Divider_WithTheFocus_MovesWithTheArrowKeys ()
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 2);
            Gtk.Widget divider = GtkTestThread.Run(split.GetLastChild);
            HiddenKeyboard.Focus(divider);
            double before = GtkTestThread.Run(() => split.PaneLengths[0]);

            HiddenKeyboard.Tap("Right");
            GtkTestThread.WaitUntil(() => split.PaneLengths[0] > before, "the first pane grew");
            HiddenKeyboard.Tap("Left");
            GtkTestThread.WaitUntil(() => split.PaneLengths[0] == before, "the first pane is back as it was");
        }

        [TestMethod]
        public void SplitView_Resized_KeepsTheProportions ()
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 3, s => s.SetPaneLengths(new[] { 1.0, 2.0, 3.0 }));
            AssertLengths(split, 100, 200, 300);

            GtkTestThread.Run(() => split.SetSizeRequest(1202, kDepth));
            GtkTestThread.WaitUntil(() => split.GetWidth() == 1202, "the split view is twice as long");
            AssertLengths(split, 200, 400, 600);
        }

        [TestMethod]
        public void Pane_Hidden_TakesNoRoom_AndComesBack ()
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 3, s => s.SetPaneLengths(new[] { 200.0, 200.0, 200.0 }));
            GtkTestThread.Run(() => split.Panes[1].SetVisible(false));
            GtkTestThread.WaitUntil(() => split.PaneLengths[1] == 0, "the hidden pane has no room");
            Assert.AreEqual(kLength - 1, GtkTestThread.Run(() => split.PaneLengths.Sum()), "One divider left between two panes");

            GtkTestThread.Run(() => split.Panes[1].SetVisible(true));
            GtkTestThread.WaitUntil(() => split.PaneLengths[1] > 0, "the pane has room again");
            AssertLengths(split, 200, 200, 200);
        }

        [TestMethod]
        [DataRow(1, DisplayName = "Dragged once")]
        [DataRow(3, DisplayName = "Dragged three times")]
        public void Pane_HiddenWhileADividerIsDragged_ComesBackWithAFairShare (int drags)
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 3, s => s.Panes[2].SetVisible(false));
            for (int drag = 0; drag < drags; ++drag)
            {
                int target = 360 + (drag * 10);
                Drag(split, isVertical: true, fromPixel: (int)GtkTestThread.Run(() => split.PaneLengths[0]), toPixel: target);
                GtkTestThread.WaitUntil(() => split.PaneLengths[0] == target, "the divider moved");
            }

            GtkTestThread.Run(() => split.Panes[2].SetVisible(true));
            GtkTestThread.WaitUntil(() => split.PaneLengths[2] > 0, "the pane is back");

            // It starts out with as much as one of the two that showed, and they had all of it between them
            Assert.AreEqual(200.0, GtkTestThread.Run(() => split.PaneLengths[2]), 1.0);
        }

        [TestMethod]
        public void Panes_AddedAndRemoved_ShareTheRoom ()
        {
            ThemedSplitView split = this.Show(isVertical: true, paneCount: 2);
            Gtk.Widget added = GtkTestThread.Run(() =>
            {
                Gtk.Widget label = MakePane();
                split.InsertPane(1, label);
                return label;
            });
            GtkTestThread.WaitUntil(() => split.PaneLengths[1] > 0, "the new pane has room");
            AssertLengths(split, 200, 200, 200);
            Assert.AreSame(added, GtkTestThread.Run(() => split.Panes[1]));

            GtkTestThread.Run(() => split.RemovePane(added));
            GtkTestThread.WaitUntil(() => split.PaneLengths[0] > 200, "the others took its room");
            Assert.IsNull(GtkTestThread.Run(added.GetParent));
            Assert.AreEqual(kLength - 1, GtkTestThread.Run(() => split.PaneLengths.Sum()));
        }

        [TestMethod]
        public void SplitView_OutOfItsWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(() => MakeSplit(isVertical: true, paneCount: 3), split => Drag(split, isVertical: true, fromPixel: 300, toPixel: 340));
        }

        // ===========[ Helper Methods ]===================================
        private ThemedSplitView Show (bool isVertical, int paneCount, Action<ThemedSplitView> setup = null)
        {
            ThemedSplitView split = GtkTestThread.Run(() =>
            {
                ThemedSplitView made = MakeSplit(isVertical, paneCount);
                setup?.Invoke(made);
                m_window = new TestWindow(made);
                return made;
            });
            GtkTestThread.WaitUntil(() => split.PaneLengths[0] > 0, "the panes are laid out");
            return split;
        }

        private static ThemedSplitView MakeSplit (bool isVertical, int paneCount)
        {
            ThemedSplitView split = ThemedSplitView.New(isVertical);
            split.SetSizeRequest(isVertical ? kLength : kDepth, isVertical ? kDepth : kLength);
            for (int index = 0; index < paneCount; ++index)
            {
                split.AddPane(MakePane());
            }

            return split;
        }

        private static Gtk.Widget MakePane () => Gtk.Label.New("...");

        // From the middle of the divider at one pixel along the split to another, in two moves as a real drag comes
        private static void Drag (ThemedSplitView split, bool isVertical, int fromPixel, int toPixel)
        {
            MoveTo(split, isVertical, fromPixel);
            HiddenPointer.Press();
            MoveTo(split, isVertical, (fromPixel + toPixel) / 2);
            MoveTo(split, isVertical, toPixel);
            HiddenPointer.Release();
        }

        private static void MoveTo (ThemedSplitView split, bool isVertical, int pixel)
        {
            const double kPixelMiddle = 0.5;
            double along = (pixel + kPixelMiddle) / GtkTestThread.Run(() => isVertical ? split.GetWidth() : split.GetHeight());
            HiddenPointer.MoveTo(split, isVertical ? along : 0.5, isVertical ? 0.5 : along);
        }

        private static void AssertLengths (ThemedSplitView split, params double[] expected)
        {
            CollectionAssert.AreEqual(expected, GtkTestThread.Run(() => split.PaneLengths.ToArray()));
        }
    }
}
