namespace AJut.UX.Tests
{
    using System.Linq;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// A tearoff window's title: which panels title it, what text it gets under each title style, and that it follows its
    /// panels and their titles until the tearoff closes
    /// </summary>
    [TestClass]
    public class DockTearoffWindowTitleTests
    {
        // ===========[ First ]=================================================
        [TestMethod]
        public void DockTearoffTitle_First_TheTornOffPanelTitlesItsWindow ()
        {
            var manager = new TestDockingManager { TearoffWindowTitleStyle = eTearoffWindowTitleStyle.First };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");

            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            Assert.AreEqual("Inspector", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_First_SelectingAnotherTabLeavesTheFirstPanelsTitle ()
        {
            var manager = new TestDockingManager { TearoffWindowTitleStyle = eTearoffWindowTitleStyle.First };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "First");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;

            FakeDockPanel second = AddToZone(manager, tearoffZone, "Second");
            tearoffZone.SelectedIndex = tearoffZone.DockedContent.IndexOf(second.DockingAdapter);

            Assert.AreEqual("First", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_First_RenamingTheFirstPanelRetitlesTheWindow ()
        {
            var manager = new TestDockingManager { TearoffWindowTitleStyle = eTearoffWindowTitleStyle.First };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Untitled");
            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            panel.DockingAdapter.TitleContent = "Level 3";

            Assert.AreEqual("Level 3", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_First_RenamingAPanelAfterTheFirstLeavesTheTitle ()
        {
            var manager = new TestDockingManager { TearoffWindowTitleStyle = eTearoffWindowTitleStyle.First };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "First");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            FakeDockPanel later = AddToZone(manager, first.DockingAdapter.Location, "Later");

            later.DockingAdapter.TitleContent = "Later, renamed";

            Assert.AreEqual("First", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_First_AFirstPanelTitledInSomethingOtherThanTextIsPassedOver ()
        {
            var manager = new TestDockingManager { TearoffWindowTitleStyle = eTearoffWindowTitleStyle.First };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel unnamed = AddPanel(manager, root, new object());
            FakeDockWindow tearoff = manager.DoTearoff(unnamed, new DockWindowBounds(0, 0, 100, 100)).Value;

            AddToZone(manager, unnamed.DockingAdapter.Location, "Named");

            Assert.AreEqual("Named", tearoff.Title);
        }

        // ===========[ Summary ]===============================================
        [TestMethod]
        public void DockTearoffTitle_Summary_IsTheDefault ()
        {
            Assert.AreEqual(eTearoffWindowTitleStyle.Summary, new TestDockingManager().TearoffWindowTitleStyle);
            Assert.AreEqual(2, DockTearoffWindowTitle.kDefaultSummaryLimit);
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_OnePanelIsTitledByItsTitleAlone ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");

            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            Assert.AreEqual("Inspector", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_UpToTheLimitListsEveryPanelInOrderThenCountsTheRest ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "Panel A");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;

            AddToZone(manager, tearoffZone, "Panel B");
            Assert.AreEqual("Panel A, Panel B", tearoff.Title);

            AddToZone(manager, tearoffZone, "Panel C");
            Assert.AreEqual("Panel A +2", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_PastTheLimitIsTheFirstPanelAndHowManyMore ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "Panel A");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;
            AddToZone(manager, tearoffZone, "Panel B");
            AddToZone(manager, tearoffZone, "Panel C");

            AddToZone(manager, tearoffZone, "Panel D");

            Assert.AreEqual("Panel A +3", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_ChangingTheLimitRetitlesOnRefresh ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "Panel A");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;
            AddToZone(manager, tearoffZone, "Panel B");
            AddToZone(manager, tearoffZone, "Panel C");

            manager.TearoffWindowTitleSummaryLimit = 3;
            manager.RefreshTitles();

            Assert.AreEqual("Panel A, Panel B, Panel C", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_RenamingAnyPanelRetitlesTheWindow ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "Panel A");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            FakeDockPanel second = AddToZone(manager, first.DockingAdapter.Location, "Panel B");

            second.DockingAdapter.TitleContent = "Panel B, renamed";

            Assert.AreEqual("Panel A, Panel B, renamed", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_APanelTakenOutIsNoLongerListed ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "Panel A");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;
            FakeDockPanel second = AddToZone(manager, tearoffZone, "Panel B");

            tearoffZone.RemoveDockedContent(second.DockingAdapter);
            int titledBefore = manager.TitledWindows.Count;
            second.DockingAdapter.TitleContent = "Panel B, renamed";

            Assert.AreEqual("Panel A", tearoff.Title);
            Assert.AreEqual(titledBefore, manager.TitledWindows.Count, "A panel taken out still retitles the tearoff");
        }

        [TestMethod]
        public void DockTearoffTitle_Summary_PanelsTitledInSomethingOtherThanTextAreLeftOut ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "Panel A");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;

            AddToZone(manager, tearoffZone, new object());
            AddToZone(manager, tearoffZone, string.Empty);
            AddToZone(manager, tearoffZone, "Panel B");

            Assert.AreEqual("Panel A, Panel B", tearoff.Title);
        }

        // ===========[ Fixed, and falling back ]===============================
        [TestMethod]
        public void DockTearoffTitle_Fixed_EveryTearoffTakesTheFixedTitle ()
        {
            var manager = new TestDockingManager
            {
                TearoffWindowTitleStyle = eTearoffWindowTitleStyle.Fixed,
                FixedTearoffWindowTitle = "Level Editor",
            };

            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "First");
            FakeDockPanel second = AddPanel(manager, root, "Second");

            FakeDockWindow firstTearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            FakeDockWindow secondTearoff = manager.DoTearoff(second, new DockWindowBounds(0, 0, 100, 100)).Value;
            first.DockingAdapter.TitleContent = "First, renamed";

            Assert.AreEqual("Level Editor", firstTearoff.Title);
            Assert.AreEqual("Level Editor", secondTearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_NoPanelTitledInText_FallsBackToTheFixedTitleThenTheRootWindows ()
        {
            var manager = new TestDockingManager { FixedTearoffWindowTitle = "Level Editor" };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, new object());

            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;
            Assert.AreEqual("Level Editor", tearoff.Title);

            manager.FixedTearoffWindowTitle = string.Empty;
            manager.RefreshTitles();
            Assert.AreEqual(manager.RootWindow.Name, tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_ChangingTheStyle_RetitlesEveryTearoffOnRefresh ()
        {
            var manager = new TestDockingManager { FixedTearoffWindowTitle = "Level Editor" };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");
            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            manager.TearoffWindowTitleStyle = eTearoffWindowTitleStyle.Fixed;
            manager.RefreshTitles();

            Assert.AreEqual("Level Editor", tearoff.Title);
        }

        // ===========[ Pick ]==================================================
        [TestMethod]
        public void DockTearoffTitle_Pick_SummaryLimitBelowOneCountsAsOne ()
        {
            var manager = new TestDockingManager();
            var panelA = manager.BuildNewDisplayElement<FakeDockPanel>().DockingAdapter;
            panelA.TitleContent = "Panel A";
            var panelB = manager.BuildNewDisplayElement<FakeDockPanel>().DockingAdapter;
            panelB.TitleContent = "Panel B";

            Assert.AreEqual(
                "Panel A",
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.Summary, new[] { panelA }, null, "Main", 0)
            );
            Assert.AreEqual(
                "Panel A +1",
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.Summary, new[] { panelA, panelB }, null, "Main", 0)
            );
        }

        [TestMethod]
        public void DockTearoffTitle_Pick_NoPanelsFallsBack ()
        {
            Assert.AreEqual(
                "Level Editor",
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.Summary, new DockingContentAdapterModel[0], "Level Editor", "Main", 3)
            );
            Assert.AreEqual(
                "Main",
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.First, null, null, "Main", 3)
            );
            Assert.AreEqual(
                string.Empty,
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.Fixed, null, null, null, 3)
            );
        }

        // ===========[ Closed tearoffs ]=======================================
        [TestMethod]
        public void DockTearoffTitle_APanelDroppedBackIntoTheRootWindow_NoLongerRetitlesTheTearoffItLeft ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");
            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            manager.Drop(
                root.ViewModel,
                panel.DockingAdapter.Location,
                eDockInsertionDirection.AddToTabbedDisplay,
                tearoff,
                manager.RootWindow
            );
            Assert.IsTrue(tearoff.IsClosed);
            int titledBefore = manager.TitledWindows.Count;

            panel.DockingAdapter.TitleContent = "Inspector, renamed";

            Assert.AreEqual(titledBefore, manager.TitledWindows.Count, "A closed tearoff was titled again");
        }

