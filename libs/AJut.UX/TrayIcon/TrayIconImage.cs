namespace AJut.UX
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A picture for a <see cref="TrayIconBase"/>, at one size, as the pixels the app drew: what a RenderTargetBitmap gives on
    /// WPF and WinUI3, say. The pixels are copied, so the array can be used again.
    /// </summary>
    public sealed class TrayIconImage
    {
        private const int kBytesPerPixel = 4;
        private const int kAlphaOffset = 3;

        private readonly byte[] m_pixels;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <param name="pixelWidth">Pixels across</param>
        /// <param name="pixelHeight">Pixels down</param>
        /// <param name="bgraPixels">Four bytes a pixel (blue, green, red, alpha), rows from the top with no padding between them</param>
        /// <param name="isPremultiplied">
        /// Whether each color is already multiplied by its alpha. A RenderTargetBitmap's pixels are, on WPF (Pbgra32) and on
        /// WinUI3.
        /// </param>
        public TrayIconImage (int pixelWidth, int pixelHeight, byte[] bgraPixels, bool isPremultiplied)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);
            ArgumentNullException.ThrowIfNull(bgraPixels);

            long expectedLength = (long)pixelWidth * pixelHeight * kBytesPerPixel;
            if (bgraPixels.Length != expectedLength)
            {
                throw new ArgumentException(
                    $"A {pixelWidth} by {pixelHeight} image is {expectedLength} bytes, and this is {bgraPixels.Length}",
                    nameof(bgraPixels)
                );
            }

            this.PixelWidth = pixelWidth;
            this.PixelHeight = pixelHeight;
            m_pixels = (byte[])bgraPixels.Clone();
            if (isPremultiplied)
            {
                Unpremultiply(m_pixels);
            }
        }

        // ===========[ Properties ]============================================
        public int PixelWidth { get; }
        public int PixelHeight { get; }

        /// <summary>
        /// The pixels: blue, green, red and alpha, a byte each, rows from the top with no padding. Never premultiplied,
        /// whatever the image was made from.
        /// </summary>
        public ReadOnlyMemory<byte> Pixels => m_pixels;

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// The image to draw at <paramref name="pixelSize"/>: the smallest that is at least that big, since shrinking a
        /// picture looks better than stretching one, else the biggest there is. Null when there are none.
        /// </summary>
        internal static TrayIconImage? ChooseFor (IReadOnlyList<TrayIconImage> images, int pixelSize)
        {
            TrayIconImage? smallestThatFills = null;
            TrayIconImage? biggest = null;
            foreach (TrayIconImage image in images)
            {
                if ((image.PixelHeight >= pixelSize)
                    && ((smallestThatFills == null) || (image.PixelHeight < smallestThatFills.PixelHeight)))
                {
                    smallestThatFills = image;
                }

                if ((biggest == null) || (image.PixelHeight > biggest.PixelHeight))
                {
                    biggest = image;
                }
            }

            return smallestThatFills ?? biggest;
        }

        private static void Unpremultiply (byte[] pixels)
        {
            for (int index = 0; index < pixels.Length; index += kBytesPerPixel)
            {
                int alpha = pixels[index + kAlphaOffset];
                if ((alpha == 0) || (alpha == Byte.MaxValue))
                {
                    continue;
                }

                for (int channel = index; channel < index + kAlphaOffset; ++channel)
                {
                    // Rounded, and held to a byte, since a color brighter than its alpha isn't a premultiplied one
                    int straight = ((pixels[channel] * Byte.MaxValue) + (alpha / 2)) / alpha;
                    pixels[channel] = (byte)Math.Min(straight, Byte.MaxValue);
                }
            }
        }
    }
}
