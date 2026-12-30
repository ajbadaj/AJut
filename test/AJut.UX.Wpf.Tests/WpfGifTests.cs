namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using AJut.UX.AttachedProperties;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What the WPF Gif attached properties read from a gif (each frame's delay) and when they run their
    /// timer. The gifs are built here a byte at a time. WPF objects need an STA thread, so each test that makes one runs on
    /// one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfGifTests
    {
        [TestMethod]
        public void WpfGif_FramesWithDelaysOfTheirOwn_KeepThem ()
        {
            GifInfoCache info = ReadGif(MakeGif(5, 20, 100));

            CollectionAssert.AreEqual(new[] { 50, 200, 1000 }, info.Frames.Select(f => f.DelayToNextMS).ToArray());
        }

        [TestMethod]
        public void WpfGif_FrameWithNoDelay_TakesTheFirstFramesOrATenthOfASecond ()
        {
            Assert.AreEqual(50, ReadGif(MakeGif(5, 0)).Frames[1].DelayToNextMS);
            Assert.AreEqual(100, ReadGif(MakeGif(0, 0)).Frames[0].DelayToNextMS);
        }

        [TestMethod]
        public void WpfGif_ImageLeavesTheScreenAndComesBack_StopsAndStartsItsTimer ()
        {
            RunWithGifFile((image, path) =>
            {
                Gif.SetPath(image, path);
                Gif.SetIsPlaying(image, true);
                Assert.IsTrue(Gif.GetFrameUpdateTimer(image).IsEnabled);

                image.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                Assert.IsFalse(Gif.GetFrameUpdateTimer(image).IsEnabled, "A running timer keeps an image nothing shows alive, and goes on redrawing it");
                Assert.IsTrue(Gif.GetIsPlaying(image), "It is still meant to be playing");

                image.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.IsTrue(Gif.GetFrameUpdateTimer(image).IsEnabled);
            });
        }

        [TestMethod]
        public void WpfGif_PausedImageComesBack_StaysPaused ()
        {
            RunWithGifFile((image, path) =>
            {
                Gif.SetPath(image, path);
                Gif.SetIsPlaying(image, true);
                Gif.SetIsPlaying(image, false);

                image.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                image.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

                Assert.IsFalse(Gif.GetFrameUpdateTimer(image).IsEnabled);
            });
        }

        // A page can be closed while its gif is still downloading
        [TestMethod]
        public void WpfGif_ToldToPlayWhileOffTheScreen_WaitsUntilItIsBack ()
        {
            RunWithGifFile((image, path) =>
            {
                Gif.SetPath(image, path);
                image.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));

                Gif.SetIsPlaying(image, true);
                Assert.IsFalse(Gif.GetFrameUpdateTimer(image).IsEnabled);

                image.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.IsTrue(Gif.GetFrameUpdateTimer(image).IsEnabled);
            });
        }

        // XAML sets attributes in the order they are written, so IsPlaying="True" can arrive before Path
        [TestMethod]
        public void WpfGif_AskedToPlayBeforeItHasAPath_PlaysOnceItHasOne ()
        {
            RunWithGifFile((image, path) =>
            {
                Gif.SetIsPlaying(image, true);
                Gif.SetPath(image, path);

                Assert.IsTrue(Gif.GetFrameUpdateTimer(image).IsEnabled);
            });
        }

        // ===========[ Helper Methods ]========================================
        private static void RunWithGifFile (Action<Image, Uri> body)
        {
            StaTestThread.Run(() =>
            {
                string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gif");
                File.WriteAllBytes(path, MakeGif(100, 100));
                var image = new Image();
                try
                {
                    body(image, new Uri(path));
                }
                finally
                {
                    Gif.SetIsPlaying(image, false);
                    File.Delete(path);
                }
            });
        }

        private static GifInfoCache ReadGif (byte[] gif)
        {
            using var stream = new MemoryStream(gif);
            return new GifInfoCache(System.Drawing.Image.FromStream(stream));
        }

        /// <summary>A gif of 1x1 frames that loops forever, with each frame's delay in hundredths of a second</summary>
        private static byte[] MakeGif (params ushort[] frameDelays)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            // 1. Header, a 1x1 screen, and a two color global palette
            writer.Write("GIF89a".Select(c => (byte)c).ToArray());
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(new byte[] { 0x80, 0, 0 });
            writer.Write(new byte[] { 0, 0, 0, 255, 255, 255 });

            // 2. The loop block, where playing 0 times means forever
            writer.Write(new byte[] { 0x21, 0xFF, 11 });
            writer.Write("NETSCAPE2.0".Select(c => (byte)c).ToArray());
            writer.Write(new byte[] { 3, 1, 0, 0, 0 });

            // 3. Each frame: its timing block, then a whole-screen image of one pixel
            foreach (ushort delay in frameDelays)
            {
                writer.Write(new byte[] { 0x21, 0xF9, 4, 0 });
                writer.Write(delay);
                writer.Write(new byte[] { 0, 0 });

                writer.Write((byte)0x2C);
                writer.Write(new ushort[] { 0, 0, 1, 1 }.SelectMany(BitConverter.GetBytes).ToArray());
                writer.Write(new byte[] { 0, 2, 2, 0x44, 0x01, 0 });
            }

            writer.Write((byte)0x3B);
            writer.Flush();
            return stream.ToArray();
        }
    }
}