        [TestMethod]
        public void DockTearoffTitle_TearoffsClosedWithTheRootWindow_AreNeverTitledAgain ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");
            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            manager.RootWindowClosed();
            int titledBefore = manager.TitledWindows.Count;
            panel.DockingAdapter.TitleContent = "Inspector, renamed";

            Assert.IsTrue(tearoff.IsClosed);
            Assert.AreEqual(
                titledBefore,
                manager.TitledWindows.Count,
                "A closed tearoff still follows its panel's title"
            );
        }

        [TestMethod]
        public void DockTearoffTitle_ATearoffClosedOutsideTheManager_IsNotTitledWhileItIsForgotten ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");
            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;
            int titledBefore = manager.TitledWindows.Count;

            manager.CloseOutsideTheManager(tearoff);
            manager.RootWindowClosed();

            Assert.IsFalse(
                manager.TitledWindows.Skip(titledBefore).Contains(tearoff.Name),
                "A window already gone was titled as it was forgotten"
            );
        }

        // ===========[ Helpers ]===============================================
        private static FakeDockPanel AddPanel (TestDockingManager manager, FakeDockZone root, object title)
        {
            return AddToZone(manager, root.ViewModel, title);
        }

        private static FakeDockPanel AddToZone (TestDockingManager manager, DockZoneViewModel zone, object title)
        {
            FakeDockPanel panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            panel.DockingAdapter.TitleContent = title;
            zone.AddDockedContent(panel);
            return panel;
        }
    }
}
