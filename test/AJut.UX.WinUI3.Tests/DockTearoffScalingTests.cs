namespace AJut.UX.WinUI3.Tests
{
    using System;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How <see cref="DockTearoffScaling"/> sizes and places tearoffs on two displays of different scales: the root window's
    /// at 100%, and one to its right at 150%.
    /// </summary>
    [TestClass]
    public class DockTearoffScalingTests
    {
        private const double kRootScale = 1.0;
        private const double kOtherScale = 1.5;
        private const double kOtherDisplayLeft = 1920;

        [TestMethod]
        public void ToPixelBounds_OnTheOtherDisplay_UsesThatDisplaysScale ()
        {
            DockWindowBounds pixels = MakeScaling().ToPixelBounds(new DockWindowBounds(2000, 100, 400, 300));

            Assert.AreEqual(new DockWindowBounds(2000, 100, 600, 450), pixels);
        }

        [TestMethod]
        public void ToCreationBounds_OnTheOtherDisplay_UsesThatDisplaysScale ()
        {
            DockWindowBounds creation = MakeScaling().ToCreationBounds(new DockWindowBounds(2000, 100, 600, 450));

            Assert.AreEqual(new DockWindowBounds(2000, 100, 400, 300), creation);
        }

        [TestMethod]
        public void PlaceDrag_FromAWindowOnTheOtherDisplay_KeepsTheCursorWhereItPressed ()
        {
            // Pressed 100 by 20 units into a 400 by 300 zone, which is 150 by 30 pixels in on this display
            DockTearoffScaling scaling = MakeScaling();
            DockTearoffScaling.DragPlacement placement = scaling.PlaceDrag(
                new DockZoneSize(400, 300),
                new DockPoint(2500, 500),
                new DockPoint(100, 20),
                kOtherScale
            );

            Assert.AreEqual(new DockPoint(150, 30), placement.ScreenCursorOffset);
            Assert.AreEqual(new DockWindowBounds(2350, 470, 600, 450), scaling.ToPixelBounds(placement.CreationBounds));
        }

        [TestMethod]
        public void PlaceDrag_WithItsCornerOnTheNextDisplay_KeepsTheSizeItWasDraggedAt ()
        {
            // Pressed just inside the 150% display, so the window's corner lands on the 100% one beside it
            DockTearoffScaling scaling = MakeScaling();
            DockTearoffScaling.DragPlacement placement = scaling.PlaceDrag(
                new DockZoneSize(400, 300),
                new DockPoint(1930, 500),
                new DockPoint(100, 20),
                kOtherScale
            );

            Assert.AreEqual(new DockWindowBounds(1780, 470, 600, 450), scaling.ToPixelBounds(placement.CreationBounds));
        }

        [TestMethod]
        public void PixelBounds_ThereAndBack_ComeBackTheSame ()
        {
            // What a layout load does with each saved size, on displays at the scales Windows offers
            const int kLargestSize = 4000;
            foreach (double scale in new[] { 1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 3.0 })
            {
                var scaling = new DockTearoffScaling(() => scale, _ => scale);
                for (int size = 1; size <= kLargestSize; ++size)
                {
                    var saved = new DockWindowBounds(-1200, 40, size, size);
                    Assert.AreEqual(saved, scaling.ToPixelBounds(scaling.ToCreationBounds(saved)), $"{size} pixels at {scale}");
                }
            }
        }

        [TestMethod]
        public void NoDisplayScaleToBeHad_FallsBackToTheRootWindows ()
        {
            var scaling = new DockTearoffScaling(() => kOtherScale, _ => null);

            Assert.AreEqual(new DockWindowBounds(10, 20, 600, 450), scaling.ToPixelBounds(new DockWindowBounds(10, 20, 400, 300)));
            Assert.AreEqual(new DockWindowBounds(10, 20, 400, 300), scaling.ToCreationBounds(new DockWindowBounds(10, 20, 600, 450)));
        }

        // ===========[ Helper Methods ]==================================================
        private static DockTearoffScaling MakeScaling ()
        {
            return new DockTearoffScaling(() => kRootScale, place => place.X >= kOtherDisplayLeft ? kOtherScale : kRootScale);
        }
    }
}
