namespace AJut.UX.Tests
{
    using System.IO;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How many pixels RenderToPng and RenderToPngInInches give an element drawn at 150% display scale. WPF objects need an
    /// STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfRenderToPngTests
    {
        [TestMethod]
        public void WpfRenderToPng_AskedForASize_ComesOutThatManyPixels ()
        {
            StaTestThread.Run(() =>
            {
                AssertPixelSize(200, 100, MakeScaledElement().RenderToPng(200, 100));
                AssertPixelSize(40, 30, MakeScaledElement().RenderToPng(40, 30));
            });
        }

        [TestMethod]
        public void WpfRenderToPng_AskedForNoSize_ComesOutAsDrawnOnTheDisplay ()
        {
            StaTestThread.Run(() =>
            {
                AssertPixelSize(150, 75, MakeScaledElement().RenderToPng());
                AssertPixelSize(150, 75, MakeScaledElement().RenderToPngInInches());
            });
        }

        [TestMethod]
        public void WpfRenderToPngInInches_AskedForASize_ComesOutThatManyInchesOfTheDisplay ()
        {
            StaTestThread.Run(() =>
            {
                // 144 pixels an inch at 150%
                AssertPixelSize(288, 144, MakeScaledElement().RenderToPngInInches(targetWidthInches: 2));
                AssertPixelSize(288, 144, MakeScaledElement().RenderToPngInInches(targetHeightInches: 1));
                AssertPixelSize(288, 288, MakeScaledElement().RenderToPngInInches(2, 2));
            });
        }

        // ===========[ Helper Methods ]========================================
        private static FrameworkElement MakeScaledElement ()
        {
            var element = new Border { Width = 100, Height = 50, Background = Brushes.Red };
            VisualTreeHelper.SetRootDpi(element, new DpiScale(1.5, 1.5));
            element.Measure(new Size(100, 50));
            element.Arrange(new Rect(0, 0, 100, 50));
            return element;
        }

        private static void AssertPixelSize (int width, int height, Stream png)
        {
            BitmapFrame image = new PngBitmapDecoder(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            Assert.AreEqual($"{width}x{height}", $"{image.PixelWidth}x{image.PixelHeight}");
        }
    }
}
