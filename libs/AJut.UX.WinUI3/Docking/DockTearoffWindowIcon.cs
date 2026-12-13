namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Runtime.InteropServices.WindowsRuntime;
    using Microsoft.UI;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Media.Imaging;

    /// <summary>
    /// Where a WinUI3 tearoff window's icon comes from: the docking manager's tearoff icon path when it loads, else the root
    /// window's icon, else the app's own icon, so no tearoff is left without one
    /// </summary>
    internal static class DockTearoffWindowIcon
    {
        private const int kBytesPerPixel = 4;
        private const byte kClearFill = 0;
        private const byte kWhiteFill = byte.MaxValue;

        // Icons are handed to a window with WM_SETICON (AppWindow.SetIcon), which does not copy them: an icon has to outlive
        //  every window showing it, and a tearoff can outlive its manager by a dispatcher pass. So every icon loaded here is
        //  kept for the life of the process, one per icon file the app names, rather than destroyed with a manager.
        //   https://learn.microsoft.com/windows/win32/winmsg/wm-seticon
        private static readonly Dictionary<string, nint> g_loadedIcons = new Dictionary<string, nint>(StringComparer.OrdinalIgnoreCase);
        private static readonly object g_loadedIconsLock = new object();
        private static nint g_appIcon;

        /// <summary>
        /// Loads the .ico file at <paramref name="iconPath"/>: a file path (relative to the app's folder when not rooted), or
        /// an ms-appx:/// path into the app's folder. 0 when the path is empty or no icon loads from it.
        /// </summary>
        public static nint Load (string iconPath)
        {
            string fullPath = ResolvePath(iconPath);
            if (fullPath == null)
            {
                return 0;
            }

            lock (g_loadedIconsLock)
            {
                if (g_loadedIcons.TryGetValue(fullPath, out nint loaded))
                {
                    return loaded;
                }

                if (!File.Exists(fullPath))
                {
                    Logger.LogInfo($"[WARNING] Docking: tearoff window icon '{iconPath}' does not exist, the root window's icon is used instead");
                    return 0;
                }

                // A width and height of 0, with LR_DEFAULTSIZE, loads the icon at the system's own icon size
                nint icon = IconFuncs.LoadImage(
                    0,
                    fullPath,
                    IconFuncs.kImageIcon,
                    0,
                    0,
                    IconFuncs.kLrLoadFromFile | IconFuncs.kLrDefaultSize
                );
                if (icon == 0)
                {
                    Logger.LogInfo($"[WARNING] Docking: tearoff window icon '{iconPath}' is not an icon file Windows can load, the root window's icon is used instead");
                    return 0;
                }

                g_loadedIcons[fullPath] = icon;
                return icon;
            }
        }

        /// <summary>
        /// The icon <paramref name="window"/> shows: the one it was given (WM_GETICON, big then small), else its window class's.
        /// 0 when it has none.
        /// </summary>
        public static nint GetWindowIcon (Window window)
        {
            const int kIconBig = 1;
            const int kIconSmall = 0;
            const int kIconSmall2 = 2;

            nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            foreach (int iconKind in new[] { kIconBig, kIconSmall2, kIconSmall })
            {
                nint icon = IconFuncs.SendMessage(hwnd, IconFuncs.kWmGetIcon, iconKind, 0);
                if (icon != 0)
                {
                    return icon;
                }
            }

            return IconFuncs.GetClassLongPtr(hwnd, IconFuncs.kGclpHIcon);
        }

        /// <summary>
        /// The app's own icon: the first icon in the process's exe, or Windows' generic application icon when the exe has none
        /// </summary>
        public static nint AppIcon ()
        {
            if (g_appIcon != 0)
            {
                return g_appIcon;
            }

            nint extracted = 0;
            if (Environment.ProcessPath != null)
            {
                IconFuncs.ExtractIconEx(Environment.ProcessPath, 0, out extracted, 0, 1);
            }

            // The generic application icon is a shared system icon, never destroyed
            g_appIcon = extracted != 0 ? extracted : IconFuncs.LoadIcon(0, IconFuncs.kIdiApplication);
            return g_appIcon;
        }

        /// <summary>Gives <paramref name="window"/> the icon, as its big and small icon both</summary>
        public static void Apply (Window window, nint icon)
        {
            window.AppWindow.SetIcon(Win32Interop.GetIconIdFromIcon(icon));
        }

        /// <summary>
        /// The icon as an image XAML can draw, <paramref name="pixelSize"/> pixels square, for a tearoff's drawn title bar.
        /// Null when the icon can't be drawn. Made on the UI thread, as any XAML image is.
        /// </summary>
        public static ImageSource CreateImageSource (nint icon, int pixelSize)
        {
            byte[] pixels = RenderPixels(icon, pixelSize);
            if (pixels.Length == 0)
            {
                return null;
            }

            var bitmap = new WriteableBitmap(pixelSize, pixelSize);
            using (Stream pixelStream = bitmap.PixelBuffer.AsStream())
            {
                pixelStream.Write(pixels, 0, pixels.Length);
            }

            bitmap.Invalidate();
            return bitmap;
        }

        /// <summary>
        /// Draws <paramref name="icon"/> <paramref name="pixelSize"/> pixels square, as premultiplied BGRA pixels with the top
        /// row first (the layout a WriteableBitmap takes). Empty when the icon can't be drawn.
        /// </summary>
        internal static byte[] RenderPixels (nint icon, int pixelSize)
        {
            // A WinUI3 window's icon is only ever an HICON (WM_SETICON), and XAML has no way to draw one: no ImageSource
            //  takes an HICON, and the icon path behind it is gone by then (the root window's icon was set with
            //  AppWindow.SetIcon, which has no getter for the path). So the icon is drawn the way Windows draws it, with
            //  DrawIconEx, into a 32 bit top-down DIB section, and those pixels go into a WriteableBitmap.
            //
            // What DrawIconEx leaves there depends on the icon:
            //  * An icon with an alpha channel (every icon made since Windows XP) is alpha blended onto the zeroed DIB, which
            //    leaves its colors premultiplied by its alpha, and the alpha itself - just what WriteableBitmap wants.
            //  * An icon with no alpha channel (an old 24 bit, or a 32 bit one with every alpha 0) is drawn through its AND
            //    mask, and leaves every alpha 0, which would draw nothing. For those, the mask is drawn on its own (DI_MASK,
            //    onto white, so the mask's black shows where the icon is opaque) and each pixel is made opaque or clear by it.
            //    An inverting pixel (mask white, color set, the XOR trick old cursors use) comes out clear.
            //   https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-drawiconex
            //   https://learn.microsoft.com/windows/win32/menurc/about-icons
            byte[] pixels = DrawIntoPixels(icon, pixelSize, IconDrawingFuncs.kDiNormal, kClearFill);
            if ((pixels.Length == 0) || HasAnyAlpha(pixels))
            {
                return pixels;
            }

            byte[] mask = DrawIntoPixels(icon, pixelSize, IconDrawingFuncs.kDiMask, kWhiteFill);
            if (mask.Length == 0)
            {
                return mask;
            }

            for (int i = 0; i < pixels.Length; i += kBytesPerPixel)
            {
                bool isClear = mask[i] != 0;
                if (isClear)
                {
                    pixels[i] = 0;
                    pixels[i + 1] = 0;
                    pixels[i + 2] = 0;
                    pixels[i + 3] = 0;
                }
                else
                {
                    pixels[i + 3] = byte.MaxValue;
                }
            }

            return pixels;
        }

        // A rooted path as it is, an ms-appx:/// path or a relative one under the app's folder (where a packaged app's
        //  ms-appx:/// points), and null for an empty one
        private static string ResolvePath (string iconPath)
        {
            const string kAppPackageScheme = "ms-appx:///";
            if (string.IsNullOrWhiteSpace(iconPath))
            {
                return null;
            }

            if (iconPath.StartsWith(kAppPackageScheme, StringComparison.OrdinalIgnoreCase))
            {
                string packageRelative = iconPath.Substring(kAppPackageScheme.Length).Replace('/', Path.DirectorySeparatorChar);
                return Path.Combine(AppContext.BaseDirectory, packageRelative);
            }

            return Path.IsPathRooted(iconPath) ? iconPath : Path.Combine(AppContext.BaseDirectory, iconPath);
        }

        // Draws the icon into a fresh top-down 32 bit DIB section, every byte starting at startFill, and copies the pixels out
        private static byte[] DrawIntoPixels (nint icon, int pixelSize, uint drawFlags, byte startFill)
        {
            if ((icon == 0) || (pixelSize <= 0))
            {
                return Array.Empty<byte>();
            }

            var header = new IconDrawingFuncs.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<IconDrawingFuncs.BITMAPINFOHEADER>(),
                biWidth = pixelSize,
                biHeight = -pixelSize, // Negative is top-down: the first row in memory is the top row
                biPlanes = 1,
                biBitCount = 32,
                biCompression = IconDrawingFuncs.kBiRgb,
            };

            nint deviceContext = IconDrawingFuncs.CreateCompatibleDC(0);
            if (deviceContext == 0)
            {
                return Array.Empty<byte>();
            }

            nint bitmap = IconDrawingFuncs.CreateDIBSection(deviceContext, ref header, IconDrawingFuncs.kDibRgbColors, out nint bits, 0, 0);
            if ((bitmap == 0) || (bits == 0))
            {
                IconDrawingFuncs.DeleteDC(deviceContext);
                return Array.Empty<byte>();
            }

            byte[] pixels = new byte[pixelSize * pixelSize * kBytesPerPixel];
            nint previousBitmap = IconDrawingFuncs.SelectObject(deviceContext, bitmap);
            try
            {
                if (startFill != 0)
                {
                    Array.Fill(pixels, startFill);
                    Marshal.Copy(pixels, 0, bits, pixels.Length);
                }

                bool drawn = IconDrawingFuncs.DrawIconEx(deviceContext, 0, 0, icon, pixelSize, pixelSize, 0, 0, drawFlags);

                // GDI may batch the draw: flush it before reading the DIB's memory directly
                IconDrawingFuncs.GdiFlush();
                if (!drawn)
                {
                    return Array.Empty<byte>();
                }

                Marshal.Copy(bits, pixels, 0, pixels.Length);
                return pixels;
            }
            finally
            {
                IconDrawingFuncs.SelectObject(deviceContext, previousBitmap);
                IconDrawingFuncs.DeleteObject(bitmap);
                IconDrawingFuncs.DeleteDC(deviceContext);
            }
        }

        private static bool HasAnyAlpha (byte[] pixels)
        {
            for (int i = 3; i < pixels.Length; i += kBytesPerPixel)
            {
                if (pixels[i] != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static class IconFuncs
        {
            internal const int kWmGetIcon = 0x7F;
            internal const int kGclpHIcon = -14;
            internal const uint kImageIcon = 1;
            internal const uint kLrLoadFromFile = 0x10;
            internal const uint kLrDefaultSize = 0x40;
            internal const int kIdiApplication = 32512;

            [DllImport("user32.dll", EntryPoint = "SendMessageW")]
            internal static extern nint SendMessage (nint hWnd, int msg, nint wParam, nint lParam);

            [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)]
            internal static extern nint LoadImage (nint hInst, string name, uint type, int cx, int cy, uint fuLoad);

            [DllImport("user32.dll", EntryPoint = "LoadIconW")]
            internal static extern nint LoadIcon (nint hInstance, nint lpIconName);

            [DllImport("shell32.dll", EntryPoint = "ExtractIconExW", CharSet = CharSet.Unicode)]
            internal static extern uint ExtractIconEx (string lpszFile, int nIconIndex, out nint phiconLarge, nint phiconSmall, uint nIcons);

            // 32-bit user32 exports no GetClassLongPtrW: in the 32-bit Windows headers it is a macro over GetClassLongW
            /// <summary>GetClassLongPtrW, through the entry point user32 has in this process's bitness (GetClassLongW in x86)</summary>
            internal static nint GetClassLongPtr (nint hWnd, int nIndex)
                => Environment.Is64BitProcess ? GetClassLongPtr64(hWnd, nIndex) : (nint)GetClassLong32(hWnd, nIndex);

            [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
            private static extern nint GetClassLongPtr64 (nint hWnd, int nIndex);

            [DllImport("user32.dll", EntryPoint = "GetClassLongW")]
            private static extern uint GetClassLong32 (nint hWnd, int nIndex);
        }

        private static class IconDrawingFuncs
        {
            internal const uint kDiMask = 0x1;
            internal const uint kDiNormal = 0x3;
            internal const uint kBiRgb = 0;
            internal const uint kDibRgbColors = 0;

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool DrawIconEx (nint hdc, int xLeft, int yTop, nint hIcon, int cxWidth, int cyWidth, uint istepIfAniCur, nint hbrFlickerFreeDraw, uint diFlags);

            [DllImport("gdi32.dll")]
            internal static extern nint CreateCompatibleDC (nint hdc);

            [DllImport("gdi32.dll")]
            internal static extern nint CreateDIBSection (nint hdc, ref BITMAPINFOHEADER pbmi, uint usage, out nint ppvBits, nint hSection, uint offset);

            [DllImport("gdi32.dll")]
            internal static extern nint SelectObject (nint hdc, nint h);

            [DllImport("gdi32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool DeleteObject (nint ho);

            [DllImport("gdi32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool DeleteDC (nint hdc);

            [DllImport("gdi32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool GdiFlush ();

            /// <summary>
            /// A BITMAPINFO with no color table, which is all a 32 bit BI_RGB DIB section needs
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            internal struct BITMAPINFOHEADER
            {
                public uint biSize;
                public int biWidth;
                public int biHeight;
                public ushort biPlanes;
                public ushort biBitCount;
                public uint biCompression;
                public uint biSizeImage;
                public int biXPelsPerMeter;
                public int biYPelsPerMeter;
                public uint biClrUsed;
                public uint biClrImportant;
            }
        }
    }
}
