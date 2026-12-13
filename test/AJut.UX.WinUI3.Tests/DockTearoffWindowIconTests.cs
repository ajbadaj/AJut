namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Runtime.InteropServices;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How <see cref="DockTearoffWindowIcon.RenderPixels"/> turns a tearoff's icon into the premultiplied BGRA pixels its drawn
    /// title bar shows: an icon with an alpha channel keeps its alpha, and an icon without one is made opaque or clear by
    /// its mask.
    /// </summary>
    [TestClass]
    public class DockTearoffWindowIconTests
    {
        private const int kIconSize = 16;
        private const int kBytesPerPixel = 4;
        private const byte kFullAlpha = 255;
        private const byte kHalfAlpha = 128;

        [TestMethod]
        public void RenderPixels_IconWithAlpha_KeepsItsAlphaAndPremultipliesItsColor ()
        {
            // Columns 0 to 3 opaque red, 4 to 7 half see-through red, 8 to 15 clear
            byte[] colorBits = BuildColorBits(x => x < 4 ? kFullAlpha : (x < 8 ? kHalfAlpha : (byte)0), redFor: x => x < 8);
            byte[] maskBits = BuildMaskBits(isClear: _ => false);

            byte[] pixels = RenderIcon(colorBits, maskBits);

            AssertPixel(pixels, 1, blue: 0, green: 0, red: 255, alpha: kFullAlpha);
            byte[] half = ReadPixel(pixels, 5);
            Assert.AreEqual(kHalfAlpha, half[3], "A half see-through pixel keeps its alpha");
            Assert.IsTrue(Math.Abs(half[2] - kHalfAlpha) <= 1, $"A half see-through red is premultiplied to about half red, was {half[2]}");
            AssertPixel(pixels, 12, blue: 0, green: 0, red: 0, alpha: 0);
        }

        [TestMethod]
        public void RenderPixels_IconWithNoAlpha_IsOpaqueWhereItsMaskIsBlackAndClearWhereItIsWhite ()
        {
            // Every alpha 0, as an icon made before alpha channels is: its mask alone says where it is drawn
            byte[] colorBits = BuildColorBits(_ => 0, redFor: x => x < 8);
            byte[] maskBits = BuildMaskBits(isClear: x => x >= 8);

            byte[] pixels = RenderIcon(colorBits, maskBits);

            AssertPixel(pixels, 3, blue: 0, green: 0, red: 255, alpha: kFullAlpha);
            AssertPixel(pixels, 12, blue: 0, green: 0, red: 0, alpha: 0);
        }

        [TestMethod]
        public void RenderPixels_NoIcon_GivesNoPixels ()
        {
            Assert.AreEqual(0, DockTearoffWindowIcon.RenderPixels(0, kIconSize).Length);
        }

        // ===========[ Helper Methods ]==================================================

        private static byte[] RenderIcon (byte[] colorBits, byte[] maskBits)
        {
            nint icon = IconCreationFuncs.CreateIcon(0, kIconSize, kIconSize, 1, 32, maskBits, colorBits);
            Assert.AreNotEqual((nint)0, icon, "The test icon could not be made");
            try
            {
                byte[] pixels = DockTearoffWindowIcon.RenderPixels(icon, kIconSize);
                Assert.AreEqual(kIconSize * kIconSize * kBytesPerPixel, pixels.Length);
                return pixels;
            }
            finally
            {
                IconCreationFuncs.DestroyIcon(icon);
            }
        }

        // Each row is the same, so whether rows run top-down or bottom-up doesn't matter to the checks
        private static byte[] BuildColorBits (Func<int, byte> alphaFor, Func<int, bool> redFor)
        {
            byte[] bits = new byte[kIconSize * kIconSize * kBytesPerPixel];
            for (int y = 0; y < kIconSize; ++y)
            {
                for (int x = 0; x < kIconSize; ++x)
                {
                    int i = ((y * kIconSize) + x) * kBytesPerPixel;
                    bits[i + 2] = redFor(x) ? (byte)255 : (byte)0;
                    bits[i + 3] = alphaFor(x);
                }
            }

            return bits;
        }

        // A 1 bit per pixel mask, rows padded to two bytes: a set bit is see-through, the leftmost pixel the highest bit
        private static byte[] BuildMaskBits (Func<int, bool> isClear)
        {
            const int kMaskBytesPerRow = 2;
            byte[] bits = new byte[kIconSize * kMaskBytesPerRow];
            for (int y = 0; y < kIconSize; ++y)
            {
                for (int x = 0; x < kIconSize; ++x)
                {
                    if (isClear(x))
                    {
                        bits[(y * kMaskBytesPerRow) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                    }
                }
            }

            return bits;
        }

        private static byte[] ReadPixel (byte[] pixels, int x)
        {
            const int kMiddleRow = kIconSize / 2;
            int i = ((kMiddleRow * kIconSize) + x) * kBytesPerPixel;
            return new[] { pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3] };
        }

        private static void AssertPixel (byte[] pixels, int x, byte blue, byte green, byte red, byte alpha)
        {
            byte[] pixel = ReadPixel(pixels, x);
            CollectionAssert.AreEqual(
                new[] { blue, green, red, alpha },
                pixel,
                $"Pixel at column {x} was BGRA {pixel[0]},{pixel[1]},{pixel[2]},{pixel[3]}"
            );
        }

        private static class IconCreationFuncs
        {
            [DllImport("user32.dll")]
            internal static extern nint CreateIcon (nint hInstance, int nWidth, int nHeight, byte cPlanes, byte cBitsPixel, byte[] lpbANDbits, byte[] lpbXORbits);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool DestroyIcon (nint hIcon);
        }
    }
}
