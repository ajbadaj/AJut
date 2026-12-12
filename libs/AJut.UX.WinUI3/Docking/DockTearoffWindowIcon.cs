namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.InteropServices;
    using Microsoft.UI;
    using Microsoft.UI.Xaml;

    /// <summary>
    /// Where a WinUI3 tearoff window's icon comes from: the docking manager's tearoff icon path when it loads, else the root
    /// window's icon, else the app's own icon, so no tearoff is left without one
    /// </summary>
    internal static class DockTearoffWindowIcon
    {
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
    }
}
