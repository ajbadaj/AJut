namespace AJut.UX
{
    using System.Runtime.InteropServices;
    using System.Runtime.Versioning;

    /// <summary>
    /// The Win32 calls behind <see cref="WindowsTrayShell"/>: the notification area icon, the hidden window its events come
    /// to, making icons, and the system's popup menu
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static partial class WindowsTrayNative
    {
        // ===========[ Shell_NotifyIcon ]======================================
        public const uint kNimAdd = 0;
        public const uint kNimModify = 1;
        public const uint kNimDelete = 2;
        public const uint kNimSetVersion = 4;

        public const uint kNifMessage = 0x01;
        public const uint kNifIcon = 0x02;
        public const uint kNifTip = 0x04;

        /// <summary>Shows the ordinary tooltip, which version 4 otherwise leaves for the app to draw</summary>
        public const uint kNifShowTip = 0x80;

        public const uint kNotifyIconVersion4 = 4;

        /// <summary>The characters in a NOTIFYICONDATAW's tooltip, its null included</summary>
        public const int kToolTipCapacity = 128;

        // ===========[ Windows and messages ]==================================
        public const uint kWmNull = 0x0000;
        public const uint kWsPopup = 0x80000000;
        public const uint kWsExToolWindow = 0x00000080;
        public const uint kMsgfltAllow = 1;

        // ===========[ Menus ]=================================================
        public const uint kMfGrayed = 0x0001;
        public const uint kMfChecked = 0x0008;
        public const uint kMfPopup = 0x0010;
        public const uint kMfSeparator = 0x0800;

        public const uint kTpmRightButton = 0x0002;
        public const uint kTpmRightAlign = 0x0008;
        public const uint kTpmBottomAlign = 0x0020;
        public const uint kTpmNoNotify = 0x0080;
        public const uint kTpmReturnCommand = 0x0100;

        // ===========[ Metrics, DPI and icons ]================================
        public const int kSmCxSmallIcon = 49;
        public const int kSmMenuDropAlignment = 40;
        public const uint kMonitorDefaultToPrimary = 1;
        public const int kMdtEffectiveDpi = 0;
        public const int kIdiApplication = 32512;
        public const uint kDiMask = 0x0001;
        public const uint kDiNormal = 0x0003;

        // ===========[ Text ]==================================================
        public const int kTransparent = 1;
        public const int kFwBold = 700;
        public const uint kAntialiasedQuality = 4;

        /// <summary>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2, a pseudo handle</summary>
        public static readonly nint kDpiAwarenessContextPerMonitorAwareV2 = -4;

        // ===========[ shell32 ]===============================================
        [LibraryImport("shell32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool Shell_NotifyIconW (uint message, in NOTIFYICONDATAW data);

        // ===========[ user32 ]================================================
        [LibraryImport("user32.dll", SetLastError = true)]
        public static partial ushort RegisterClassExW (in WNDCLASSEXW windowClass);

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        public static partial uint RegisterWindowMessageW (string name);

        [LibraryImport("user32.dll", SetLastError = true)]
        public static partial nint CreateWindowExW (uint exStyle, nint classAtom, nint windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DestroyWindow (nint window);

        [LibraryImport("user32.dll")]
        public static partial nint DefWindowProcW (nint window, uint message, nint wParam, nint lParam);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool PostMessageW (nint window, uint message, nint wParam, nint lParam);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool ChangeWindowMessageFilterEx (nint window, uint message, uint action, nint changeInfo);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetForegroundWindow (nint window);

        [LibraryImport("user32.dll")]
        public static partial nint CreatePopupMenu ();

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool AppendMenuW (nint menu, uint flags, nuint idOrSubmenu, string? text);

        [LibraryImport("user32.dll")]
        public static partial int TrackPopupMenuEx (nint menu, uint flags, int x, int y, nint window, nint excluded);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DestroyMenu (nint menu);

        [LibraryImport("user32.dll")]
        public static partial int GetSystemMetrics (int index);

        [LibraryImport("user32.dll")]
        public static partial int GetSystemMetricsForDpi (int index, uint dpi);

        [LibraryImport("user32.dll")]
        public static partial nint SetThreadDpiAwarenessContext (nint dpiContext);

        [LibraryImport("user32.dll")]
        public static partial nint MonitorFromPoint (POINT point, uint flags);

        [LibraryImport("user32.dll", SetLastError = true)]
        public static partial nint CreateIconIndirect (in ICONINFO info);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DestroyIcon (nint icon);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DrawIconEx (nint deviceContext, int x, int y, nint icon, int width, int height, uint step, nint flickerFreeBrush, uint flags);

        [LibraryImport("user32.dll")]
        public static partial nint LoadIconW (nint instance, nint iconId);

        [LibraryImport("user32.dll")]
        public static partial nint CopyIcon (nint icon);

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        public static partial uint PrivateExtractIconsW (string file, int index, int width, int height, out nint icon, out uint iconId, uint count, uint flags);

        // ===========[ shcore, gdi32 and kernel32 ]============================
        [LibraryImport("shcore.dll")]
        public static partial int GetDpiForMonitor (nint monitor, int dpiType, out uint dpiX, out uint dpiY);

        [LibraryImport("gdi32.dll")]
        public static partial nint CreateDIBSection (nint deviceContext, in BITMAPINFOHEADER header, uint usage, out nint bits, nint section, uint offset);

        [LibraryImport("gdi32.dll")]
        public static partial nint CreateCompatibleDC (nint deviceContext);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DeleteDC (nint deviceContext);

        [LibraryImport("gdi32.dll")]
        public static partial nint SelectObject (nint deviceContext, nint gdiObject);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GdiFlush ();

        [LibraryImport("gdi32.dll")]
        public static partial uint SetTextColor (nint deviceContext, uint color);

        [LibraryImport("gdi32.dll")]
        public static partial int SetBkMode (nint deviceContext, int mode);

        [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool TextOutW (nint deviceContext, int x, int y, string text, int length);

        [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
        public static partial nint CreateFontW (int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string faceName);

        [LibraryImport("gdi32.dll")]
        public static partial nint CreateBitmap (int width, int height, uint planes, uint bitsPerPixel, in byte bits);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DeleteObject (nint gdiObject);

        [LibraryImport("kernel32.dll")]
        public static partial nint GetModuleHandleW (nint moduleName);

        // ===========[ Subclasses/structs ]====================================
        [StructLayout(LayoutKind.Sequential)]
        public unsafe struct NOTIFYICONDATAW
        {
            public uint cbSize;
            public nint hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public nint hIcon;
            public fixed char szTip[kToolTipCapacity];
            public uint dwState;
            public uint dwStateMask;
            public fixed char szInfo[256];

            /// <summary>A union with uTimeout, which only versions of Windows before Vista read</summary>
            public uint uVersion;
            public fixed char szInfoTitle[64];
            public uint dwInfoFlags;
            public Guid guidItem;
            public nint hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public nint lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public nint hInstance;
            public nint hIcon;
            public nint hCursor;
            public nint hbrBackground;
            public nint lpszMenuName;
            public nint lpszClassName;
            public nint hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ICONINFO
        {
            /// <summary>1 for an icon, 0 for a cursor</summary>
            public int fIcon;
            public uint xHotspot;
            public uint yHotspot;
            public nint hbmMask;
            public nint hbmColor;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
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
