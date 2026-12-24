namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Windows;
    using System.Windows.Interop;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What WPF's docking is left with when a zone is torn off and its window fails to open. WPF objects need an STA thread,
    /// so the test runs on one. The window that fails may show for a moment before it closes; the root window never does.
    /// </summary>
    [TestClass]
    public class WpfDockFailedTearoffTests
    {
        // The zone goes back to the root window with its panels. A zone control the failed window made for it would go on
        //  following it, and keep that closed window alive for as long as the zone is.
        [TestMethod]
        public void WpfDockTearoff_WhoseWindowFailed_PutsTheZoneBackAndLetsGoOfIt ()
        {
            StaTestThread.Run(() =>
            {
                // An Application another test made would shut down with the last window this one closes
                if (Application.Current != null)
                {
                    Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                }

                var rootZone = new DockZone();
                var window = new Window { Content = rootZone };
                new WindowInteropHelper(window).EnsureHandle(); // a window with no handle can't own a tearoff
                string layoutPath = Path.Combine(Path.GetTempPath(), "ajut-dock-tests", Guid.NewGuid().ToString("N") + ".layout");
                var manager = new DockingManager(window, "wpf-dock-failed-tearoff-tests", layoutPath);
                manager.RegisterDisplayFactory<FakeDockPanel>();
                manager.RegisterRootDockZones(rootZone);

                DockZoneViewModel root = rootZone.ViewModel;
                root.Configure(eDockOrientation.Horizontal);
                DockZoneViewModel first = AddZoneWithPanel(manager, root);
                DockZoneViewModel second = AddZoneWithPanel(manager, root);
                DockZoneViewModel torn = AddZoneWithPanel(manager, root);

                DockZone failedWindowZone = null;
                manager.ShowTearoffWindowHandler = w =>
                {
                    failedWindowZone = (DockZone)w.Content;
                    throw new InvalidOperationException("The test asked this window to fail");
                };

                Assert.IsFalse(manager.DoGroupTearoff(torn, new Point(0, 0), new Size(300, 200)));

                CollectionAssert.AreEqual(new[] { first, second, torn }, root.Children, "The zone goes back into the split it came from");
                CollectionAssert.Contains(rootZone.ChildZones, torn.UI, "The root window shows it");
                Assert.IsNull(failedWindowZone.ViewModel, "The window that failed still holds the zone");

                manager.Dispose();
                window.Close();
            });
        }

        private static DockZoneViewModel AddZoneWithPanel (DockingManager manager, DockZoneViewModel split)
        {
            var zone = new DockZoneViewModel(manager);
            split.AddChild(zone);
            manager.DockNewPanel<FakeDockPanel>(zone);
            return zone;
        }
    }
}
