namespace AJut.UX.Tests
{
    using System.Windows;
    using AJut.UX.AttachedProperties;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// WindowXTA's fullscreen and its maximize fix, used on the same window. WPF objects need an STA thread, so each test
    /// runs on one, and no window is ever shown.
    /// </summary>
    [TestClass]
    public class WpfWindowFullscreenTests
    {
        [TestMethod]
        public void WpfWindowFullscreen_MaximizeFixTurnedOffMeanwhile_StillGivesTheWindowItsStyleBack ()
        {
            StaTestThread.Run(() =>
            {
                var window = new Window { WindowStyle = WindowStyle.ToolWindow };
                WindowXTA.SetFixMaximizeAsFullscreenIssue(window, true);
                WindowXTA.SetIsFullscreen(window, true);
                Assert.AreEqual(WindowStyle.None, window.WindowStyle);

                WindowXTA.SetFixMaximizeAsFullscreenIssue(window, false);
                WindowXTA.SetIsFullscreen(window, false);

                Assert.AreEqual(WindowStyle.ToolWindow, window.WindowStyle);
                Assert.AreEqual(WindowState.Normal, window.WindowState);
            });
        }
    }
}
