namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    // Defects in the shared docking orchestration (DockingManagerBase, DockPanelAddRemoveUISync and
    // DockZoneViewModel), each pinned by what it should do, on the same headless manager the
    // DockingManagerBase tests use
    [TestClass]
    public class DockingDefectTests
    {
        // ===========[ Auto-save ]=============================================
        [TestMethod]
        public void DockDefect_ColdStartWithNoLayout_StillArmsAutoSave ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges;
            manager.SetupDefaultAndFallbackTo(null);

            manager.AutoSaveNow();

            CollectionAssert.AreEqual(new[] { "persistent.layout" }, manager.Saved, "A first run with no layout yet must still save the layout the user goes on to build");
        }

        // A layout change is what the layout model says changed (panels, splits, tabs, selection), on every stack, as well
        //  as a zone's size changing, which only a stack's own controls can see
        [TestMethod]
        public void DockDefect_AutoSave_DockingAPanelSavesTheLayout ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();

            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());

            CollectionAssert.Contains(manager.Saved, "persistent.layout", "Docking a panel changes the layout, so a manager that auto-saves saves it");
        }

        [TestMethod]
        public void DockDefect_AutoSave_ChangingTheSelectedTabSavesTheLayout ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
            manager.AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges;
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();

            root.SelectedIndex = (root.SelectedIndex == 0) ? 1 : 0;

            CollectionAssert.Contains(manager.Saved, "persistent.layout", "The selected tab is part of the layout, so a manager that auto-saves saves it");
        }

        [TestMethod]
        public void DockDefect_AutoSave_ABurstOfChangesSavesOnceItSettles ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges, HoldSettledLayoutWork = true };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();

            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
            root.SelectedIndex = 0;
            Assert.AreEqual(0, manager.Saved.Count, "Nothing saves until the changes settle");

            manager.RunSettledLayoutWork();

            CollectionAssert.AreEqual(new[] { "persistent.layout" }, manager.Saved, "A burst of changes saves once");
        }

        [TestMethod]
        public void DockDefect_AutoSaveToTemp_SavesToTheTempPath ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveToTemp };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();

            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());

            CollectionAssert.Contains(manager.Saved, manager.GenerateDefaultStateStorageAutoSaveTempPath());
            CollectionAssert.DoesNotContain(manager.Saved, "persistent.layout");
        }

        [TestMethod]
        public void DockDefect_AutoSave_LoadingALayoutDoesNotSaveIt ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            manager.SetupDefaultAndFallbackTo(null);
            manager.OnLoad = _ =>
            {
                root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
                return true;
            };
            manager.Saved.Clear();

            Assert.IsTrue(manager.LoadDockLayoutFromFile("loaded.layout"));

            Assert.AreEqual(0, manager.Saved.Count, "A load builds the layout it read, which is no change to save");
        }

        // Taking a layout apart changes it zone by zone, and saving any of that would replace the saved layout with what's
        //  left of it
        [TestMethod]
        public void DockDefect_AutoSave_DisposeDoesNotSaveTheLayoutComingApart ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges };
            manager.RegisterRoot().ViewModel.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
            var torn = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(torn.DockingAdapter, 0, 0, 10, 10);
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();

            manager.Dispose();

            Assert.AreEqual(0, manager.Saved.Count);
        }

        [TestMethod]
        public void DockDefect_AutoSave_TheRootWindowClosingDoesNotSaveTheTearoffsClosing ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            var torn = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(torn.DockingAdapter, 0, 0, 10, 10);
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();

            manager.RootWindowClosed();
            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());

            Assert.AreEqual(0, manager.Saved.Count, "Once the root window closes, nothing auto-saves");
        }

        [TestMethod]
        public void DockDefect_AutoSave_ASaveStillWaitingWhenTheRootWindowCloses_IsDropped ()
        {
            var manager = new TestDockingManager { AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges, HoldSettledLayoutWork = true };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            manager.SetupDefaultAndFallbackTo(null);
            manager.Saved.Clear();
            root.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());

            manager.RootWindowClosed();
            manager.RunSettledLayoutWork();

            Assert.AreEqual(0, manager.Saved.Count, "A save that runs after the root window closed would write a layout coming apart");
        }

        [TestMethod]
        public void DockDefect_AutoSaveWithNoRootZoneRegistered_LeavesThePersistentLayoutAlone ()
        {
            string path = TempLayoutPath();
            try
            {
                TypeManagement.TypeIdRegistrar.RegisterTypeId<FakeDockPanel>("ajut-tests-fake-dock-panel");
                var goodSaver = new TestDockingManager(path) { UseRealLayoutFiles = true };
                goodSaver.RegisterDisplayFactory<FakeDockPanel>();
                goodSaver.RegisterRoot("main").ViewModel.AddDockedContent(goodSaver.BuildNewDisplayElement<FakeDockPanel>());
                Assert.IsTrue(goodSaver.SaveDockLayoutToPersistentStorage());
                byte[] before = System.IO.File.ReadAllBytes(path);

                var manager = new TestDockingManager(path) { UseRealLayoutFiles = true, AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges };
                manager.RegisterDisplayFactory<FakeDockPanel>();
                FakeDockZone root = manager.RegisterRoot("main");
                Assert.IsTrue(manager.SetupDefaultAndFallbackTo(null));

                // The root window's zone leaves the registry (to another manager, say), and then the layout changes
                manager.DeRegisterRootDockZones(root);
                manager.AutoSaveNow();

                CollectionAssert.AreEqual(before, System.IO.File.ReadAllBytes(path), "An auto-save with no root zone to write must not replace the layout that was saved");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        // ===========[ Group tearoff ]=========================================
        [TestMethod]
        public void DockDefect_RootZoneTornOffWhole_TearoffZoneKeepsTheManager ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            manager.RegisterDisplayFactory<FakeDockPanel>();
            manager.AddPanel(typeof(FakeDockPanel));

            FakeDockWindow tearoff = manager.DoGroupTearoff(root, new DockWindowBounds(50, 50, 300, 200)).Value;

            // The root window keeps its root zone, so the contents move into a duplicate that becomes the tearoff's root.
            //  A stack that only registers a tearoff root zone made for its own manager (AppKit) refuses one made for no
            //  manager, and that tearoff can then be neither dragged nor closed.
            Assert.AreSame(manager, manager.ZonesFor(tearoff)[0].ViewModel.Manager, "The zone a root zone's contents move into must belong to the same manager");
        }

        // ===========[ Instance counts ]=======================================
        [TestMethod]
        public void DockDefect_TabClose_LowersTheInstanceCount ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>();
            manager.AddPanel(typeof(FakeDockPanel));
            DockingContentAdapterModel adapter = manager.EnumerateAdapters().Single();

            adapter.Location.RequestCloseAndRemoveDockedContent(adapter);

            Assert.AreEqual(0, manager.UISyncVM.FindEntry(typeof(FakeDockPanel)).ActiveInstanceCount, "A panel closed from its tab is gone, so the toolbar and menu must stop showing it");
        }

        [TestMethod]
        public void DockDefect_LayoutLoad_CountsWhatItDocked ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>();
            manager.AddPanel(typeof(FakeDockPanel));
            manager.OnLoad = _ =>
            {
                manager.ClearForLoad();
                root.ViewModel.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
                root.ViewModel.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
                return true;
            };

            manager.LoadDockLayoutFromFile("saved.layout");

            Assert.AreEqual(2, manager.UISyncVM.FindEntry(typeof(FakeDockPanel)).ActiveInstanceCount, "After a load the count is what the layout docked");
        }

        [TestMethod]
        public void DockDefect_ClosingATearoff_LowersTheInstanceCount ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>();
            manager.AddPanel(typeof(FakeDockPanel));
            DockingContentAdapterModel adapter = manager.EnumerateAdapters().Single();
            FakeDockWindow tearoff = manager.DoTearoff(adapter.Display, new DockWindowBounds(0, 0, 10, 10)).Value;

            manager.UserClosesTearoff(tearoff);

            Assert.AreEqual(0, manager.UISyncVM.FindEntry(typeof(FakeDockPanel)).ActiveInstanceCount);
        }

        // ===========[ Adapter and hidden panel disposal ]=====================
        [TestMethod]
        public void DockDefect_ClosingThroughUISync_DisposesTheAdapter ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>();
            manager.AddPanel(typeof(FakeDockPanel));
            DockingContentAdapterModel adapter = manager.EnumerateAdapters().Single();
            WeakReference weakSubscriber = AttachClosedSubscriberAndForget(adapter);

            manager.RemoveOrHidePanel(adapter);

            ForceFullCollect();
            GC.KeepAlive(adapter);
            Assert.IsFalse(weakSubscriber.IsAlive, "A panel closed for good must release its adapter's subscribers");
        }

        [TestMethod]
        public void DockDefect_Dispose_DisposesHiddenPanels ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>(new DockPanelRegistrationRules { DefaultHideDontClose = true });
            manager.AddPanel(typeof(FakeDockPanel));
            DockingContentAdapterModel adapter = manager.EnumerateAdapters().Single();
            WeakReference weakSubscriber = AttachClosedSubscriberAndForget(adapter);
            manager.RemoveOrHidePanel(adapter);

            manager.Dispose();

            ForceFullCollect();
            GC.KeepAlive(adapter);
            Assert.IsFalse(weakSubscriber.IsAlive, "A hidden panel is still the manager's, so its Dispose must release it");
        }

        // ===========[ Tab selection ]=========================================
        [TestMethod]
        public void DockDefect_RemovingATabBeforeTheSelectedOne_KeepsTheSameTabSelected ()
        {
            // The second tab selected, then the third
            foreach (int selectedIndex in new[] { 1, 2 })
            {
                var manager = new TestDockingManager();
                DockZoneViewModel zone = manager.RegisterRoot().ViewModel;
                var first = manager.BuildNewDisplayElement<FakeDockPanel>();
                var second = manager.BuildNewDisplayElement<FakeDockPanel>();
                var third = manager.BuildNewDisplayElement<FakeDockPanel>();
                zone.AddDockedContent(first);
                zone.AddDockedContent(second);
                zone.AddDockedContent(third);
                zone.SelectedIndex = selectedIndex;
                DockingContentAdapterModel selected = zone.DockedContent[selectedIndex];

                zone.RemoveDockedContent(first.DockingAdapter);

                Assert.AreEqual(selectedIndex - 1, zone.SelectedIndex, $"Tab {selectedIndex} moved down one place");
                Assert.AreSame(selected, zone.DockedContent[zone.SelectedIndex], $"Tab {selectedIndex} must stay selected when an earlier one goes");
            }
        }

        // ===========[ Failed tearoffs ]=======================================
        [TestMethod]
        public void DockDefect_FailedTearoff_LeavesThePanelWhereItWas ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel zone = manager.RegisterRoot().ViewModel;
            var stays = manager.BuildNewDisplayElement<FakeDockPanel>();
            var torn = manager.BuildNewDisplayElement<FakeDockPanel>();
            zone.AddDockedContent(stays);
            zone.AddDockedContent(torn);
            manager.FailNextTearoffWindow = true;

            Assert.IsFalse(manager.DoTearoff(torn, new DockWindowBounds(0, 0, 10, 10)));

            Assert.AreSame(zone, torn.DockingAdapter.Location, "A tearoff whose window could not be made must not lose the panel");
        }

        [TestMethod]
        public void DockDefect_FailedReshowTearoff_DocksThePanelInstead ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>(new DockPanelRegistrationRules { SingleInstanceOnly = true, DefaultHideDontClose = true });
            DockingContentAdapterModel adapter = manager.BuildNewDisplayElement<FakeDockPanel>().DockingAdapter;
            manager.CreateTearoffForPanel(adapter, 0, 0, 10, 10);
            manager.RemoveOrHidePanel(adapter);
            manager.FailNextTearoffWindow = true;

            manager.AddPanel(typeof(FakeDockPanel));

            Assert.IsNotNull(adapter.Location, "Re-showing a hidden panel must not lose it when its tearoff window could not be made");
            Assert.AreEqual(1, manager.UISyncVM.FindEntry(typeof(FakeDockPanel)).ActiveInstanceCount);
        }

        [TestMethod]
        public void DockDefect_FailedGroupTearoff_PutsAZoneBackInItsPlaceInItsSplit ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            root.Configure(eDockOrientation.Horizontal);
            var rootUI = new FakeDockZone(root) { RenderSize = new DockZoneSize(900, 600) };
            root.UI = rootUI;
            DockZoneViewModel left = AddZoneWithPanel(manager, root, 200);
            DockZoneViewModel middle = AddZoneWithPanel(manager, root, 300);
            DockZoneViewModel right = AddZoneWithPanel(manager, root, 400);
            DockingContentAdapterModel panel = middle.DockedContent[0];
            manager.FailNextTearoffWindow = true;

            Assert.IsFalse(manager.DoGroupTearoff(middle, new DockWindowBounds(0, 0, 10, 10)));

            CollectionAssert.AreEqual(new[] { left, middle, right }, root.Children, "A group tearoff whose window could not be made must not lose the zone");
            Assert.AreSame(middle, panel.Location);
            CollectionAssert.AreEqual(new List<double> { 200, 300, 400 }, rootUI.TargetSizeCalls.LastOrDefault());
        }

        [TestMethod]
        public void DockDefect_FailedGroupTearoff_RebuildsTheSplitThatCollapsedWhenTheZoneLeft ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            root.Configure(eDockOrientation.Vertical);
            root.UI = new FakeDockZone(root) { RenderSize = new DockZoneSize(500, 500) };
            DockingContentAdapterModel top = AddZoneWithPanel(manager, root, 200).DockedContent[0];
            DockZoneViewModel lower = AddZoneWithPanel(manager, root, 300);
            DockingContentAdapterModel bottom = lower.DockedContent[0];
            manager.FailNextTearoffWindowOnceRecorded = true;

            Assert.IsFalse(manager.DoGroupTearoff(lower, new DockWindowBounds(0, 0, 10, 10)));

            Assert.AreEqual(eDockOrientation.Vertical, root.Orientation);
            CollectionAssert.AreEqual(new[] { top, bottom }, root.Children.SelectMany(z => z.DockedContent).ToList());
            Assert.AreEqual(1, manager.AllWindows.Count, "Only the root window is left");

            // A stack's zone control divides a split it rebuilt by the sizes its children pass along
            List<double> passedAlong = root.Children.Select(z => z.TakePassAlongUISize(out DockZoneSize size) ? size.Height : 0.0).ToList();
            CollectionAssert.AreEqual(new List<double> { 200, 300 }, passedAlong, "The split is divided the way it was");
        }

        [TestMethod]
        public void DockDefect_FailedGroupTearoffOfTheRootZone_FillsItAgain ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            var first = manager.BuildNewDisplayElement<FakeDockPanel>();
            var second = manager.BuildNewDisplayElement<FakeDockPanel>();
            root.AddDockedContent(first);
            root.AddDockedContent(second);
            root.SelectedIndex = 1;
            manager.FailNextTearoffWindow = true;

            Assert.IsFalse(manager.DoGroupTearoff(root, new DockWindowBounds(0, 0, 10, 10)));

            CollectionAssert.AreEqual(new[] { first.DockingAdapter, second.DockingAdapter }, root.DockedContent, "The root window's panels must not be lost with the window that failed");
            Assert.AreSame(root, first.DockingAdapter.Location);
            Assert.AreEqual(1, root.SelectedIndex);
        }

        [TestMethod]
        public void DockDefect_TearoffWindowThatFailedOnceRecorded_IsForgotten ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            root.AddDockedContent(panel);
            manager.FailNextTearoffWindowOnceRecorded = true;

            Assert.IsFalse(manager.DoTearoff(panel, new DockWindowBounds(0, 0, 10, 10)));
            manager.TitledWindows.Clear();
            manager.RefreshTitles();

            Assert.AreEqual(0, manager.TitledWindows.Count, "A window that never opened must not be kept, or titled, as a tearoff");
            Assert.AreSame(root, panel.DockingAdapter.Location);
        }

        // ===========[ Tearoff close paths ]===================================
        [TestMethod]
        public void DockDefect_ClearForLoad_DeregistersAndTearsDownTearoffs ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(panel.DockingAdapter, 0, 0, 10, 10);
            DockZoneViewModel tearoffRoot = panel.DockingAdapter.Location;

            manager.ClearForLoad();

            CollectionAssert.AreEqual(new[] { root }, manager.AllRootZones.ToList(), "A closed tearoff's zone must leave the registry, or zone search keeps finding it");
            Assert.IsNull(tearoffRoot.Manager);
        }

        [TestMethod]
        public void DockDefect_RootWindowClosed_DeregistersAndTearsDownTearoffs ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(panel.DockingAdapter, 0, 0, 10, 10);
            DockZoneViewModel tearoffRoot = panel.DockingAdapter.Location;

            manager.RootWindowClosed();

            CollectionAssert.AreEqual(new[] { root }, manager.AllRootZones.ToList());
            Assert.IsNull(tearoffRoot.Manager);
        }

        [TestMethod]
        public void DockDefect_ClosingATearoffOfHideablePanels_LeavesClosingTheWindowToTheOS ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>(new DockPanelRegistrationRules { DefaultHideDontClose = true });
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(panel.DockingAdapter, 0, 0, 10, 10);
            FakeDockWindow tearoff = manager.TearoffHosting(panel.DockingAdapter);

            Assert.IsTrue(manager.UserClosesTearoff(tearoff));

            Assert.IsFalse(tearoff.IsClosed, "Hiding the last panel must not close the window from inside its own close");
            Assert.AreEqual(1, manager.HookLog.Count(e => e == $"stop tracking {tearoff}"), "The window is let go of once");
        }

        [TestMethod]
        public void DockDefect_VetoedTearoffClose_LeavesItsHideablePanelsShown ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            var hideable = manager.BuildNewDisplayElement<FakeDockPanel>();
            hideable.DockingAdapter.HideDontClose = true;
            var vetoing = manager.BuildNewDisplayElement<VetoingFakeDockPanel>();
            vetoing.HookVeto();
            manager.CreateTearoffForPanel(hideable.DockingAdapter, 0, 0, 10, 10);
            DockZoneViewModel zone = hideable.DockingAdapter.Location;
            zone.AddDockedContent(vetoing);
            FakeDockWindow tearoff = manager.TearoffHosting(hideable.DockingAdapter);

            Assert.IsFalse(manager.UserClosesTearoff(tearoff));

            Assert.AreSame(zone, hideable.DockingAdapter.Location, "A close that did not happen must not hide anything");
            Assert.AreSame(zone, vetoing.DockingAdapter.Location);
            Assert.AreEqual(1, vetoing.TimesAsked);

            vetoing.AllowClose = true;
            Assert.IsTrue(manager.UserClosesTearoff(tearoff));

            Assert.IsNull(hideable.DockingAdapter.Location);
            Assert.IsNull(vetoing.DockingAdapter.Location);
            Assert.AreEqual(2, vetoing.TimesAsked, "Each close asks a panel once, since it may prompt when asked");
        }

        // Something other than the docking manager can close a tearoff before it does: a window manager that closes the
        //  root's children along with the root, or code that closes the window itself. A window that has closed can't be
        //  detached from or closed again.
        [TestMethod]
        public void DockDefect_RootWindowClosed_ATearoffThatAlreadyClosed_IsNotTouchedAgain ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(panel.DockingAdapter, 0, 0, 10, 10);
            FakeDockWindow tearoff = manager.TearoffHosting(panel.DockingAdapter);
            DockZoneViewModel tearoffRoot = panel.DockingAdapter.Location;
            manager.CloseOutsideTheManager(tearoff);
            manager.HookLog.Clear();

            manager.RootWindowClosed();

            Assert.AreEqual(String.Empty, String.Join(", ", manager.HookLog), "A tearoff that already closed is not let go of, detached from, or closed a second time");
            CollectionAssert.AreEqual(new[] { root }, manager.AllRootZones.ToList(), "Its zones still leave the registry");
            Assert.IsNull(tearoffRoot.Manager, "and are torn down");
        }

        [TestMethod]
        public void DockDefect_ClosingATearoffThatAlreadyClosed_LetsGoOfItWithoutClosingItAgain ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(panel.DockingAdapter, 0, 0, 10, 10);
            FakeDockWindow tearoff = manager.TearoffHosting(panel.DockingAdapter);
            DockZoneViewModel tearoffRoot = panel.DockingAdapter.Location;
            manager.CloseOutsideTheManager(tearoff);
            manager.HookLog.Clear();

            manager.CloseTearoffForRootZone(tearoffRoot);

            CollectionAssert.AreEqual(new[] { manager.RootWindow }, manager.AllWindows.ToList(), "A closed tearoff must leave the registry, or every later close and save finds a window that is gone");
            CollectionAssert.AreEqual(new[] { root }, manager.AllRootZones.ToList());
            Assert.IsNull(tearoffRoot.Manager, "Its zones are torn down");
            Assert.AreEqual(String.Empty, String.Join(", ", manager.HookLog), "It is not let go of, detached from, or closed a second time");
        }

        [TestMethod]
        public void DockDefect_SavingWithATearoffThatAlreadyClosed_DoesNotReadIt ()
        {
            string path = TempLayoutPath();
            try
            {
                TypeManagement.TypeIdRegistrar.RegisterTypeId<FakeDockPanel>("ajut-tests-fake-dock-panel");
                var manager = new TestDockingManager { UseRealLayoutFiles = true };
                manager.RegisterDisplayFactory<FakeDockPanel>();
                manager.RegisterRoot("main").ViewModel.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
                var torn = manager.BuildNewDisplayElement<FakeDockPanel>();
                manager.CreateTearoffForPanel(torn.DockingAdapter, 10, 20, 300, 400);
                FakeDockWindow tearoff = manager.TearoffHosting(torn.DockingAdapter);
                manager.CloseOutsideTheManager(tearoff);

                Assert.IsTrue(manager.SaveDockLayoutToFile(path));

                CollectionAssert.DoesNotContain(manager.CapturedWindows, tearoff, "A save must not read the place and size of a window that has closed");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        // ===========[ Empty orientation ]=====================================
        [TestMethod]
        public void DockDefect_EmptyZone_RefusesAChild ()
        {
            var manager = new TestDockingManager();
            var empty = new DockZoneViewModel(manager);
            var child = new DockZoneViewModel(manager);

            Assert.IsFalse(empty.AddChild(child), "An empty zone has no split direction, so a child would leave it serializing as an empty leaf");
            Assert.AreEqual(0, empty.Children.Count);
        }

        [TestMethod]
        public void DockGuard_BuildFromState_RebuildsASplit ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel zone = manager.RegisterRoot().ViewModel;
            var data = new DockZoneSerializationData(eDockOrientation.Horizontal);
            data.ChildZones.Add(LeafData());
            data.ChildZones.Add(LeafData());

            zone.BuildFromState(data, _ => manager.BuildNewDisplayElement<FakeDockPanel>().DockingAdapter);

            Assert.AreEqual(eDockOrientation.Horizontal, zone.Orientation);
            Assert.AreEqual(2, zone.Children.Count);
            Assert.IsTrue(zone.Children.All(c => c.DockedContent.Count == 1));
        }

        [TestMethod]
        public void DockGuard_TabDropOfASplitOntoAnEmptyZone_CopiesTheSplit ()
        {
            var manager = new TestDockingManager();
            DockZoneViewModel target = manager.RegisterRoot().ViewModel;
            DockZoneViewModel source = MakeSplitOfTwoLeaves(manager);

            Assert.IsTrue(target.DropAddSiblingIntoDock(source, eDockInsertionDirection.AddToTabbedDisplay));

            Assert.AreEqual(eDockOrientation.Horizontal, target.Orientation);
            Assert.AreEqual(2, target.Children.Count);
        }

        // ===========[ Drop sizing ]===========================================
        [TestMethod]
        public void DockDefect_TabDropOfAnUnmeasuredSplitOntoAnEmptyZone_SizesWithoutNaN ()
        {
            var manager = new TestDockingManager();
            FakeDockZone targetZone = manager.RegisterRoot();
            targetZone.ViewModel.UI = targetZone;
            targetZone.RenderSize = new DockZoneSize(800, 600);
            DockZoneViewModel source = MakeSplitOfTwoLeaves(manager);

            targetZone.ViewModel.DropAddSiblingIntoDock(source, eDockInsertionDirection.AddToTabbedDisplay);

            Assert.IsFalse(
                targetZone.TargetSizeCalls.SelectMany(s => s).Any(double.IsNaN),
                "Children with no measured size yet must not size to 0/0"
            );
        }

        [TestMethod]
        public void DockDefect_TabDropOfAnEmptyZoneOntoAnEmptyZone_SizesNothing ()
        {
            var manager = new TestDockingManager();
            FakeDockZone targetZone = manager.RegisterRoot();
            targetZone.ViewModel.UI = targetZone;
            targetZone.RenderSize = new DockZoneSize(800, 600);

            targetZone.ViewModel.DropAddSiblingIntoDock(new DockZoneViewModel(manager), eDockInsertionDirection.AddToTabbedDisplay);

            Assert.AreEqual(0, targetZone.TargetSizeCalls.Count, "An empty zone is not a split, so there are no children to size");
        }

        // ===========[ Tearoff size round trips ]==============================
        [TestMethod]
        public void DockDefect_SavedAndLoadedTearoff_KeepsItsSize ()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ajut-dock-tests", Guid.NewGuid().ToString("N") + ".layout");
            try
            {
                TypeManagement.TypeIdRegistrar.RegisterTypeId<FakeDockPanel>("ajut-tests-fake-dock-panel");
                var saver = new TestDockingManager { UseRealLayoutFiles = true, PlacementScale = 2.0 };
                saver.RegisterRoot("main");
                saver.RegisterDisplayFactory<FakeDockPanel>();
                var torn = saver.BuildNewDisplayElement<FakeDockPanel>();
                saver.CreateTearoffForPanel(torn.DockingAdapter, 10, 20, 300, 400);
                DockWindowBounds savedBounds = saver.TearoffHosting(torn.DockingAdapter).Bounds;
                saver.SaveDockLayoutToFile(path);

                var loader = new TestDockingManager { UseRealLayoutFiles = true, PlacementScale = 2.0 };
                loader.RegisterRoot("main");
                loader.RegisterDisplayFactory<FakeDockPanel>();
                loader.LoadDockLayoutFromFile(path);

                FakeDockWindow loaded = loader.AllWindows.Single(w => w != loader.RootWindow);
                Assert.AreEqual(savedBounds, loaded.Bounds, "A tearoff must come back the size it was saved, not grow by the placement scale");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [TestMethod]
        public void DockDefect_HiddenAndReshownTearoffPanel_KeepsItsSize ()
        {
            var manager = new TestDockingManager { PlacementScale = 2.0 };
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<FakeDockPanel>(new DockPanelRegistrationRules { SingleInstanceOnly = true, DefaultHideDontClose = true });
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            manager.CreateTearoffForPanel(panel.DockingAdapter, 10, 20, 300, 400);
            FakeDockWindow tearoff = manager.TearoffHosting(panel.DockingAdapter);
            DockWindowBounds before = tearoff.Bounds;
            foreach (FakeDockZone zone in manager.ZonesFor(tearoff))
            {
                zone.ViewModel.UI = zone;
            }

            manager.RemoveOrHidePanel(panel.DockingAdapter);
            manager.AddPanel(typeof(FakeDockPanel));

            Assert.AreEqual(before, manager.TearoffHosting(panel.DockingAdapter).Bounds, "A re-shown panel's tearoff must come back the size it was");
        }

        [TestMethod]
        public void DockDefect_TearoffAtTheRootWindowsPosition_IsPlacedThere ()
        {
            // A negative position means "where the root window is", read in placement units, which creation may not take
            var manager = new TestDockingManager { PositionScale = 2.0 };
            manager.RegisterRoot();
            var panel = manager.BuildNewDisplayElement<FakeDockPanel>();

            manager.CreateTearoffForPanel(panel.DockingAdapter, -1, -1, 300, 400);

            DockWindowBounds placed = manager.TearoffHosting(panel.DockingAdapter).Bounds;
            Assert.AreEqual(manager.RootWindow.Bounds.X, placed.X, "The tearoff lands on the root window, not at a scaled copy of its position");
            Assert.AreEqual(manager.RootWindow.Bounds.Y, placed.Y);
        }

        // ===========[ Dispose ]===============================================
        [TestMethod]
        public void DockDefect_DisposeTwice_TearsDownOnce ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();

            manager.Dispose();
            manager.Dispose();

            Assert.AreEqual(1, manager.DisposingCount, "A second Dispose must do nothing");
        }

        // ===========[ Helpers ]===============================================
        private static string TempLayoutPath () => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ajut-dock-tests", Guid.NewGuid().ToString("N") + ".layout");

        private static DockZoneSerializationData LeafData ()
        {
            return new DockZoneSerializationData(eDockOrientation.Single)
            {
                DisplayState = new[] { new DockDisplaySerializationData { TypeId = "panel" } },
            };
        }

        private static DockZoneViewModel MakeSplitOfTwoLeaves (TestDockingManager manager)
        {
            var split = new DockZoneViewModel(manager);
            split.Configure(eDockOrientation.Horizontal);
            for (int index = 0; index < 2; ++index)
            {
                var leaf = new DockZoneViewModel(manager);
                leaf.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
                split.AddChild(leaf);
            }

            return split;
        }

        // A panel's zone as tall as it is wide, so its length is the same whichever way the split runs
        private static DockZoneViewModel AddZoneWithPanel (TestDockingManager manager, DockZoneViewModel split, double length)
        {
            var zone = new DockZoneViewModel(manager);
            zone.UI = new FakeDockZone(zone) { RenderSize = new DockZoneSize(length, length) };
            split.AddChild(zone);
            zone.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
            return zone;
        }

        // The subscriber's only reference is the adapter's event delegate, so its collection proves the
        // adapter let go
        private static WeakReference AttachClosedSubscriberAndForget (DockingContentAdapterModel adapter)
        {
            var subscriber = new ClosedSubscriber();
            adapter.Closed += subscriber.OnClosed;
            return new WeakReference(subscriber);
        }

        private static void ForceFullCollect ()
        {
            for (int pass = 0; pass < 2; ++pass)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
        }

        private sealed class ClosedSubscriber
        {
            public void OnClosed (object sender, ClosedEventArgs e) { }
        }
    }
}
