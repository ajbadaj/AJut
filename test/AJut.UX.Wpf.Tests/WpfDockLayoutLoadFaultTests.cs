namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Windows;
    using System.Windows.Interop;
    using AJut.TypeManagement;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// WPF's DockingManager loading its own layout file when part of it can't come back. The shared loader's tests cover each
    /// case in full, and these cover the parts WPF's loader does itself.
    /// </summary>
    [TestClass]
    public class WpfDockLayoutLoadFaultTests
    {
        private string m_folder;

        [TestInitialize]
        public void MakeFolder ()
        {
            FaultyDockPanel.Reset();
            m_folder = Path.Combine(AppContext.BaseDirectory, "ajut-dock-load-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(m_folder);
        }

        [TestCleanup]
        public void DeleteFolder ()
        {
            FaultyDockPanel.Reset();
            Directory.Delete(m_folder, recursive: true);
        }

        [TestMethod]
        [DataRow(eDockPanelFault.Constructor)]
        [DataRow(eDockPanelFault.Factory)]
        [DataRow(eDockPanelFault.Setup)]
        [DataRow(eDockPanelFault.ApplyState)]
        [DataRow(eDockPanelFault.Docked)]
        public void WpfDockLoadFault_APanelThatThrows_TheRestLoads_AndTheSavedLayoutIsKept (eDockPanelFault fault)
        {
            StaTestThread.Run(() =>
            {
                string path = this.PathFor("layout");
                using (DockingManager saver = MakeManager(path, "main", out DockZone savedMain))
                {
                    saver.DockNewPanel<FakeDockPanel>(savedMain.ViewModel);
                    saver.DockNewPanel<FaultyDockPanel>(savedMain.ViewModel).Label = "saved";
                    saver.DockNewPanel<FakeDockPanel>(savedMain.ViewModel);
                    Assert.IsTrue(saver.SaveDockLayoutToPersistentStorage());
                }

                string fallbackPath = this.PathFor("fallback");
                using (DockingManager shipped = MakeManager(fallbackPath, "main", out DockZone shippedMain))
                {
                    shipped.DockNewPanel<FakeDockPanel>(shippedMain.ViewModel);
                    Assert.IsTrue(shipped.SaveDockLayoutToPersistentStorage());
                }

                string saved = File.ReadAllText(path);
                FaultyDockPanel.Fault = fault;
                using DockingManager loader = MakeManager(path, "main", out DockZone main);
                Assert.IsTrue(loader.SetupDefaultAndFallbackTo(fallbackPath));

                Assert.AreEqual(saved, File.ReadAllText(path), "The user's saved layout was replaced by the fallback");
                Assert.AreEqual(2, main.ViewModel.DockedContent.Count(panel => panel.Display is FakeDockPanel), "The other panels load");

                Assert.IsTrue(loader.SaveDockLayoutToPersistentStorage());
                Assert.AreEqual(saved, File.ReadAllText(path), "Nothing changed since the load, so the save writes what was there");
            });
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Saved before the main layout")]
        [DataRow(false, DisplayName = "Saved after the main layout")]
        public void WpfDockLoadFault_ARootZoneThatIsGone_ItsPanelsJoinTheMainLayout (bool isSavedFirst)
        {
            StaTestThread.Run(() =>
            {
                string path = this.PathFor("layout");
                using (DockingManager saver = MakeManager(path, isSavedFirst ? "side" : "main", out DockZone first))
                {
                    var second = new DockZone();
                    DockZone.SetGroupId(second, isSavedFirst ? "main" : "side");
                    saver.RegisterRootDockZones(second);
                    DockZone savedMain = isSavedFirst ? second : first;
                    saver.DockNewPanel<FakeDockPanel>(savedMain.ViewModel);
                    saver.DockNewPanel<FakeDockPanel>(savedMain.ViewModel);
                    saver.DockNewPanel<FaultyDockPanel>((isSavedFirst ? first : second).ViewModel);
                    Assert.IsTrue(saver.SaveDockLayoutToPersistentStorage());
                }

                using DockingManager loader = MakeManager(path, "main", out DockZone main);
                Assert.IsTrue(loader.ReloadDockLayoutFromPersistentStorage());

                Assert.AreEqual(3, main.ViewModel.DockedContent.Count);
                Assert.IsInstanceOfType<FaultyDockPanel>(main.ViewModel.DockedContent[2].Display, "The main layout comes first, as it was");
            });
        }

        // A tearoff whose zones can't be read is left out, the way the shared loader leaves it out
        [TestMethod]
        public void WpfDockLoadFault_ATearoffWithNoZones_TheRestLoads ()
        {
            StaTestThread.Run(() =>
            {
                string path = this.PathFor("layout");
                using (DockingManager saver = MakeManager(path, "main", out DockZone savedMain))
                {
                    saver.DockNewPanel<FakeDockPanel>(savedMain.ViewModel);
                    Assert.IsTrue(saver.SaveDockLayoutToPersistentStorage());
                }

                string saved = File.ReadAllText(path);
                string withTearoff = Regex.Replace(saved, "(\"Ancillary\"\\s*:\\s*\\[)\\s*\\]", "$1 { \"WindowSize\": \"300,200\", \"State\": null } ]");
                Assert.AreNotEqual(saved, withTearoff, "The saved layout has an empty Ancillary entry to fill in");
                File.WriteAllText(path, withTearoff);

                using DockingManager loader = MakeManager(path, "main", out DockZone main);
                Assert.IsTrue(loader.ReloadDockLayoutFromPersistentStorage());
                Assert.AreEqual(1, main.ViewModel.DockedContent.Count);
            });
        }

        // Two panes side by side and a tearoff, as WPF saves them, with one value damaged. WPF names a tearoff's values its own
        //  way, so its reader meets them itself.
        [TestMethod]
        [DataRow("Orientation", "Horizontal", DisplayName = "The direction of a split")]
        [DataRow("Width", "400", DisplayName = "The width of a tearoff")]
        [DataRow("X", "150", DisplayName = "The place of a tearoff")]
        [DataRow("WindowState", "Normal", DisplayName = "The state of a tearoff")]
        public void WpfDockLoadFault_AValueThatCantBeRead_EveryPanelLoads_AndTheSavedLayoutIsKept (string name, string value)
        {
            StaTestThread.Run(() =>
            {
                // An Application another test made would shut down with the last window this one closes
                if (Application.Current != null)
                {
                    Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                }

                string path = this.PathFor("layout");
                using (DockingManager saver = MakeManager(path, "main", out DockZone savedMain))
                {
                    new WindowInteropHelper(saver.RootWindow).EnsureHandle(); // a window with no handle can't own a tearoff
                    savedMain.ViewModel.Configure(eDockOrientation.Horizontal);
                    var panes = new DockZoneViewModel[3];
                    for (int index = 0; index < panes.Length; ++index)
                    {
                        panes[index] = new DockZoneViewModel(saver);
                        savedMain.ViewModel.AddChild(panes[index]);
                        saver.DockNewPanel<FakeDockPanel>(panes[index]);
                    }

                    Assert.IsTrue(saver.DoGroupTearoff(panes[2], new Point(150, 250), new Size(400, 300)));
                    Assert.IsTrue(saver.SaveDockLayoutToPersistentStorage());
                    saver.RootWindow.Close();
                }

                string fallbackPath = this.PathFor("fallback");
                using (DockingManager shipped = MakeManager(fallbackPath, "main", out DockZone shippedMain))
                {
                    shipped.DockNewPanel<FakeDockPanel>(shippedMain.ViewModel);
                    Assert.IsTrue(shipped.SaveDockLayoutToPersistentStorage());
                }

                string saved = File.ReadAllText(path);
                string damaged = new Regex($"(\"{name}\"\\s*:\\s*)\"?{value}\"?").Replace(saved, "$1\"unreadable\"", 1);
                Assert.AreNotEqual(saved, damaged, $"The layout has no {name} of {value} to damage:\n{saved}");
                File.WriteAllText(path, damaged);

                using DockingManager loader = MakeManager(path, "main", out DockZone main);
                new WindowInteropHelper(loader.RootWindow).EnsureHandle();
                Window tearoff = null;
                loader.ShowTearoffWindowHandler = window =>
                {
                    tearoff = window;
                    window.Show();
                };

                Assert.IsTrue(loader.SetupDefaultAndFallbackTo(fallbackPath));

                Assert.AreEqual(damaged, File.ReadAllText(path), "The user's saved layout was replaced");
                Assert.AreEqual(2, main.ViewModel.Children.Count, "The main layout is still two panes");
                Assert.IsTrue(main.ViewModel.Children.All(pane => pane.DockedContent.Count == 1));
                Assert.IsNotNull(tearoff, "The tearoff did not open");
                Assert.IsTrue((tearoff.Width > 0) && (tearoff.Height > 0), $"The tearoff was asked to be {tearoff.Width} by {tearoff.Height}, too small to see");
                loader.RootWindow.Close();
            });
        }

        // ===========[ Helper Methods ]========================================
        private string PathFor (string name) => Path.Combine(m_folder, name + ".layout");

        private static DockingManager MakeManager (string persistentPath, string groupId, out DockZone rootZone)
        {
            TypeIdRegistrar.RegisterTypeId<FakeDockPanel>("ajut-tests-fake-dock-panel");
            rootZone = new DockZone();
            DockZone.SetGroupId(rootZone, groupId);
            var manager = new DockingManager(new Window { Content = rootZone }, "wpf-dock-load-tests", persistentPath);
            manager.RegisterDisplayFactory<FakeDockPanel>();
            FaultyDockPanel.RegisterWith(factory => manager.RegisterDisplayFactory(factory));
            manager.RegisterRootDockZones(rootZone);
            return manager;
        }
    }
}
