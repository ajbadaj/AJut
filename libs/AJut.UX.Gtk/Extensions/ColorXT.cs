namespace AJut.UX
{
    using System;
    using AJut.UX.Helpers;

    /// <summary>Moving colors between AJut.UX's <see cref="ColorArgb"/> and GTK's Gdk.RGBA. Both are sRGB with the alpha kept apart.</summary>
    public static class ColorXT
    {
        private const float kByteMax = 255f;

        /// <summary>A Gdk.RGBA in this color. It wraps native memory, so dispose it once it has been drawn with.</summary>
        public static Gdk.RGBA ToRgba (this ColorArgb color)
        {
            return new Gdk.RGBA
            {
                Red = color.R / kByteMax,
                Green = color.G / kByteMax,
                Blue = color.B / kByteMax,
                Alpha = color.A / kByteMax,
            };
        }

        /// <summary>This color with its opacity turned down: 1 leaves it as it is, 0 makes it clear</summary>
        internal static ColorArgb Faded (this ColorArgb color, double opacity) => new ColorArgb((byte)Math.Round(color.A * Math.Clamp(opacity, 0.0, 1.0)), color.R, color.G, color.B);

        /// <summary>The nearest <see cref="ColorArgb"/> to a Gdk.RGBA</summary>
        public static ColorArgb ToColorArgb (this Gdk.RGBA color)
        {
            return new ColorArgb(ToByte(color.Alpha), ToByte(color.Red), ToByte(color.Green), ToByte(color.Blue));

            static byte ToByte (float component) => (byte)MathF.Round(Math.Clamp(component, 0f, 1f) * kByteMax);
        }
    }
}
