namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// An icon IconHelper wrote reads back with every image it was given. WPF objects need an STA thread, so each test runs on
    /// one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfIconHelperTests
    {
        [TestMethod]
        [DataRow(eIcoType.IcoImages)]
        [DataRow(eIcoType.Cursor)]
        public void WpfIconHelper_WrittenIcon_ReadsBackWithItsImages (eIcoType type)
        {
            StaTestThread.Run(() =>
            {
                using var stream = new MemoryStream();
                IconHelper.WriteIcon(stream, new IcoHeader { Type = type }, new[] { MakePart(16, Colors.Red), MakePart(256, Colors.Blue) });

                IcoHeader header = IconHelper.ReadIcoHeaderFrom(stream);
                Assert.AreEqual(type, header.Type);
                Assert.AreEqual(2, header.ImageCount);
                Assert.AreEqual(stream.Length, header.Entries[1].DataOffsetFromFileStart + header.Entries[1].SizeInBytes, "The last image ends the file");

                IcoImagePart[] parts = IconHelper.ReadImagePieces(header, stream);
                CollectionAssert.AreEqual(new[] { "16x16", "256x256" }, parts.Select(p => p.PartName).ToArray());
                Assert.AreEqual(Colors.Red, FirstPixelOf(parts[0]));
                Assert.AreEqual(Colors.Blue, FirstPixelOf(parts[1]));

                // Windows reads the type from this field: 1 is an icon and 2 a cursor
                Assert.AreEqual(type == eIcoType.IcoImages ? 1 : 2, stream.ToArray()[2]);
            });
        }

        [TestMethod]
        public void WpfIconHelper_WrittenOverALongerFile_LeavesNoneOfIt ()
        {
            StaTestThread.Run(() =>
            {
                string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ico");
                try
                {
                    File.WriteAllBytes(path, new byte[100000]);

                    IconHelper.WriteIcon(path, new IcoHeader(), new[] { MakePart(16, Colors.Red) });

                    IcoEntryInfoBase entry = IconHelper.ReadIcoHeaderFrom(path).Entries.Single();
                    Assert.AreEqual(entry.DataOffsetFromFileStart + entry.SizeInBytes, new FileInfo(path).Length);
                }
                finally
                {
                    File.Delete(path);
                }
            });
        }

        // ===========[ Helper Methods ]========================================
        private static IcoImagePart MakePart (int size, Color color)
        {
            const int kDpi = 96;
            const int kBytesPerPixel = 4;
            byte[] pixels = Enumerable.Repeat(new[] { color.B, color.G, color.R, color.A }, size * size).SelectMany(p => p).ToArray();
            return new IcoImagePart
            {
                Image = BitmapSource.Create(size, size, kDpi, kDpi, PixelFormats.Bgra32, null, pixels, size * kBytesPerPixel),
                ParsedInfo = new IconEntryInfo { ImageWidth = (ushort)size, ImageHeight = (ushort)size },
                StoredImageType = eIcoImageType.Png,
            };
        }

        private static Color FirstPixelOf (IcoImagePart part)
        {
            var asBgra = new FormatConvertedBitmap((BitmapSource)part.Image, PixelFormats.Bgra32, null, 0);
            var pixel = new byte[4];
            asBgra.CopyPixels(new System.Windows.Int32Rect(0, 0, 1, 1), pixel, pixel.Length, 0);
            return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        }
    }
}
