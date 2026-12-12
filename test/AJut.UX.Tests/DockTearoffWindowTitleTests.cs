namespace AJut.UX.Tests
{
    using System.Linq;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// A tearoff window's title: which panel titles it, what text it gets, and that it follows the selection and the panel's
    /// title until the tearoff closes
    /// </summary>
    [TestClass]
    public class DockTearoffWindowTitleTests
    {
        [TestMethod]
        public void DockTearoffTitle_SelectedTab_TheTornOffPanelTitlesItsWindow ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Inspector");

            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            Assert.AreEqual("Inspector", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_SelectedTab_SelectingAnotherTabRetitlesTheWindow ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel first = AddPanel(manager, root, "First");
            FakeDockWindow tearoff = manager.DoTearoff(first, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = first.DockingAdapter.Location;

            FakeDockPanel second = manager.BuildNewDisplayElement<FakeDockPanel>();
            second.DockingAdapter.TitleContent = "Second";
            tearoffZone.AddDockedContent(second);
            tearoffZone.SelectedIndex = tearoffZone.DockedContent.IndexOf(second.DockingAdapter);
            Assert.AreEqual("Second", tearoff.Title);

            tearoffZone.SelectedIndex = tearoffZone.DockedContent.IndexOf(first.DockingAdapter);
            Assert.AreEqual("First", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_SelectedTab_RenamingTheSelectedPanelRetitlesTheWindow ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = AddPanel(manager, root, "Untitled");
            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;

            panel.DockingAdapter.TitleContent = "Level 3";

            Assert.AreEqual("Level 3", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_SelectedTab_RenamingAPanelBehindTheSelectedOneLeavesTheTitle ()
        {
            var manager = new TestDockingManager();
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel shown = AddPanel(manager, root, "Shown");
            FakeDockWindow tearoff = manager.DoTearoff(shown, new DockWindowBounds(0, 0, 100, 100)).Value;
            DockZoneViewModel tearoffZone = shown.DockingAdapter.Location;
            FakeDockPanel behind = manager.BuildNewDisplayElement<FakeDockPanel>();
            behind.DockingAdapter.TitleContent = "Behind";
            tearoffZone.AddDockedContent(behind);
            tearoffZone.SelectedIndex = tearoffZone.DockedContent.IndexOf(shown.DockingAdapter);

            behind.DockingAdapter.TitleContent = "Behind, renamed";

            Assert.AreEqual("Shown", tearoff.Title);
        }

        [TestMethod]
        public void DockTearoffTitle_SelectedTab_APanelTitleThatIsNotTextFallsBackToTheFixedTitleThenTheRootWindows ()
        {
            var manager = new TestDockingManager { FixedTearoffWindowTitle = "Level Editor" };
            FakeDockZone root = manager.RegisterRoot();
            FakeDockPanel panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            panel.DockingAdapter.TitleContent = new object();
            root.ViewModel.AddDockedContent(panel);

            FakeDockWindow tearoff = manager.DoTearoff(panel, new DockWindowBounds(0, 0, 100, 100)).Value;
            Assert.AreEqual("Level Editor", tearoff.Title);

            manager.FixedTearoffWindowTitle = string.Empty;
            manager.RefreshTitles();
            Assert.AreEqual(manager.RootWindow.Name, tearoff.Title);
        }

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

        [TestMethod]
        public void DockTearoffTitle_Pick_AnEmptyPanelTitleFallsBack ()
        {
            var adapter = new TestDockingManager().BuildNewDisplayElement<FakeDockPanel>().DockingAdapter;
            adapter.TitleContent = string.Empty;

            Assert.AreEqual(
                "Level Editor",
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.SelectedTab, adapter, "Level Editor", "Main")
            );
            Assert.AreEqual(
                "Main",
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.SelectedTab, null, null, "Main")
            );
            Assert.AreEqual(
                string.Empty,
                DockTearoffWindowTitle.Pick(eTearoffWindowTitleStyle.Fixed, null, null, null)
            );
        }

        // ===========[ Helpers ]===============================================
        private static FakeDockPanel AddPanel (TestDockingManager manager, FakeDockZone root, string title)
        {
            FakeDockPanel panel = manager.BuildNewDisplayElement<FakeDockPanel>();
            panel.DockingAdapter.TitleContent = title;
            root.ViewModel.AddDockedContent(panel);
            return panel;
        }
    }
}
