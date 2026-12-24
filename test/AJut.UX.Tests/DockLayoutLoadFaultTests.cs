namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using AJut.TypeManagement;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Loading a layout when part of it can't come back: a panel that throws, a panel that was hidden, or a root zone the app
    /// no longer has. Whatever goes wrong, the rest loads and the saved layout is never lost.
    /// </summary>
    [TestClass]
    public class DockLayoutLoadFaultTests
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

        // ===========[ A panel that throws ]===================================
        [TestMethod]
        [DataRow(eDockPanelFault.Constructor)]
        [DataRow(eDockPanelFault.Factory)]
        [DataRow(eDockPanelFault.Setup)]
        [DataRow(eDockPanelFault.ApplyState)]
        [DataRow(eDockPanelFault.Docked)]
        public void DockLoadFault_APanelThatThrows_TheRestLoads_AndTheSavedLayoutIsKept (eDockPanelFault fault)
        {
            string path = this.SaveFaultyPanelBetweenTwoOthers();
            string saved = File.ReadAllText(path);
            string fallbackPath = this.PathFor("fallback");
            TestDockingManager shipped = MakeManager(fallbackPath);
            shipped.DockNewPanel<FakeDockPanel>(shipped.RegisterRoot("main").ViewModel);
            Assert.IsTrue(shipped.SaveDockLayoutToFile(fallbackPath));

            FaultyDockPanel.Fault = fault;
            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.SetupDefaultAndFallbackTo(fallbackPath));

            Assert.AreEqual(saved, File.ReadAllText(path), "The user's saved layout was replaced by the fallback");
            Assert.AreEqual(2, main.DockedContent.Count(panel => panel.Display is FakeDockPanel), "The other panels load");
        }

        [TestMethod]
        [DataRow(eDockPanelFault.Constructor)]
        [DataRow(eDockPanelFault.Factory)]
        [DataRow(eDockPanelFault.Setup)]
        [DataRow(eDockPanelFault.ApplyState)]
        [DataRow(eDockPanelFault.Docked)]
        public void DockLoadFault_APanelThatThrows_IsStillInTheLayoutAfterTheNextSave (eDockPanelFault fault)
        {
            string path = this.SaveFaultyPanelBetweenTwoOthers();
            string saved = File.ReadAllText(path);

            FaultyDockPanel.Fault = fault;
            TestDockingManager loader = MakeManager(path);
            loader.RegisterRoot("main");
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            Assert.IsTrue(loader.SaveDockLayoutToFile(path));

            Assert.AreEqual(saved, File.ReadAllText(path), "Nothing changed since the load, so the save writes what was there");
        }

        [TestMethod]
        public void DockLoadFault_StateThatCantBeApplied_ThePanelShowsAsNewInItsPlace ()
        {
            string path = this.SaveFaultyPanelBetweenTwoOthers();

            FaultyDockPanel.Fault = eDockPanelFault.ApplyState;
            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));

            Assert.AreEqual(3, main.DockedContent.Count);
            Assert.AreEqual(FaultyDockPanel.kNewLabel, ((FaultyDockPanel)main.DockedContent[1].Display).Label);
            Assert.AreEqual(1, FaultyDockPanel.ClosedCount, "The one left halfway through its state is closed, so it lets go of what it took");
        }

        [TestMethod]
        public void DockLoadFault_StateThatCantBeApplied_IsReplacedOnceThePanelHasStateOfItsOwn ()
        {
            string path = this.SaveFaultyPanelBetweenTwoOthers();

            FaultyDockPanel.Fault = eDockPanelFault.ApplyState;
            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            ((FaultyDockPanel)main.DockedContent[1].Display).Label = "set since";
            Assert.IsTrue(loader.SaveDockLayoutToFile(path));

            FaultyDockPanel.Fault = eDockPanelFault.None;
            Assert.AreEqual("set since", this.LoadFaultyPanel(path).Label);
        }

        [TestMethod]
        public void DockLoadFault_APaneWhoseOnlyPanelThrows_IsEmpty_AndKeepsItsPlace ()
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            DockZoneViewModel savedMain = saver.RegisterRoot("main").ViewModel;
            Split(saver, savedMain, typeof(FakeDockPanel), typeof(FaultyDockPanel));
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));
            string saved = File.ReadAllText(path);

            FaultyDockPanel.Fault = eDockPanelFault.Constructor;
            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            Assert.IsTrue(loader.SaveDockLayoutToFile(path));

            Assert.AreEqual(eDockOrientation.Empty, main.Children[1].Orientation, "A pane with no panel in it is an empty one");
            Assert.AreEqual(saved, File.ReadAllText(path));
        }

        // The pane a panel could not load into can be gone by the next save. What was saved of the panel moves rather than go
        //  with it: along with the panel beside it, or to the first pane there is.
        [TestMethod]
        [DataRow(true, DisplayName = "The panel beside it is dragged to the other pane")]
        [DataRow(false, DisplayName = "The panel beside it is closed")]
        public void DockLoadFault_ThePaneOfAPanelThatThrewGoesAway_ThePanelIsStillSaved (bool isNeighborMoved)
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            DockZoneViewModel savedMain = saver.RegisterRoot("main").ViewModel;
            Split(saver, savedMain, typeof(FakeDockPanel), typeof(FakeDockPanel));
            saver.DockNewPanel<FaultyDockPanel>(savedMain.Children[1]);
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));

            FaultyDockPanel.Fault = eDockPanelFault.Setup;
            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            DockingContentAdapterModel neighbor = main.Children[1].DockedContent.Single();
            main.Children[1].RemoveDockedContent(neighbor);
            if (isNeighborMoved)
            {
                main.AddDockedContent(neighbor);
            }

            Assert.AreEqual(0, main.Children.Count, "The split goes with its second pane");
            Assert.IsTrue(loader.SaveDockLayoutToFile(path));

            FaultyDockPanel.Fault = eDockPanelFault.None;
            Assert.IsNotNull(this.LoadFaultyPanel(path));
        }

        [TestMethod]
        public void DockLoadFault_AnotherLayoutLoaded_DoesNotTakeThePanelThatThrewWithIt ()
        {
            string path = this.SaveFaultyPanelBetweenTwoOthers();
            string otherPath = this.PathFor("other");
            TestDockingManager otherSaver = MakeManager(otherPath);
            otherSaver.DockNewPanel<FakeDockPanel>(otherSaver.RegisterRoot("main").ViewModel);
            Assert.IsTrue(otherSaver.SaveDockLayoutToFile(otherPath));
            string other = File.ReadAllText(otherPath);

            FaultyDockPanel.Fault = eDockPanelFault.Constructor;
            TestDockingManager loader = MakeManager(path);
            loader.RegisterRoot("main");
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            Assert.IsTrue(loader.LoadDockLayoutFromFile(otherPath));
            Assert.IsTrue(loader.SaveDockLayoutToFile(otherPath));

            Assert.AreEqual(other, File.ReadAllText(otherPath));
        }

        // A panel there is only ever one of, opened again by the user, is the one to save
        [TestMethod]
        public void DockLoadFault_ASingleInstancePanelOpenedAgain_IsSavedOnce ()
        {
            var rules = new DockPanelRegistrationRules { SingleInstanceOnly = true };
            string path = this.SaveFaultyPanelBetweenTwoOthers();

            FaultyDockPanel.Fault = eDockPanelFault.Setup;
            TestDockingManager loader = MakeManager(path, rules);
            loader.RegisterRoot("main");
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            FaultyDockPanel.Fault = eDockPanelFault.None;
            loader.TogglePanel(typeof(FaultyDockPanel));
            Assert.IsTrue(loader.SaveDockLayoutToFile(path));

            TestDockingManager next = MakeManager(path, rules);
            next.RegisterRoot("main");
            Assert.IsTrue(next.LoadDockLayoutFromFile(path));
            Assert.AreEqual(1, next.EnumerateDisplays().OfType<FaultyDockPanel>().Count());
        }

        [TestMethod]
        public void DockLoadFault_AGuaranteedPanelThatThrows_DoesNotStopTheStart ()
        {
            string path = this.SaveFaultyPanelBetweenTwoOthers();

            FaultyDockPanel.Fault = eDockPanelFault.Constructor;
            TestDockingManager loader = MakeManager(path, new DockPanelRegistrationRules { GuaranteedOnStart = true });
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;

            Assert.IsTrue(loader.SetupDefaultAndFallbackTo(null));
            Assert.AreEqual(2, main.DockedContent.Count);
        }

        // A panel type this build of the app doesn't have, which another build of it does
        [TestMethod]
        public void DockLoadFault_APanelTypeThatIsMissing_IsStillInTheLayoutAfterTheNextSave ()
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            DockZoneViewModel savedMain = saver.RegisterRoot("main").ViewModel;
            saver.DockNewPanel<OtherFakeDockPanel>(savedMain);
            saver.DockNewPanel<FakeDockPanel>(savedMain);
            savedMain.SelectedIndex = 1;
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));
            string saved = File.ReadAllText(path).Replace(nameof(OtherFakeDockPanel), "PanelFromAnotherBuild");
            File.WriteAllText(path, saved);

            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            Assert.AreEqual(1, main.DockedContent.Count);
            Assert.IsTrue(loader.SaveDockLayoutToFile(path));

            Assert.AreEqual(saved, File.ReadAllText(path));
        }

        // A panel with no type id is saved under its type name, which a load can't find it by. One opened at every start must not
        //  leave another entry behind each time.
        [TestMethod]
        public void DockLoadFault_APanelTypeALoadCantFind_OpenedAgain_IsSavedOnce ()
        {
            string path = this.PathFor("layout");
            for (int start = 0; start < 3; ++start)
            {
                TestDockingManager manager = MakeManager(path);
                DockZoneViewModel main = manager.RegisterRoot("main").ViewModel;
                manager.SetupDefaultAndFallbackTo(null);
                manager.DockNewPanel<OtherFakeDockPanel>(main);
                Assert.IsTrue(manager.SaveDockLayoutToPersistentStorage());
            }

            Assert.AreEqual(1, Regex.Matches(File.ReadAllText(path), nameof(OtherFakeDockPanel)).Count);
        }

        // ===========[ A hidden panel ]========================================
        [TestMethod]
        public void DockLoadFault_APanelHiddenBeforeALoad_DoesNotComeBackBesideTheOneItLoads ()
        {
            TestDockingManager manager = this.MakeWithOneHideablePanel(out DockingContentAdapterModel hidden);
            manager.RemoveOrHidePanel(hidden);
            Assert.IsTrue(manager.LoadDockLayoutFromFile(manager.DockLayoutPersistentStorageFile));

            manager.AddPanel(typeof(FaultyDockPanel));

            Assert.AreEqual(1, manager.EnumerateAdapters().Count(), "There is only ever one of this panel");
            Assert.AreEqual(1, FaultyDockPanel.ClosedCount, "The hidden one is closed for good, as the ones showing are");
            Assert.IsNull(hidden.DockingOwner);
        }

        [TestMethod]
        public void DockLoadFault_APanelHiddenBeforeALoad_DoesNotReplaceTheOneItLoads ()
        {
            TestDockingManager manager = this.MakeWithOneHideablePanel(out DockingContentAdapterModel hidden);
            manager.RemoveOrHidePanel(hidden);
            Assert.IsTrue(manager.LoadDockLayoutFromFile(manager.DockLayoutPersistentStorageFile));
            DockingContentAdapterModel loaded = manager.EnumerateAdapters().Single();

            manager.TogglePanel(typeof(FaultyDockPanel));
            manager.TogglePanel(typeof(FaultyDockPanel));

            Assert.AreSame(loaded, manager.EnumerateAdapters().Single(), "Hiding and showing the loaded panel brings that one back");
        }

        [TestMethod]
        public void DockLoadFault_ALayoutThatIsRefused_LeavesHiddenPanelsHidden ()
        {
            TestDockingManager manager = this.MakeWithOneHideablePanel(out DockingContentAdapterModel hidden);
            manager.RemoveOrHidePanel(hidden);

            Assert.IsFalse(manager.LoadDockLayoutFromFile(this.PathFor("missing")));
            manager.TogglePanel(typeof(FaultyDockPanel));

            Assert.AreSame(hidden, manager.EnumerateAdapters().Single());
        }

        // ===========[ A root zone that is gone ]==============================
        [TestMethod]
        [DataRow(true, DisplayName = "Saved before the main layout")]
        [DataRow(false, DisplayName = "Saved after the main layout")]
        public void DockLoadFault_ARootZoneThatIsGone_ItsPanelsJoinTheMainLayout (bool isSavedFirst)
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            DockZoneViewModel savedSide = isSavedFirst ? saver.RegisterRoot("side").ViewModel : null;
            DockZoneViewModel savedMain = saver.RegisterRoot("main").ViewModel;
            savedSide ??= saver.RegisterRoot("side").ViewModel;
            Split(saver, savedMain, typeof(FakeDockPanel), typeof(FakeDockPanel));
            Split(saver, savedSide, typeof(FaultyDockPanel), typeof(FaultyDockPanel));
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));

            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));

            Assert.AreEqual(2, main.Children.Count, "The main layout is arranged as it was");
            Assert.AreEqual(2, main.Children.Sum(pane => pane.DockedContent.Count(panel => panel.Display is FakeDockPanel)));
            Assert.AreEqual(2, main.Children[0].DockedContent.Count(panel => panel.Display is FaultyDockPanel), "Panels whose root zone is gone are tabs in the first pane");
            Assert.AreEqual(0, main.Children[0].SelectedIndex, "The panel that was showing there still is");
        }

        [TestMethod]
        public void DockLoadFault_ARootZoneThatWasRenamed_KeepsItsLayout ()
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            Split(saver, saver.RegisterRoot("old name").ViewModel, typeof(FakeDockPanel), typeof(FakeDockPanel));
            saver.DockNewPanel<FakeDockPanel>(saver.RegisterRoot("main").ViewModel);
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));

            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            DockZoneViewModel renamed = loader.RegisterRoot("new name").ViewModel;
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));

            Assert.AreEqual(1, main.DockedContent.Count);
            Assert.AreEqual(2, renamed.Children.Count, "The one root zone nothing in the file is for takes the layout whose root zone is gone");
        }

        // ===========[ A value that can't be read ]============================
        // The layout is two panes side by side and a tearoff, as an app saves it, with one value damaged
        [TestMethod]
        [DataRow("Orientation", "Horizontal", DisplayName = "The direction of a split")]
        [DataRow("Orientation", "Single", DisplayName = "The kind of a pane")]
        [DataRow("SelectedIndex", "0", DisplayName = "The selected tab")]
        [DataRow("Width", "0", DisplayName = "The width of a pane")]
        [DataRow("WindowX", "150", DisplayName = "The place of a tearoff")]
        [DataRow("WindowWidth", "400", DisplayName = "The width of a tearoff")]
        [DataRow("IsMaximized", "[Ff]alse", DisplayName = "The state of a tearoff")]
        public void DockLoadFault_AValueThatCantBeRead_EveryPanelLoads_AndTheSavedLayoutIsKept (string name, string value)
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            DockZoneViewModel savedMain = saver.RegisterRoot("main").ViewModel;
            Split(saver, savedMain, typeof(FakeDockPanel), typeof(FaultyDockPanel));
            FakeDockPanel tornOff = saver.DockNewPanel<FakeDockPanel>(savedMain.Children[0]);
            Assert.IsFalse(saver.DoTearoff(tornOff, new DockWindowBounds(150, 250, 400, 300)).HasErrors);
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));

            string fallbackPath = this.PathFor("fallback");
            TestDockingManager shipped = MakeManager(fallbackPath);
            shipped.DockNewPanel<FakeDockPanel>(shipped.RegisterRoot("main").ViewModel);
            Assert.IsTrue(shipped.SaveDockLayoutToFile(fallbackPath));

            string saved = File.ReadAllText(path);
            string damaged = new Regex($"(\"{name}\"\\s*:\\s*)\"?{value}\"?").Replace(saved, "$1\"unreadable\"", 1);
            Assert.AreNotEqual(saved, damaged, $"The layout has no {name} of {value} to damage:\n{saved}");
            File.WriteAllText(path, damaged);

            TestDockingManager loader = MakeManager(path);
            DockZoneViewModel main = loader.RegisterRoot("main").ViewModel;
            Assert.IsTrue(loader.SetupDefaultAndFallbackTo(fallbackPath));

            Assert.AreEqual(damaged, File.ReadAllText(path), "The user's saved layout was replaced");
            Assert.AreEqual(2, main.Children.Count, "The main layout is still two panes");
            Assert.IsInstanceOfType<FakeDockPanel>(main.Children[0].DockedContent.Single().Display);
            Assert.IsInstanceOfType<FaultyDockPanel>(main.Children[1].DockedContent.Single().Display);
            FakeDockWindow tearoff = loader.AllWindows.Single(window => window != loader.RootWindow);
            Assert.AreEqual(1, loader.ZonesFor(tearoff).Single().ViewModel.DockedContent.Count);
            Assert.IsTrue((tearoff.Bounds.Width > 0) && (tearoff.Bounds.Height > 0), $"The tearoff is {tearoff.Bounds.Width} by {tearoff.Bounds.Height}, too small to see");
        }

        // ===========[ Helper Methods ]========================================
        private string PathFor (string name) => Path.Combine(m_folder, name + ".layout");

        private static TestDockingManager MakeManager (string persistentPath, DockPanelRegistrationRules faultyPanelRules = default)
        {
            TypeIdRegistrar.RegisterTypeId<FakeDockPanel>("ajut-tests-fake-dock-panel");
            var manager = new TestDockingManager(persistentPath) { UseRealLayoutFiles = true };
            manager.RegisterDisplayFactory<FakeDockPanel>();
            manager.RegisterDisplayFactory<OtherFakeDockPanel>();
            FaultyDockPanel.RegisterWith(factory => manager.RegisterDisplayFactory(faultyPanelRules, factory));
            return manager;
        }

        // Three tabs, the faulty one in the middle with a label of its own, and the last one selected
        private string SaveFaultyPanelBetweenTwoOthers ()
        {
            string path = this.PathFor("layout");
            TestDockingManager saver = MakeManager(path);
            DockZoneViewModel main = saver.RegisterRoot("main").ViewModel;
            saver.DockNewPanel<FakeDockPanel>(main);
            saver.DockNewPanel<FaultyDockPanel>(main).Label = "saved";
            saver.DockNewPanel<FakeDockPanel>(main);
            main.SelectedIndex = 2;
            Assert.IsTrue(saver.SaveDockLayoutToFile(path));
            return path;
        }

        // The faulty panel a layout loads, or null when it has none
        private FaultyDockPanel LoadFaultyPanel (string path)
        {
            TestDockingManager loader = MakeManager(path);
            loader.RegisterRoot("main");
            Assert.IsTrue(loader.LoadDockLayoutFromFile(path));
            return loader.EnumerateDisplays().OfType<FaultyDockPanel>().SingleOrDefault();
        }

        private TestDockingManager MakeWithOneHideablePanel (out DockingContentAdapterModel panel)
        {
            TestDockingManager manager = MakeManager(
                this.PathFor("layout"),
                new DockPanelRegistrationRules { SingleInstanceOnly = true, DefaultHideDontClose = true }
            );
            manager.RegisterRoot("main");
            manager.AddPanel(typeof(FaultyDockPanel));
            Assert.IsTrue(manager.SaveDockLayoutToPersistentStorage());
            panel = manager.EnumerateAdapters().Single();
            return manager;
        }

        // Two panes side by side, a panel in each
        private static void Split (TestDockingManager manager, DockZoneViewModel zone, Type left, Type right)
        {
            zone.Configure(eDockOrientation.Horizontal);
            foreach (Type panelType in new[] { left, right })
            {
                var pane = new DockZoneViewModel(manager);
                zone.AddChild(pane);
                manager.DockNewPanel(panelType, pane);
            }
        }
    }
}
