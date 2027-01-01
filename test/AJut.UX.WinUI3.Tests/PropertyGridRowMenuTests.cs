namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What a <see cref="PropertyGrid"/> row's right-click menu holds, what its reset acts on, and that it lets go when it closes</summary>
    [TestClass]
    public class PropertyGridRowMenuTests
    {
        private const string kSetToDefault = "Set to default";
        private const string kSeparator = "-";

        [TestMethod]
        public void RowMenu_NothingAdded_OnlyOffersTheReset ()
        {
            Assert.AreEqual(kSetToDefault, DescribeMenu(nameof(Shape.Sides)), "A row away from its default");
            Assert.AreEqual("", DescribeMenu(nameof(Shape.Corners)), "A row at its default");
            Assert.AreEqual("", DescribeMenu(nameof(Shape.Area)), "A row that can't be set");
            Assert.AreEqual("", DescribeMenu(nameof(Shape.Sides), isGridReadOnly: true), "A read-only grid");
        }

        [TestMethod]
        public void RowMenu_ItemsAdded_ComeInTheirOrderAfterTheReset ()
        {
            string[] added = { "Copy", kSeparator, "Bind" };
            const string kAddedAlone = "Copy,-,Bind";
            const string kAddedAfterReset = kSetToDefault + ",-," + kAddedAlone;

            Assert.AreEqual(kAddedAfterReset, DescribeMenu(nameof(Shape.Sides), added: added), "A row away from its default");
            Assert.AreEqual(kAddedAlone, DescribeMenu(nameof(Shape.Corners), added: added), "A row at its default");
            Assert.AreEqual(kAddedAlone, DescribeMenu(nameof(Shape.Area), added: added), "A row that can't be set");
            Assert.AreEqual(kAddedAlone, DescribeMenu(nameof(Shape.Sides), isGridReadOnly: true, added: added), "A read-only grid");
        }

        [TestMethod]
        public void PropertyGrid_RowMenuOpening_AsksForTheRowItOpensOn ()
        {
            GridOutcome outcome = PropertyGridTestGrids.RowMenus;
            Assert.AreEqual(kSetToDefault + ",-,Bind Sides", outcome.OnSides);
            Assert.AreEqual("Bind Corners", outcome.OnCorners, "The next row's menu, with nothing left from the last one");
            Assert.AreEqual("Look at Sides", outcome.OnSidesReadOnly, "The handler is told the grid is read-only");
        }

        [TestMethod]
        public void RowMenu_SetToDefaultPicked_ResetsTheTargetItOpenedOn ()
        {
            int sides = XamlTestThread.Run(() =>
            {
                var shape = new Shape();
                var menu = new PropertyGridRowMenu(new PropertyGridRowMenuOpeningEventArgs(FindTarget(shape, nameof(Shape.Sides)), false));
                ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement((MenuFlyoutItem)menu.Items.Single())).Invoke();
                return shape.Sides;
            });

            Assert.AreEqual(0, sides);
        }

        [TestMethod]
        public void RowMenu_Closed_KeepsNothingAlive ()
        {
            const int kCollectionPasses = 4;
            TargetsAlive alive = XamlTestThread.Run(() =>
            {
                // Every menu outlives the check, so only what a menu lets go of can be collected. In a read-only grid there is no
                //  reset, so the added item alone holds the target.
                PropertyGridRowMenu open = MakeMenuOverAbandonedTarget(true, out WeakReference openTarget);
                PropertyGridRowMenu closed = MakeMenuOverAbandonedTarget(true, out WeakReference closedTarget);
                PropertyGridRowMenu closedWithReset = MakeMenuOverAbandonedTarget(false, out WeakReference closedWithResetTarget);
                closed.Release();
                closedWithReset.Release();
                for (int pass = 0; pass < kCollectionPasses; ++pass)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }

                GC.KeepAlive(open);
                GC.KeepAlive(closed);
                GC.KeepAlive(closedWithReset);
                return new TargetsAlive(openTarget.IsAlive, closedTarget.IsAlive, closedWithResetTarget.IsAlive);
            });

            Assert.IsTrue(alive.OfOpenMenu, "An open menu still has the added item whose click uses the target, so the check can see one held");
            Assert.IsFalse(alive.OfClosedMenu, "A closed menu let go of the added item");
            Assert.IsFalse(alive.OfClosedMenuWithReset, "A closed menu let go of its own target too");
        }

        // ===========[ Helper Methods ]===================================
        private static string DescribeMenu (string property, bool isGridReadOnly = false, params string[] added)
        {
            return XamlTestThread.Run(() =>
            {
                var opening = new PropertyGridRowMenuOpeningEventArgs(FindTarget(new Shape(), property), isGridReadOnly);
                foreach (string text in added)
                {
                    opening.Items.Add(text == kSeparator ? new MenuFlyoutSeparator() : new MenuFlyoutItem { Text = text });
                }

                return Describe(new PropertyGridRowMenu(opening));
            });
        }

        private static string Describe (PropertyGridRowMenu menu)
        {
            return string.Join(",", menu.Items.Select(item => (item as MenuFlyoutItem)?.Text ?? kSeparator));
        }

        // Run by PropertyGridTestGrids, with every other test's grids
        internal static GridOutcome OpenMenusOnAGrid ()
        {
            var grid = new PropertyGrid { SingleItemSource = new Shape() };
            grid.RowMenuOpening += OnRowMenuOpening;
            string onSides = OpenMenuOn(grid, nameof(Shape.Sides));
            string onCorners = OpenMenuOn(grid, nameof(Shape.Corners));
            grid.IsReadOnly = true;
            var outcome = new GridOutcome(onSides, onCorners, OpenMenuOn(grid, nameof(Shape.Sides)));
            grid.RowMenuOpening -= OnRowMenuOpening;
            return outcome;
        }

        private static string OpenMenuOn (PropertyGrid grid, string property)
        {
            return Describe(grid.MakeRowMenu(grid.PropertyTreeItems.OfType<PropertyEditTarget>().Single(target => target.PropertyPathTarget == property)));
        }

        private static void OnRowMenuOpening (object sender, PropertyGridRowMenuOpeningEventArgs e)
        {
            e.Items.Add(new MenuFlyoutItem { Text = (e.IsGridReadOnly ? "Look at " : "Bind ") + e.Target.PropertyPathTarget });
        }

        private static PropertyEditTarget FindTarget (Shape shape, string property)
        {
            // A grid sets its targets up, which is when one first works out whether it is at its default
            PropertyEditTarget found = PropertyEditTarget.GenerateForPropertiesOf(shape).Single(target => target.PropertyPathTarget == property);
            found.Setup();
            return found;
        }

        // Kept out of line so no local in the caller holds the target
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static PropertyGridRowMenu MakeMenuOverAbandonedTarget (bool isGridReadOnly, out WeakReference abandoned)
        {
            PropertyEditTarget target = FindTarget(new Shape(), nameof(Shape.Sides));
            abandoned = new WeakReference(target);

            var opening = new PropertyGridRowMenuOpeningEventArgs(target, isGridReadOnly);
            var added = new MenuFlyoutItem { Text = "Clear" };
            added.Click += (sender, e) => target.EditValue = 0;
            opening.Items.Add(added);
            return new PropertyGridRowMenu(opening);
        }

        // ===========[ Subclasses/structs ]===================================
        public class Shape
        {
            public int Sides { get; set; } = 4;
            public int Corners { get; set; }

            [PGShowReadonly]
            public int Area { get; } = 12;
        }

        private sealed record TargetsAlive (bool OfOpenMenu, bool OfClosedMenu, bool OfClosedMenuWithReset);
        internal sealed record GridOutcome (string OnSides, string OnCorners, string OnSidesReadOnly);
    }
}
