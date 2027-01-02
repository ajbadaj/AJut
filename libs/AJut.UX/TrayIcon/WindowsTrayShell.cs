namespace AJut.UX
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using System.Runtime.Versioning;
    using Native = WindowsTrayNative;

    /// <summary>The real <see cref="IWindowsTrayShell"/>: the notification area, through Win32</summary>
    [SupportedOSPlatform("windows")]
    internal sealed unsafe class WindowsTrayShell : IWindowsTrayShell
    {
        private const string kWindowClassName = "AJut.TrayIcon.Window";
        private const string kTaskbarCreatedMessageName = "TaskbarCreated";
        private const int kBitsPerPixel = 32;
        private const int kBytesPerPixel = 4;

        // What each window hands its messages to, for the window procedure, which only gets the handle. A window is in here
        //  only from just after it is made until its destruction starts.
        private static readonly ConcurrentDictionary<nint, WindowsTrayMessageHandler> g_handlers = new ConcurrentDictionary<nint, WindowsTrayMessageHandler>();
        private static readonly object g_windowClassLock = new object();
        private static ushort g_windowClassAtom;

        // ===========[ Properties ]============================================
        public uint TaskbarCreatedMessage { get; } = Native.RegisterWindowMessageW(kTaskbarCreatedMessageName);
        public long TickCount => Environment.TickCount64;

        // ===========[ IWindowsTrayShell Implementations ]=====================
        public nint CreateMessageWindow (WindowsTrayMessageHandler handler)
        {
            // Never shown, and a popup with no parent, which makes it a top level window: see WindowsTrayIconBase for why
            nint window = Native.CreateWindowExW(
                Native.kWsExToolWindow,
                EnsureWindowClass(),
                IntPtr.Zero,
                Native.kWsPopup,
                0,
                0,
                0,
                0,
                IntPtr.Zero,
                IntPtr.Zero,
                Native.GetModuleHandleW(IntPtr.Zero),
                IntPtr.Zero
            );

            if (window == IntPtr.Zero)
            {
                Logger.LogError($"[TRAY-ICON] Could not make the tray icon's window (error {Marshal.GetLastPInvokeError()})");
                return IntPtr.Zero;
            }

            g_handlers[window] = handler;

            // An app running as administrator isn't sent messages by one that isn't, Explorer for one, unless it lets them in
            Native.ChangeWindowMessageFilterEx(window, this.TaskbarCreatedMessage, Native.kMsgfltAllow, IntPtr.Zero);
            return window;
        }

        public void DestroyMessageWindow (nint window)
        {
            g_handlers.TryRemove(window, out _);
            Native.DestroyWindow(window);
        }

        public void PostToWindow (nint window, uint message, nint wParam, nint lParam)
        {
            Native.PostMessageW(window, message, wParam, lParam);
        }

        public int GetIconSize ()
        {
            const uint kDefaultDpi = 96;

            // The notification area is on the primary monitor's taskbar, so its scale is the one that counts. A thread that
            //  isn't per monitor aware is told the scale it started with, whatever it is now.
            nint previousContext = Native.SetThreadDpiAwarenessContext(Native.kDpiAwarenessContextPerMonitorAwareV2);
            try
            {
                nint monitor = Native.MonitorFromPoint(default, Native.kMonitorDefaultToPrimary);
                if (Native.GetDpiForMonitor(monitor, Native.kMdtEffectiveDpi, out uint dpi, out _) != 0)
                {
                    dpi = kDefaultDpi;
                }

                return Native.GetSystemMetricsForDpi(Native.kSmCxSmallIcon, dpi);
            }
            finally
            {
                RestoreDpiContext(previousContext);
            }
        }

        public nint CreateIcon (TrayIconImage image)
        {
            int width = image.PixelWidth;
            int height = image.PixelHeight;
            ReadOnlySpan<byte> pixels = image.Pixels.Span;

            // An icon's color bitmap holds straight alpha, the way TrayIconImage does. A negative height puts the first row at the top.
            var header = new Native.BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(Native.BITMAPINFOHEADER),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = kBitsPerPixel,
            };

            nint color = Native.CreateDIBSection(IntPtr.Zero, in header, 0, out nint bits, IntPtr.Zero, 0);
            if (color == IntPtr.Zero)
            {
                Logger.LogError($"[TRAY-ICON] Could not make a {width} by {height} bitmap for the tray icon");
                return IntPtr.Zero;
            }

            pixels.CopyTo(new Span<byte>((void*)bits, pixels.Length));

            byte[] maskBits = BuildMask(pixels, width, height);
            nint mask = Native.CreateBitmap(width, height, 1, 1, in maskBits[0]);
            try
            {
                var info = new Native.ICONINFO { fIcon = 1, hbmMask = mask, hbmColor = color };
                nint icon = Native.CreateIconIndirect(in info);
                if (icon == IntPtr.Zero)
                {
                    Logger.LogError($"[TRAY-ICON] Could not make the tray icon (error {Marshal.GetLastPInvokeError()})");
                }

                return icon;
            }
            finally
            {
                // The icon has copies of both
                Native.DeleteObject(color);
                Native.DeleteObject(mask);
            }
        }

        public nint LoadAppIcon (int size)
        {
            if ((Environment.ProcessPath != null)
                && (Native.PrivateExtractIconsW(Environment.ProcessPath, 0, size, size, out nint icon, out _, 1, 0) == 1)
                && (icon != IntPtr.Zero))
            {
                return icon;
            }

            // Windows' own icons are shared and never destroyed, so a copy is given, which is
            return Native.CopyIcon(Native.LoadIconW(IntPtr.Zero, Native.kIdiApplication));
        }

        public void DestroyIcon (nint icon) => Native.DestroyIcon(icon);

        public nint CreateBadgedIcon (nint icon, int size, WindowsTrayBadge badge)
        {
            byte[]? pixels = DrawToPixels(size, deviceContext => Native.DrawIconEx(deviceContext, 0, 0, icon, size, size, 0, IntPtr.Zero, Native.kDiNormal));
            byte[]? text = TrayBadge.BuildPixelText(badge.Text, size) ?? DrawBadgeText(size, badge.Text);
            if ((pixels == null) || (text == null))
            {
                Logger.LogError("[TRAY-ICON] Could not draw the tray icon's badge");
                return IntPtr.Zero;
            }

            if (!HasAlpha(pixels))
            {
                AddAlphaFromMask(pixels, icon, size);
            }

            TrayBadge.Draw(pixels, size, text, badge.Color, badge.TextColor);
            return this.CreateIcon(new TrayIconImage(size, size, pixels, isPremultiplied: true));
        }

        public bool Add (in WindowsTrayIconEntry entry) => Notify(Native.kNimAdd, entry);
        public bool SetVersion (in WindowsTrayIconEntry entry) => Notify(Native.kNimSetVersion, entry);
        public bool Modify (in WindowsTrayIconEntry entry) => Notify(Native.kNimModify, entry);
        public bool Delete (in WindowsTrayIconEntry entry) => Notify(Native.kNimDelete, entry);

        public int ShowMenu (nint window, IReadOnlyList<WindowsTrayMenu.Entry> entries, int x, int y)
        {
            nint menu = BuildMenu(entries);

            // The taskbar gives the point in real pixels, so the menu is placed by a thread that counts in them. The windows
            //  the menu's message loop runs in the meantime each keep their own awareness.
            nint previousContext = Native.SetThreadDpiAwarenessContext(Native.kDpiAwarenessContextPerMonitorAwareV2);
            try
            {
                // Both of these are TrackPopupMenuEx's own instructions for a notification icon. Without the window in the
                //  foreground the menu stays open when the user clicks somewhere else, and without a message to it afterward
                //  the next menu closes as soon as it opens.
                // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-trackpopupmenuex#remarks
                Native.SetForegroundWindow(window);
                uint flags = Native.kTpmReturnCommand | Native.kTpmNoNotify | Native.kTpmRightButton | Native.kTpmBottomAlign;
                if (Native.GetSystemMetrics(Native.kSmMenuDropAlignment) != 0)
                {
                    flags |= Native.kTpmRightAlign;
                }

                int picked = Native.TrackPopupMenuEx(menu, flags, x, y, window, IntPtr.Zero);
                Native.PostMessageW(window, Native.kWmNull, 0, 0);
                return picked;
            }
            finally
            {
                RestoreDpiContext(previousContext);
                Native.DestroyMenu(menu);
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// A Win32 menu of <paramref name="entries"/>, submenus and all. Destroying it destroys its submenus.
        /// </summary>
        internal static nint BuildMenu (IReadOnlyList<WindowsTrayMenu.Entry> entries)
        {
            nint menu = Native.CreatePopupMenu();
            foreach (WindowsTrayMenu.Entry entry in entries)
            {
                if (entry.IsSeparator)
                {
                    Native.AppendMenuW(menu, Native.kMfSeparator, 0, null);
                    continue;
                }

                uint flags = (entry.IsEnabled ? 0 : Native.kMfGrayed) | (entry.IsChecked ? Native.kMfChecked : 0);
                if (entry.Submenu != null)
                {
                    Native.AppendMenuW(menu, flags | Native.kMfPopup, (nuint)BuildMenu(entry.Submenu), entry.Text);
                }
                else
                {
                    Native.AppendMenuW(menu, flags, (nuint)entry.Id, entry.Text);
                }
            }

            return menu;
        }

        private static bool Notify (uint message, in WindowsTrayIconEntry entry)
        {
            var data = new Native.NOTIFYICONDATAW
            {
                cbSize = (uint)sizeof(Native.NOTIFYICONDATAW),
                hWnd = entry.Window,
                uID = entry.Id,
                uFlags = Native.kNifMessage | Native.kNifIcon | Native.kNifTip | Native.kNifShowTip,
                uCallbackMessage = entry.CallbackMessage,
                hIcon = entry.Icon,
                uVersion = Native.kNotifyIconVersion4,
            };

            // The struct starts as zeros, so what comes after the text is its null
            entry.ToolTip.AsSpan().CopyTo(new Span<char>(data.szTip, Native.kToolTipCapacity - 1));
            return Native.Shell_NotifyIconW(message, in data);
        }

        // What drawing leaves in a square bitmap that starts out black and clear, as blue, green, red and alpha. Null when it
        //  can't be made.
        private static byte[]? DrawToPixels (int size, Action<nint> draw)
        {
            var header = new Native.BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(Native.BITMAPINFOHEADER),
                biWidth = size,
                biHeight = -size,
                biPlanes = 1,
                biBitCount = kBitsPerPixel,
            };

            nint deviceContext = Native.CreateCompatibleDC(IntPtr.Zero);
            nint bitmap = Native.CreateDIBSection(IntPtr.Zero, in header, 0, out nint bits, IntPtr.Zero, 0);
            try
            {
                if ((deviceContext == IntPtr.Zero) || (bitmap == IntPtr.Zero))
                {
                    return null;
                }

                nint previousBitmap = Native.SelectObject(deviceContext, bitmap);
                draw(deviceContext);

                // Windows may still have some of the drawing queued
                Native.GdiFlush();
                byte[] pixels = new ReadOnlySpan<byte>((void*)bits, size * size * kBytesPerPixel).ToArray();
                Native.SelectObject(deviceContext, previousBitmap);
                return pixels;
            }
            finally
            {
                Native.DeleteObject(bitmap);
                Native.DeleteDC(deviceContext);
            }
        }

        // How much of each pixel the text covers, a byte each. Null when it can't be drawn.
        private static byte[]? DrawBadgeText (int size, string text)
        {
            byte[]? pixels = DrawToPixels(size, deviceContext => DrawBadgeText(deviceContext, size, text));
            if (pixels == null)
            {
                return null;
            }

            // White text on black, so any one of its colors says how much it covers
            var coverage = new byte[size * size];
            for (int index = 0; index < coverage.Length; ++index)
            {
                coverage[index] = pixels[index * kBytesPerPixel];
            }

            return coverage;
        }

        private static void DrawBadgeText (nint deviceContext, int size, string text)
        {
            const string kFontName = "Segoe UI";
            const uint kWhite = 0xFFFFFF;

            // A negative height is the font's em, where a positive one would count the room above its characters too. Smoothed
            //  in gray rather than with ClearType, whose colored edges are made for one background.
            nint font = Native.CreateFontW(
                -TrayBadge.GetTextEmSize(size),
                0,
                0,
                0,
                Native.kFwBold,
                0,
                0,
                0,
                0,
                0,
                0,
                Native.kAntialiasedQuality,
                0,
                kFontName
            );

            nint previousFont = Native.SelectObject(deviceContext, font);
            Native.SetBkMode(deviceContext, Native.kTransparent);
            Native.SetTextColor(deviceContext, kWhite);
            Native.TextOutW(deviceContext, 0, 0, text, text.Length);
            Native.SelectObject(deviceContext, previousFont);
            Native.DeleteObject(font);
        }

        private static bool HasAlpha (byte[] pixels)
        {
            const int kAlphaOffset = 3;
            for (int index = kAlphaOffset; index < pixels.Length; index += kBytesPerPixel)
            {
                if (pixels[index] != 0)
                {
                    return true;
                }
            }

            return false;
        }

        // An icon with no alpha of its own, as old ones are, says what is clear with its mask: white there, black elsewhere
        private static void AddAlphaFromMask (byte[] pixels, nint icon, int size)
        {
            const int kAlphaOffset = 3;
            byte[]? mask = DrawToPixels(size, deviceContext => Native.DrawIconEx(deviceContext, 0, 0, icon, size, size, 0, IntPtr.Zero, Native.kDiMask));
            for (int index = 0; index < pixels.Length; index += kBytesPerPixel)
            {
                pixels[index + kAlphaOffset] = ((mask == null) || (mask[index] == 0)) ? Byte.MaxValue : (byte)0;
            }
        }

        // One bit a pixel, each row padded to 16 bits, set where the pixel is clear. Windows goes by the color bitmap's alpha
        //  and ignores this, except in an image that is clear all over: it takes one with no alpha anywhere for one that was
        //  never given any, and draws it by the mask.
        private static byte[] BuildMask (ReadOnlySpan<byte> pixels, int width, int height)
        {
            const int kAlphaOffset = 3;
            const int kRowAlignmentBits = 16;
            const int kBitsPerByte = 8;
            const int kFirstPixelBit = 0x80;

            int stride = ((width + kRowAlignmentBits - 1) / kRowAlignmentBits) * (kRowAlignmentBits / kBitsPerByte);
            var mask = new byte[stride * height];
            for (int y = 0; y < height; ++y)
            {
                for (int x = 0; x < width; ++x)
                {
                    if (pixels[(((y * width) + x) * kBytesPerPixel) + kAlphaOffset] == 0)
                    {
                        mask[(y * stride) + (x / kBitsPerByte)] |= (byte)(kFirstPixelBit >> (x % kBitsPerByte));
                    }
                }
            }

            return mask;
        }

        private static void RestoreDpiContext (nint previousContext)
        {
            if (previousContext != IntPtr.Zero)
            {
                Native.SetThreadDpiAwarenessContext(previousContext);
            }
        }

        private static nint EnsureWindowClass ()
        {
            lock (g_windowClassLock)
            {
                if (g_windowClassAtom != 0)
                {
                    return g_windowClassAtom;
                }

                fixed (char* className = kWindowClassName)
                {
                    var windowClass = new Native.WNDCLASSEXW
                    {
                        cbSize = (uint)sizeof(Native.WNDCLASSEXW),
                        lpfnWndProc = (nint)(delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nint>)&WindowProcedure,
                        hInstance = Native.GetModuleHandleW(IntPtr.Zero),
                        lpszClassName = (nint)className,
                    };

                    g_windowClassAtom = Native.RegisterClassExW(in windowClass);
                }

                if (g_windowClassAtom == 0)
                {
                    Logger.LogError($"[TRAY-ICON] Could not register the tray icon's window class (error {Marshal.GetLastPInvokeError()})");
                }

                return g_windowClassAtom;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static nint WindowProcedure (nint window, uint message, nint wParam, nint lParam)
        {
            if (g_handlers.TryGetValue(window, out WindowsTrayMessageHandler? handler))
            {
                // Nothing may be thrown back across into Windows from here. What an app's own handlers throw never gets this
                //  far (see WindowsTrayIconBase), so this is only ever a fault in the icon itself.
                try
                {
                    if (handler(message, wParam, lParam))
                    {
                        return IntPtr.Zero;
                    }
                }
                catch (Exception exc)
                {
                    Logger.LogError("[TRAY-ICON] The tray icon failed handling a window message", exc);
                    return IntPtr.Zero;
                }
            }

            return Native.DefWindowProcW(window, message, wParam, lParam);
        }
    }
}
