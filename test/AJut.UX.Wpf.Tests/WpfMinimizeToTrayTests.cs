namespace AJut.UX.Tests
{
    using System;
    using System.Runtime.InteropServices;
    using System.Windows;
    using System.Windows.Interop;
    using AJut.UX.AttachedProperties;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Which ways of closing a window <see cref="WindowXTA.CloseMinimizesToTrayProperty"/> takes over, and which still close it. Each
    /// sends a real window the messages Windows does. The windows have handles and are never shown.
    /// </summary>
    [TestClass]
    public class WpfMinimizeToTrayTests
    {
        private const uint kWmClose = 0x0010;
        private const uint kWmQueryEndSession = 0x0011;
        private const uint kWmEndSession = 0x0016;
        private const uint kWmSysCommand = 0x0112;
        private const nint kScClose = 0xF060;

        // What the Restart Manager puts in lParam
        private const nint kEndSessionCloseApp = 1;

        // The low four bits are Windows' own, and a click on the close button does set some of them
        [TestMethod]
        [DataRow(0)]
        [DataRow(3)]
        public void WpfCloseMinimizesToTray_UserCloses_WindowStaysAndClosingIsNotRaised (int lowBits)
        {
            TestWithWindow(true, (window, closes) =>
            {
                Send(window, kWmSysCommand, kScClose | lowBits, 0);

                Assert.AreEqual(0, closes.ClosingCount);
                Assert.AreEqual(0, closes.ClosedCount);
            });
        }

        [TestMethod]
        public void WpfCloseMinimizesToTray_AnInstallerClosesTheApp_WindowCloses ()
        {
            TestWithWindow(true, (window, closes) =>
            {
                Assert.AreNotEqual(0, Send(window, kWmQueryEndSession, 0, kEndSessionCloseApp), "The window agrees to the session ending");
                Send(window, kWmEndSession, 1, kEndSessionCloseApp);
                Send(window, kWmClose, 0, 0);

                Assert.AreEqual(1, closes.ClosedCount);
            });
        }

        [TestMethod]
        public void WpfCloseMinimizesToTray_AppCallsClose_WindowCloses ()
        {
            TestWithWindow(true, (window, closes) =>
            {
                window.Close();
                Assert.AreEqual(1, closes.ClosedCount);
            });
        }

        [TestMethod]
        public void WpfCloseMinimizesToTray_TurnedOffAgain_UserClosesTheWindow ()
        {
            TestWithWindow(true, (window, closes) =>
            {
                WindowXTA.SetCloseMinimizesToTray(window, false);
                Send(window, kWmSysCommand, kScClose, 0);
                Assert.AreEqual(1, closes.ClosedCount);
            });
        }

        // The way it is set in a window's XAML, before there is a handle to watch
        [TestMethod]
        public void WpfCloseMinimizesToTray_SetBeforeTheWindowHasAHandle_StillTakesOver ()
        {
            TestWithWindow(false, (window, closes) =>
            {
                Send(window, kWmSysCommand, kScClose, 0);
                Assert.AreEqual(0, closes.ClosedCount);
            });
        }

        [TestMethod]
        [DataRow(eCloseWithNoTrayIcon.ClosesWindow, 1)]
        [DataRow(eCloseWithNoTrayIcon.MinimizesToTrayAnyway, 0)]
        public void WpfCloseMinimizesToTray_NoTrayIconShown_FollowsCloseWithNoTrayIcon (eCloseWithNoTrayIcon closeWithNoTrayIcon, int expectedCloses)
        {
            TestWithWindow(true, false, (window, closes) =>
            {
                WindowXTA.SetCloseWithNoTrayIcon(window, closeWithNoTrayIcon);
                Send(window, kWmSysCommand, kScClose, 0);

                Assert.AreEqual(expectedCloses, closes.ClosingCount);
                Assert.AreEqual(expectedCloses, closes.ClosedCount);
            });
        }

        // The strip's close button closes the window itself, with no message sent
        [TestMethod]
        [DataRow(true, true, 0)]
        [DataRow(true, false, 1)]
        [DataRow(false, true, 1)]
        public void WpfWindowChromeButtonStrip_CloseButton_FollowsCloseMinimizesToTray (bool closeMinimizesToTray, bool showTrayIcon, int expectedCloses)
        {
            TestWithWindow(true, showTrayIcon, (window, closes) =>
            {
                var strip = new WindowChromeButtonStrip();
                window.Content = strip;
                strip.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                WindowXTA.SetCloseMinimizesToTray(window, closeMinimizesToTray);

                SystemCommands.CloseWindowCommand.Execute(null, strip);

                Assert.AreEqual(expectedCloses, closes.ClosedCount);
            });
        }

        // Close in the taskbar's menu can be picked for a window that is minimized. The one test here that shows its window.
        [TestMethod]
        public void WpfMinimizeToTray_WhileMinimized_IsNotMinimizedWhenShownAgain ()
        {
            StaTestThread.Run(() =>
            {
                const double kOffScreen = -20000.0;
                var window = new Window { Left = kOffScreen, Top = kOffScreen, Width = 200, Height = 100, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false };
                window.Show();
                window.WindowState = WindowState.Minimized;
                StaTestThread.PumpDispatcher();
                window.MinimizeToTray();
                Assert.IsTrue(window.IsMinimizedToTray());

                // Windows restores a window in answer to a message, so it can take more than one turn
                const int kMostTurns = 100;
                window.Show();
                for (int turn = 0; (turn < kMostTurns) && (window.WindowState == WindowState.Minimized); ++turn)
                {
                    StaTestThread.PumpDispatcher();
                }

                WindowState state = window.WindowState;
                window.Close();
                Assert.AreEqual(WindowState.Normal, state);
            });
        }

        // ===========[ Helper Methods ]========================================
        private static void TestWithWindow (bool setOnceThereIsAHandle, Action<Window, CloseCounter> test)
        {
            TestWithWindow(setOnceThereIsAHandle, true, test);
        }

        private static void TestWithWindow (bool setOnceThereIsAHandle, bool showTrayIcon, Action<Window, CloseCounter> test)
        {
            StaTestThread.Run(() =>
            {
                using var trayIcon = new StandInTrayIcon();
                if (showTrayIcon)
                {
                    trayIcon.Show();
                }

                // An Application another test made would shut down with the last window this one closes
                if (Application.Current != null)
                {
                    Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                }

                var window = new Window();
                var closes = new CloseCounter(window);
                if (!setOnceThereIsAHandle)
                {
                    WindowXTA.SetCloseMinimizesToTray(window, true);
                }

                new WindowInteropHelper(window).EnsureHandle();
                if (setOnceThereIsAHandle)
                {
                    WindowXTA.SetCloseMinimizesToTray(window, true);
                }

                test(window, closes);
                if (closes.ClosedCount == 0)
                {
                    window.Close();
                }
            });
        }

        private static nint Send (Window window, uint message, nint wParam, nint lParam)
        {
            return NativeMethods.SendMessageW(new WindowInteropHelper(window).Handle, message, wParam, lParam);
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class CloseCounter
        {
            public CloseCounter (Window window)
            {
                window.Closing += (sender, e) => ++this.ClosingCount;
                window.Closed += (sender, e) => ++this.ClosedCount;
            }

            public int ClosingCount { get; private set; }
            public int ClosedCount { get; private set; }
        }

        private static class NativeMethods
        {
            [DllImport("user32.dll")]
            public static extern nint SendMessageW (nint hWnd, uint msg, nint wParam, nint lParam);
        }
    }
}
