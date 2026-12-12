namespace AJut.UX.Docking
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Windows;
    using System.Windows.Interop;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;

    /// <summary>
    /// Where a WPF tearoff window's icon comes from: the docking manager's tearoff icon path when it loads, else the root
    /// window's icon, else the app's own icon, so no tearoff is left without one
    /// </summary>
    internal static class DockTearoffWindowIcon
    {
        private static ImageSource g_appIcon;

        /// <summary>
        /// Loads the icon at <paramref name="iconPath"/>: a file path (relative to the app's folder when not rooted), or any
        /// URI WPF can decode an image from, such as a pack URI. Null when the path is empty or nothing loads from it.
        /// </summary>
        public static ImageSource Load (string iconPath)
        {
            if (string.IsNullOrWhiteSpace(iconPath))
            {
                return null;
            }

            Uri uri = Uri.TryCreate(iconPath, UriKind.Absolute, out Uri absolute)
                ? absolute
                : new Uri(Path.Combine(AppContext.BaseDirectory, iconPath));

            if (uri.IsFile && !File.Exists(uri.LocalPath))
            {
                Logger.LogInfo($"[WARNING] Docking: tearoff window icon '{iconPath}' does not exist, the root window's icon is used instead");
                return null;
            }

            // The decoder is the only thing that can say whether a file or a pack resource is an image it reads, and it says
            //  so by throwing
            try
            {
                BitmapFrame icon = BitmapFrame.Create(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                icon.Freeze();
                return icon;
            }
            catch (Exception exc) when (exc is IOException or NotSupportedException or FileFormatException or ArgumentException)
            {
                Logger.LogInfo($"[WARNING] Docking: tearoff window icon '{iconPath}' could not be loaded ({exc.Message}), the root window's icon is used instead");
                return null;
            }
        }

        /// <summary>
        /// The app's own icon: the first icon in the process's exe, or Windows' generic application icon when the exe has
        /// none. A window whose Icon is null shows nothing of its own (WM_GETICON gives no icon), so this is the last fallback.
        /// </summary>
        public static ImageSource AppIcon ()
        {
            if (g_appIcon != null)
            {
                return g_appIcon;
            }

            // CreateBitmapSourceFromHIcon copies the icon's pixels, so the extracted icon is destroyed once it is copied. The
            //  generic application icon is a shared system icon, which is never destroyed.
            nint extracted = 0;
            if (Environment.ProcessPath != null)
            {
                IconFuncs.ExtractIconEx(Environment.ProcessPath, 0, out extracted, IntPtr.Zero, 1);
            }

            nint iconHandle = extracted != 0 ? extracted : IconFuncs.LoadIcon(IntPtr.Zero, IconFuncs.kIdiApplication);
            BitmapSource appIcon = Imaging.CreateBitmapSourceFromHIcon(
                iconHandle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions()
            );
            appIcon.Freeze();
            if (extracted != 0)
            {
                IconFuncs.DestroyIcon(extracted);
            }

            g_appIcon = appIcon;
            return g_appIcon;
        }

        private static class IconFuncs
        {
            internal const int kIdiApplication = 32512;

            [DllImport("shell32.dll", EntryPoint = "ExtractIconExW", CharSet = CharSet.Unicode)]
            internal static extern uint ExtractIconEx (string lpszFile, int nIconIndex, out nint phiconLarge, nint phiconSmall, uint nIcons);

            [DllImport("user32.dll", EntryPoint = "LoadIconW")]
            internal static extern nint LoadIcon (nint hInstance, nint lpIconName);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool DestroyIcon (nint hIcon);
        }
    }
}
