namespace AJut.UX.Tests
{
    using System.Windows.Data;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Which tab WPF's tab headers show once a canceled drag puts a panel back in its zone's tabs. The headers choose the
    /// panel the zone shows, and keep a selection of their own bound to the zone's. WPF objects need an STA thread, so each
    /// test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfDockCanceledTabDragTests
    {
        [TestMethod]
        [DataRow(3, 0, 0, DisplayName = "Of three: the first tab, selected")]
        [DataRow(3, 1, 1, DisplayName = "Of three: the middle tab, selected")]
        [DataRow(3, 2, 2, DisplayName = "Of three: the last tab, selected")]
        [DataRow(3, 0, 1, DisplayName = "Of three: the first tab, with the middle one selected")]
        [DataRow(3, 0, 2, DisplayName = "Of three: the first tab, with the last one selected")]
        [DataRow(3, 1, 0, DisplayName = "Of three: the middle tab, with the first one selected")]
        [DataRow(3, 1, 2, DisplayName = "Of three: the middle tab, with the last one selected")]
        [DataRow(3, 2, 1, DisplayName = "Of three: the last tab, with the middle one selected")]
        [DataRow(2, 0, 0, DisplayName = "Of two: the first tab, selected")]
        [DataRow(2, 0, 1, DisplayName = "Of two: the first tab, with the last one selected")]
        [DataRow(2, 1, 0, DisplayName = "Of two: the last tab, with the first one selected")]
        public void WpfDockDrag_CanceledTabDrag_ShowsTheTabThatWasSelected (int tabCount, int draggedIndex, int selectedIndex)
        {
            StaTestThread.Run(() =>
            {
                // 1. The tabs, with headers bound to the zone the way DockZone's template binds them
                var manager = new TestDockingManager();
                DockZoneViewModel zone = manager.RegisterRoot().ViewModel;
                for (int index = 0; index < tabCount; ++index)
                {
                    zone.AddDockedContent(manager.BuildNewDisplayElement<FakeDockPanel>());
                }

                var headers = new DockZoneTabHeadersControl();
                BindingOperations.SetBinding(headers, DockZoneTabHeadersControl.HeaderItemsSourceProperty, new Binding(nameof(DockZoneViewModel.DockedContent)) { Source = zone });
                BindingOperations.SetBinding(headers, DockZoneTabHeadersControl.SelectedIndexProperty, new Binding(nameof(DockZoneViewModel.SelectedIndex)) { Source = zone, Mode = BindingMode.TwoWay });
                zone.SelectedIndex = selectedIndex;
                DockingContentAdapterModel selected = zone.DockedContent[selectedIndex];
                DockingContentAdapterModel dragged = zone.DockedContent[draggedIndex];
                Assert.AreSame(selected, headers.SelectedItem.Adapter, "The headers start on the zone's selected tab");

                // 2. One is dragged out, and the drag is canceled
                DockDragOrigin origin = DockDragOrigin.ForPanel(dragged);
                FakeDockWindow tearoff = manager.DoTearoff(dragged.Display, new DockWindowBounds(50, 50, 300, 200)).Value;
                Assert.IsTrue(manager.ReturnCanceled(origin, dragged.Location, tearoff));

                // 3. The zone and its headers agree on the tab that was selected
                Assert.AreEqual(selectedIndex, zone.SelectedIndex);
                Assert.AreSame(selected, zone.DockedContent[selectedIndex]);
                Assert.AreSame(selected, headers.SelectedItem?.Adapter, "The headers show another tab than the zone says is selected");
            });
        }
    }
}
