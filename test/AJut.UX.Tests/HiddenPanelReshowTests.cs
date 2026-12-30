namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Where a hidden panel comes back: in its tabs or its split, beside what it sat beside, whatever order panels are hidden
    /// and shown in. Layouts are compared as text (see <see cref="Describe"/>).
    /// </summary>
    [TestClass]
    public class HiddenPanelReshowTests
    {
        // ===========[ Toggling ]==============================================
        [TestMethod]
        public void HiddenPanel_TogglePanel_HidesAShownPanel_AndShowsItAgain ()
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            manager.AddPanel(typeof(PanelA));
            IDockableDisplayElement panel = manager.EnumerateDisplays().Single();

            manager.TogglePanel(typeof(PanelA));
            Assert.AreEqual("-", Describe(root), "Toggling a panel that shows hides it");
            Assert.IsFalse(manager.UISyncVM.FindEntry(typeof(PanelA)).HasActiveInstance);

            manager.TogglePanel(typeof(PanelA));
            Assert.AreSame(panel, manager.EnumerateDisplays().Single(), "Toggling it again shows the same panel");
            Assert.IsTrue(manager.UISyncVM.FindEntry(typeof(PanelA)).HasActiveInstance);
        }

        [TestMethod]
        public void HiddenPanel_TogglePanel_NotShownYet_AddsIt ()
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);

            manager.TogglePanel(typeof(PanelA));

            Assert.AreEqual("A", Describe(root));
        }

        [TestMethod]
        public void HiddenPanel_TogglePanel_OfAMultiInstanceType_AddsAnother ()
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            manager.RegisterDisplayFactory<FakeDockPanel>();

            manager.TogglePanel(typeof(FakeDockPanel));
            manager.TogglePanel(typeof(FakeDockPanel));

            Assert.AreEqual(2, root.DockedContent.Count);
        }

        [TestMethod]
        public void HiddenPanel_ToggleRequest_ThatThePanelRefuses_SaysItStillShows ()
        {
            var manager = new TestDockingManager();
            manager.RegisterRoot();
            manager.RegisterDisplayFactory<VetoingFakeDockPanel>(new DockPanelRegistrationRules { SingleInstanceOnly = true });
            manager.AddPanel(typeof(VetoingFakeDockPanel));
            ((VetoingFakeDockPanel)manager.EnumerateDisplays().Single()).HookVeto();

            Assert.IsTrue(manager.UISyncVM.RequestSetToggleState(typeof(VetoingFakeDockPanel)), "The panel refused to close, so it still shows");
            Assert.AreEqual(1, manager.EnumerateDisplays().Count());
        }

        // ===========[ Back where it was ]=====================================
        [TestMethod]
        [DataRow(0, DisplayName = "First tab")]
        [DataRow(1, DisplayName = "Middle tab")]
        [DataRow(2, DisplayName = "Last tab")]
        public void HiddenPanel_FromATab_ComesBackAtItsTab_Selected (int tab)
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            AddTabs(manager, root, typeof(PanelA), typeof(PanelB), typeof(PanelC));

            Reshow(manager, new[] { typeof(PanelA), typeof(PanelB), typeof(PanelC) }[tab]);

            Assert.AreEqual("(A, B, C)", Describe(root));
            Assert.AreEqual(tab, root.SelectedIndex, "The panel asked for is the one to see");
        }

        [TestMethod]
        [DataRow(typeof(PanelA), DisplayName = "First")]
        [DataRow(typeof(PanelB), DisplayName = "Middle")]
        [DataRow(typeof(PanelC), DisplayName = "Last")]
        public void HiddenPanel_AloneInItsPlaceInASplit_ComesBackThere (Type hidden)
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            BuildRow(manager, root, typeof(PanelA), typeof(PanelB), typeof(PanelC));

            Reshow(manager, hidden);

            Assert.AreEqual("H[A, B, C]", Describe(root));
        }

        [TestMethod]
        [DataRow(typeof(PanelA), DisplayName = "Beside the nested split")]
        [DataRow(typeof(PanelB), DisplayName = "On top in it")]
        [DataRow(typeof(PanelC), DisplayName = "On the bottom in it")]
        public void HiddenPanel_InANestedSplit_ComesBackThere (Type hidden)
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            BuildRow(manager, root, typeof(PanelA), typeof(PanelB));
            Dock(manager, ZoneOf(manager, typeof(PanelB)), typeof(PanelC), eDockInsertionDirection.Bottom);
            Assert.AreEqual("H[A, V[B, C]]", Describe(root));

            Reshow(manager, hidden);

            Assert.AreEqual("H[A, V[B, C]]", Describe(root));
        }

        [TestMethod]
        [DataRow("ABC", "ABC")]
        [DataRow("ABC", "CBA")]
        [DataRow("ABC", "BCA")]
        [DataRow("ABC", "ACB")]
        [DataRow("BAC", "ABC")]
        [DataRow("BAC", "CAB")]
        [DataRow("CAB", "BAC")]
        [DataRow("AB", "AB")]
        [DataRow("AB", "BA")]
        public void HiddenPanels_EveryOneHiddenThenShown_AreBackInTheirPlaces (string hideOrder, string showOrder)
        {
            foreach (string layout in new[] { "row", "nested", "tabs" })
            {
                TestDockingManager manager = MakeManager(out DockZoneViewModel root);
                if (layout == "tabs")
                {
                    AddTabs(manager, root, typeof(PanelA), typeof(PanelB), typeof(PanelC));
                }
                else
                {
                    BuildRow(manager, root, typeof(PanelA), typeof(PanelC));
                    Dock(manager, ZoneOf(manager, typeof(PanelA)), typeof(PanelB), layout == "row" ? eDockInsertionDirection.Right : eDockInsertionDirection.Bottom);
                }

                string before = Describe(root);
                foreach (char panel in hideOrder)
                {
                    Hide(manager, TypeFor(panel));
                }

                foreach (char panel in showOrder)
                {
                    Show(manager, TypeFor(panel));
                }

                Assert.AreEqual(before, Describe(root), $"{layout}: hidden in the order {hideOrder}, shown in the order {showOrder}");
            }
        }

        [TestMethod]
        public void HiddenPanels_FourInAGrid_AreBackInTheirPlaces_WhateverTheOrder ()
        {
            foreach (string hideOrder in OrdersOf("ABCD"))
            {
                // Some of them hidden, then all of them
                for (int count = 2; count <= hideOrder.Length; ++count)
                {
                    string hidden = hideOrder.Substring(0, count);
                    foreach (string showOrder in OrdersOf(hidden))
                    {
                        TestDockingManager manager = MakeManager(out DockZoneViewModel root);
                        BuildRow(manager, root, typeof(PanelA), typeof(PanelB));
                        Dock(manager, ZoneOf(manager, typeof(PanelA)), typeof(PanelC), eDockInsertionDirection.Bottom);
                        Dock(manager, ZoneOf(manager, typeof(PanelB)), typeof(PanelD), eDockInsertionDirection.Bottom);

                        foreach (char panel in hidden)
                        {
                            Hide(manager, TypeFor(panel));
                        }

                        foreach (char panel in showOrder)
                        {
                            Show(manager, TypeFor(panel));
                        }

                        Assert.AreEqual("H[V[A, C], V[B, D]]", Describe(root), $"Hidden in the order {hidden}, shown in the order {showOrder}");
                    }
                }
            }
        }

        [TestMethod]
        public void HiddenPanel_TakesTheShareOfTheSplitItHad ()
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            BuildRow(manager, root, typeof(PanelA), typeof(PanelB));
            var rootUI = new FakeDockZone(root) { RenderSize = new DockZoneSize(1000, 500) };
            root.UI = rootUI;
            root.Children[0].UI = new FakeDockZone(root.Children[0]) { RenderSize = new DockZoneSize(250, 500) };
            root.Children[1].UI = new FakeDockZone(root.Children[1]) { RenderSize = new DockZoneSize(750, 500) };

            // The window doubles in width while it is hidden
            Hide(manager, typeof(PanelA));
            rootUI.RenderSize = new DockZoneSize(2000, 500);
            Show(manager, typeof(PanelA));

            Assert.AreEqual("H[A, B]", Describe(root));
            CollectionAssert.AreEqual(new[] { 500.0, 1500.0 }, rootUI.TargetSizeCalls.Last());
        }

        // ===========[ When its place has changed ]============================
        [TestMethod]
        public void HiddenPanel_WhoseTabmateMovedToATearoff_StaysInTheRootWindow ()
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            BuildRow(manager, root, typeof(PanelA), typeof(PanelC));
            Dock(manager, ZoneOf(manager, typeof(PanelA)), typeof(PanelB), eDockInsertionDirection.AddToTabbedDisplay);
            Assert.AreEqual("H[(A, B), C]", Describe(root));

            Hide(manager, typeof(PanelA));
            manager.DoTearoff(PanelOf(manager, typeof(PanelB)), new DockWindowBounds(0, 0, 10, 10));
            Show(manager, typeof(PanelA));

            Assert.AreEqual("H[A, C]", Describe(root), "The tabs it was in are gone, so it goes back to where they were");
        }

        [TestMethod]
        public void HiddenPanel_AfterALayoutLoadReplacedEverything_StillDocksInTheRootWindow ()
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            BuildRow(manager, root, typeof(PanelA), typeof(PanelB));
            Hide(manager, typeof(PanelA));
            manager.ClearForLoad();
            BuildRow(manager, root, typeof(PanelC), typeof(PanelD));

            Show(manager, typeof(PanelA));

            Assert.AreEqual(root, RootOf(ZoneOf(manager, typeof(PanelA))), "Nothing it sat beside is left, and it still belongs in the root window");
            Assert.AreEqual(1, manager.AllWindows.Count);
        }

        // ===========[ Tearoffs ]==============================================
        [TestMethod]
        public void HiddenPanel_FromASplitTearoffStillOpen_ComesBackInItsSplit ()
        {
            TestDockingManager manager = MakeManager(out _);
            DockZoneViewModel tearoffRoot = TearOffRow(manager, typeof(PanelA), typeof(PanelB), typeof(PanelC));

            Reshow(manager, typeof(PanelB));

            Assert.AreEqual("H[A, B, C]", Describe(tearoffRoot));
        }

        [TestMethod]
        [DataRow("AB", "AB")]
        [DataRow("AB", "BA")]
        public void HiddenPanels_FromATearoffThatClosed_ComeBackTogetherInOne (string hideOrder, string showOrder)
        {
            TestDockingManager manager = MakeManager(out DockZoneViewModel root);
            TearOffRow(manager, typeof(PanelA), typeof(PanelB));
            DockWindowBounds before = manager.AllWindows.Last().Bounds;

            foreach (char panel in hideOrder)
            {
                Hide(manager, TypeFor(panel));
            }

            Assert.AreEqual(1, manager.AllWindows.Count, "The empty tearoff closes");
            foreach (char panel in showOrder)
            {
                Show(manager, TypeFor(panel));
            }

            Assert.AreEqual("-", Describe(root));
            Assert.AreEqual(2, manager.AllWindows.Count, "Both go back in one window");
            Assert.AreEqual("H[A, B]", Describe(RootOf(ZoneOf(manager, typeof(PanelA)))));
            Assert.AreEqual(before, manager.AllWindows.Last().Bounds);
        }

        [TestMethod]
        public void HiddenPanel_FromATearoffOnAMonitorLeftOfTheMainOne_ComesBackThere ()
        {
            // Screen positions left of or above the main monitor are negative
            TestDockingManager manager = MakeManager(out _);
            manager.AddPanel(typeof(PanelA));
            manager.DoTearoff(PanelOf(manager, typeof(PanelA)), new DockWindowBounds(-1500, -40, 300, 200));

            Reshow(manager, typeof(PanelA));

            Assert.AreEqual(new DockWindowBounds(-1500, -40, 300, 200), manager.AllWindows.Last().Bounds);
        }

        // ===========[ Helpers ]===============================================
        private static TestDockingManager MakeManager (out DockZoneViewModel root)
        {
            var manager = new TestDockingManager();
            root = manager.RegisterRoot().ViewModel;
            var rules = new DockPanelRegistrationRules { SingleInstanceOnly = true, DefaultHideDontClose = true };
            manager.RegisterDisplayFactory<PanelA>(rules);
            manager.RegisterDisplayFactory<PanelB>(rules);
            manager.RegisterDisplayFactory<PanelC>(rules);
            manager.RegisterDisplayFactory<PanelD>(rules);
            return manager;
        }

        private static void AddTabs (TestDockingManager manager, DockZoneViewModel zone, params Type[] panels)
        {
            foreach (Type panel in panels)
            {
                manager.DockNewPanel(panel, zone);
            }
        }

        // The panels side by side, left to right
        private static void BuildRow (TestDockingManager manager, DockZoneViewModel root, params Type[] panels)
        {
            manager.DockNewPanel(panels[0], root);
            for (int index = 1; index < panels.Length; ++index)
            {
                Dock(manager, ZoneOf(manager, panels[index - 1]), panels[index], eDockInsertionDirection.Right);
            }
        }

        private static DockZoneViewModel TearOffRow (TestDockingManager manager, params Type[] panels)
        {
            manager.AddPanel(panels[0]);
            manager.DoTearoff(PanelOf(manager, panels[0]), new DockWindowBounds(10, 20, 300, 200));
            DockZoneViewModel tearoffRoot = ZoneOf(manager, panels[0]);
            for (int index = 1; index < panels.Length; ++index)
            {
                Dock(manager, ZoneOf(manager, panels[index - 1]), panels[index], eDockInsertionDirection.Right);
            }

            return tearoffRoot;
        }

        // Docks a new panel the way a drop does
        private static void Dock (TestDockingManager manager, DockZoneViewModel target, Type panel, eDockInsertionDirection direction)
        {
            var dropped = new DockZoneViewModel(manager);
            manager.DockNewPanel(panel, dropped);
            Assert.IsTrue(target.DropAddSiblingIntoDock(dropped, direction));
        }

        private static void Hide (TestDockingManager manager, Type panel) => manager.RemoveOrHidePanel(PanelOf(manager, panel).DockingAdapter);

        private static void Show (TestDockingManager manager, Type panel) => manager.AddPanel(panel);

        private static void Reshow (TestDockingManager manager, Type panel)
        {
            Hide(manager, panel);
            Show(manager, panel);
        }

        private static IEnumerable<string> OrdersOf (string panels)
            => panels.Length <= 1
                ? new[] { panels }
                : panels.SelectMany((panel, index) => OrdersOf(panels.Remove(index, 1)).Select(rest => panel + rest));

        private static IDockableDisplayElement PanelOf (TestDockingManager manager, Type panel) => manager.EnumerateDisplays().Single(display => display.GetType() == panel);

        private static DockZoneViewModel ZoneOf (TestDockingManager manager, Type panel) => PanelOf(manager, panel).DockingAdapter.Location;

        private static DockZoneViewModel RootOf (DockZoneViewModel zone) => zone.Parent == null ? zone : RootOf(zone.Parent);

        private static Type TypeFor (char panel) => panel switch
        {
            'A' => typeof(PanelA),
            'B' => typeof(PanelB),
            'C' => typeof(PanelC),
            _ => typeof(PanelD),
        };

        // A zone tree as text: "A" for a panel alone, "(A, B)" for tabs, "H[A, B]" for a side by side split, "V[A, B]" for a
        //  stacked one, and "-" for an empty zone
        private static string Describe (DockZoneViewModel zone)
        {
            if (zone.Children.Count > 0)
            {
                string kind = zone.Orientation == eDockOrientation.Horizontal ? "H" : "V";
                return $"{kind}[{string.Join(", ", zone.Children.Select(Describe))}]";
            }

            string panels = string.Join(", ", zone.DockedContent.Select(adapter => adapter.Display.GetType().Name.Replace("Panel", string.Empty)));
            return zone.DockedContent.Count switch
            {
                0 => "-",
                1 => panels,
                _ => $"({panels})",
            };
        }

        // ===========[ Subclasses/structs ]====================================
        public class PanelA : FakeDockPanel { }
        public class PanelB : FakeDockPanel { }
        public class PanelC : FakeDockPanel { }
        public class PanelD : FakeDockPanel { }
    }
}
