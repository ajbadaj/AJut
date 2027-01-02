namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Windows.Threading;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The tray icon's real window, icon and menu, on a WPF thread. Nothing is put in the notification area and no menu is
    /// opened: the calls that would do either go to a stand-in, and every message is sent to the icon's own window alone.
    /// </summary>
    [TestClass]
    public class WindowsTrayShellTests
    {
        [TestMethod]
        public void TheWindow_IsHidden_AndTopLevel_SoItHearsBroadcasts () => StaTestThread.Run(() =>
        {
            var shell = new RealWindowShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();

            // A message-only window is a child of HWND_MESSAGE, and the desktop's top level windows are its other children
            Assert.IsTrue(TestNative.IsWindow(shell.Window));
            Assert.IsFalse(TestNative.IsWindowVisible(shell.Window));
            Assert.AreEqual(TestNative.GetDesktopWindow(), TestNative.GetAncestor(shell.Window, TestNative.kGaParent));
        });

        [TestMethod]
        public void TheTaskbarsOwnMessage_PutsTheIconBack () => StaTestThread.Run(() =>
        {
            var shell = new RealWindowShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            shell.Calls.Clear();

            TestNative.SendMessageW(shell.Window, TestNative.RegisterWindowMessageW("TaskbarCreated"), 0, 0);

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion" }, shell.Calls);
        });

        [TestMethod]
        public void AnEvent_IsRaisedAfterTheMessageThatBroughtIt_OnTheSameThread () => StaTestThread.Run(() =>
        {
            var shell = new RealWindowShell();
            using var icon = new TestTrayIcon(shell);
            int raisedOnThread = 0;
            icon.Activated += (s, e) => raisedOnThread = Environment.CurrentManagedThreadId;
            icon.Show();

            TestNative.SendMessageW(shell.Window, shell.LastEntry.CallbackMessage, 0, (nint)WindowsTrayIconBase.kNinSelect);
            Assert.AreEqual(0, raisedOnThread, "Not while the taskbar's own message is being handled");

            PumpPosted();
            Assert.AreEqual(Environment.CurrentManagedThreadId, raisedOnThread);
        });

        [TestMethod]
        public void Dispose_DestroysTheWindow () => StaTestThread.Run(() =>
        {
            var shell = new RealWindowShell();
            var icon = new TestTrayIcon(shell);
            icon.Show();
            TestNative.SendMessageW(shell.Window, WindowsTrayIconBase.kWmClose, 0, 0);
            Assert.IsTrue(TestNative.IsWindow(shell.Window), "Asked to close from outside, it stays");

            icon.Dispose();

            Assert.IsFalse(TestNative.IsWindow(shell.Window));
        });

        /// <summary>Drawn over white and read back, since what Windows does with the alpha is what is being asked</summary>
        [TestMethod]
        public void AnIcon_DrawsTheImagesOwnColorsAndAlpha ()
        {
            // Solid blue, half transparent red, clear, and solid green
            byte[] pixels =
            {
                255, 0, 0, 255,
                0, 0, 255, 128,
                0, 0, 0, 0,
                0, 255, 0, 255,
            };

            byte[] drawn = DrawOverWhite(new TrayIconImage(2, 2, pixels, isPremultiplied: false));

            AssertPixel(drawn, 0, blue: 255, green: 0, red: 0);
            AssertPixel(drawn, 1, blue: 127, green: 127, red: 255);
            AssertPixel(drawn, 2, blue: 255, green: 255, red: 255);
            AssertPixel(drawn, 3, blue: 0, green: 255, red: 0);
        }

        [TestMethod]
        public void AnIconThatIsAllClear_DrawsNothing_RatherThanABlackSquare ()
        {
            byte[] drawn = DrawOverWhite(new TrayIconImage(2, 2, new byte[2 * 2 * 4], isPremultiplied: false));

            for (int pixel = 0; pixel < 4; ++pixel)
            {
                AssertPixel(drawn, pixel, blue: 255, green: 255, red: 255);
            }
        }

        [TestMethod]
        public void TheAppsIcon_IsAlwaysFound ()
        {
            var shell = new WindowsTrayShell();
            int size = shell.GetIconSize();
            Assert.IsTrue(size >= 16, $"The tray draws icons {size} pixels across");

            nint icon = shell.LoadAppIcon(size);
            Assert.AreNotEqual(IntPtr.Zero, icon);
            shell.DestroyIcon(icon);
        }

        [TestMethod]
        public void TheMenu_IsBuiltWithItsIdsStatesAndSubmenus ()
        {
            var parent = new PopupMenuItem("Snooze");
            parent.Items.Add(new PopupMenuItem("An hour"));
            var model = new WindowsTrayMenu(new[]
            {
                new PopupMenuItem("Open"),
                new PopupMenuItem("Not now") { IsEnabled = false },
                new PopupMenuItem("Sound") { IsCheckable = true, IsChecked = true },
                PopupMenuItem.CreateSeparator(),
                parent,
            });

            nint menu = WindowsTrayShell.BuildMenu(model.Entries);
            try
            {
                Assert.AreEqual(5, TestNative.GetMenuItemCount(menu));
                Assert.AreEqual((uint)model.Entries[0].Id, TestNative.GetMenuItemID(menu, 0));
                Assert.AreEqual(WindowsTrayNative.kMfGrayed, State(menu, 1));
                Assert.AreEqual(WindowsTrayNative.kMfChecked, State(menu, 2));
                Assert.AreEqual(WindowsTrayNative.kMfSeparator, State(menu, 3) & WindowsTrayNative.kMfSeparator);

                nint submenu = TestNative.GetSubMenu(menu, 4);
                Assert.AreEqual(1, TestNative.GetMenuItemCount(submenu));
                Assert.AreEqual((uint)model.Entries[4].Submenu[0].Id, TestNative.GetMenuItemID(submenu, 0));
            }
            finally
            {
                WindowsTrayNative.DestroyMenu(menu);
            }

            static uint State (nint menu, uint position) => TestNative.GetMenuState(menu, position, TestNative.kMfByPosition);
        }

        /// <summary>The size shellapi.h gives the version of this struct that ends in hBalloonIcon</summary>
        [TestMethod]
        public void TheIconStruct_IsTheSizeWindowsExpects ()
        {
            Assert.AreEqual(Environment.Is64BitProcess ? 976 : 956, Marshal.SizeOf<WindowsTrayNative.NOTIFYICONDATAW>());
        }

        // ===========[ Helper Methods ]========================================
        // Everything already posted to this thread, and nothing that comes after
        private static void PumpPosted ()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        private static byte[] DrawOverWhite (TrayIconImage image)
        {
            const uint kDiNormal = 3;

            var shell = new WindowsTrayShell();
            int width = image.PixelWidth;
            int height = image.PixelHeight;
            var header = new WindowsTrayNative.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<WindowsTrayNative.BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
            };

            nint icon = shell.CreateIcon(image);
            Assert.AreNotEqual(IntPtr.Zero, icon);
            nint deviceContext = TestNative.CreateCompatibleDC(IntPtr.Zero);
            nint bitmap = WindowsTrayNative.CreateDIBSection(deviceContext, in header, 0, out nint bits, IntPtr.Zero, 0);
            nint previousBitmap = TestNative.SelectObject(deviceContext, bitmap);
            try
            {
                var pixels = new byte[width * height * 4];
                Array.Fill(pixels, Byte.MaxValue);
                Marshal.Copy(pixels, 0, bits, pixels.Length);

                Assert.IsTrue(TestNative.DrawIconEx(deviceContext, 0, 0, icon, width, height, 0, IntPtr.Zero, kDiNormal));
                TestNative.GdiFlush();
                Marshal.Copy(bits, pixels, 0, pixels.Length);
                return pixels;
            }
            finally
            {
                TestNative.SelectObject(deviceContext, previousBitmap);
                WindowsTrayNative.DeleteObject(bitmap);
                TestNative.DeleteDC(deviceContext);
                shell.DestroyIcon(icon);
            }
        }

        private static void AssertPixel (byte[] pixels, int pixel, int blue, int green, int red)
        {
            const int kRounding = 2;
            int index = pixel * 4;
            Assert.AreEqual(blue, pixels[index], kRounding, $"Blue of pixel {pixel}");
            Assert.AreEqual(green, pixels[index + 1], kRounding, $"Green of pixel {pixel}");
            Assert.AreEqual(red, pixels[index + 2], kRounding, $"Red of pixel {pixel}");
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class TestTrayIcon : WindowsTrayIconBase
        {
            public TestTrayIcon (IWindowsTrayShell shell) : base(shell)
            {
            }
        }

        /// <summary>The real window and icons, with the taskbar and the menu stood in for</summary>
        private sealed class RealWindowShell : IWindowsTrayShell
        {
            private readonly WindowsTrayShell m_real = new WindowsTrayShell();

            public List<string> Calls { get; } = new List<string>();
            public nint Window { get; private set; }
            public WindowsTrayIconEntry LastEntry { get; private set; }

            public uint TaskbarCreatedMessage => m_real.TaskbarCreatedMessage;
            public long TickCount => m_real.TickCount;

            public nint CreateMessageWindow (WindowsTrayMessageHandler handler)
            {
                this.Window = m_real.CreateMessageWindow(handler);
                return this.Window;
            }

            public void DestroyMessageWindow (nint window) => m_real.DestroyMessageWindow(window);
            public void PostToWindow (nint window, uint message, nint wParam, nint lParam) => m_real.PostToWindow(window, message, wParam, lParam);
            public int GetIconSize () => m_real.GetIconSize();
            public nint CreateIcon (TrayIconImage image) => m_real.CreateIcon(image);
            public nint LoadAppIcon (int size) => m_real.LoadAppIcon(size);
            public nint CreateBadgedIcon (nint icon, int size, WindowsTrayBadge badge) => m_real.CreateBadgedIcon(icon, size, badge);
            public void DestroyIcon (nint icon) => m_real.DestroyIcon(icon);

            public bool Add (in WindowsTrayIconEntry entry) => this.Take("Add", entry);
            public bool SetVersion (in WindowsTrayIconEntry entry) => this.Take("SetVersion", entry);
            public bool Modify (in WindowsTrayIconEntry entry) => this.Take("Modify", entry);
            public bool Delete (in WindowsTrayIconEntry entry) => this.Take("Delete", entry);
            public int ShowMenu (nint window, IReadOnlyList<WindowsTrayMenu.Entry> entries, int x, int y) => 0;

            private bool Take (string call, in WindowsTrayIconEntry entry)
            {
                this.Calls.Add(call);
                this.LastEntry = entry;
                return true;
            }
        }

        private static class TestNative
        {
            public const uint kGaParent = 1;
            public const uint kMfByPosition = 0x0400;

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsWindow (nint window);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool IsWindowVisible (nint window);

            [DllImport("user32.dll")]
            public static extern nint GetAncestor (nint window, uint which);

            [DllImport("user32.dll")]
            public static extern nint GetDesktopWindow ();

            [DllImport("user32.dll")]
            public static extern nint SendMessageW (nint window, uint message, nint wParam, nint lParam);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern uint RegisterWindowMessageW (string name);

            [DllImport("user32.dll")]
            public static extern int GetMenuItemCount (nint menu);

            [DllImport("user32.dll")]
            public static extern uint GetMenuItemID (nint menu, int position);

            [DllImport("user32.dll")]
            public static extern uint GetMenuState (nint menu, uint item, uint flags);

            [DllImport("user32.dll")]
            public static extern nint GetSubMenu (nint menu, int position);

            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool DrawIconEx (nint deviceContext, int x, int y, nint icon, int width, int height, uint step, nint brush, uint flags);

            [DllImport("gdi32.dll")]
            public static extern nint CreateCompatibleDC (nint deviceContext);

            [DllImport("gdi32.dll")]
            public static extern nint SelectObject (nint deviceContext, nint gdiObject);

            [DllImport("gdi32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool DeleteDC (nint deviceContext);

            [DllImport("gdi32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool GdiFlush ();
        }
    }
}
