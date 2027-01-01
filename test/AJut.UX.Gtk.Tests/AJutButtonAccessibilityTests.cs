namespace AJut.UX.Tests
{
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What a screen reader is told about the button family, by GTK's own account of it</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AJutButtonAccessibilityTests
    {
        private TestWindow m_window;

        [TestCleanup]
        public void Teardown () => GtkTestThread.Run(() => m_window?.Dispose());

        [TestMethod]
        public void AccessibleRole_EachOfTheFamily_IsTheStockButtonsOwn ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            AJutToggleButton toggle = GtkTestThread.Run(AJutToggleButton.New);
            AJutRepeatButton repeat = GtkTestThread.Run(AJutRepeatButton.New);
            this.Show(button, toggle, repeat);

            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(Gtk.AccessibleRole.Button, button.GetAccessibleRole());
                Assert.AreEqual(Gtk.AccessibleRole.ToggleButton, toggle.GetAccessibleRole());
                Assert.AreEqual(Gtk.AccessibleRole.Button, repeat.GetAccessibleRole());
            });
        }

        [TestMethod]
        public void Title_SetChangedAndCleared_IsTheAccessibleName ()
        {
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            GtkTestThread.Run(() => button.Title = "Before it shows");
            this.Show(button);

            GtkTestThread.Run(() =>
            {
                Assert.IsNull(GtkAccessibleNative.CheckName(button, "Before it shows"));
                button.Title = "Changed";
                Assert.IsNull(GtkAccessibleNative.CheckName(button, "Changed"));
                Assert.IsNotNull(GtkAccessibleNative.CheckName(button, "Before it shows"), "GTK's check says so when a name is wrong");

                button.Title = null;
                Assert.IsFalse(Gtk.Functions.TestAccessibleHasProperty(button, Gtk.AccessibleProperty.Label), "With no title the name is left to the tooltip");
            });
        }

        [TestMethod]
        public void IsChecked_ByAClickAndFromCode_IsThePressedState ()
        {
            AJutToggleButton toggle = GtkTestThread.Run(AJutToggleButton.New);
            GtkTestThread.Run(() => toggle.Title = "Toggle");
            this.Show(toggle);
            Assert.IsNull(GtkTestThread.Run(() => GtkAccessibleNative.CheckPressed(toggle, false)));

            HiddenPointer.Click(toggle);
            GtkTestThread.WaitUntil(() => toggle.IsChecked, "the click checked it");
            Assert.IsNull(GtkTestThread.Run(() => GtkAccessibleNative.CheckPressed(toggle, true)));

            GtkTestThread.Run(() => toggle.IsChecked = false);
            Assert.IsNull(GtkTestThread.Run(() => GtkAccessibleNative.CheckPressed(toggle, false)));
        }

        // ===========[ Helper Methods ]===================================
        private void Show (params Gtk.Widget[] widgets)
        {
            GtkTestThread.Run(() => m_window = new TestWindow(widgets));
            foreach (Gtk.Widget widget in widgets)
            {
                GtkTestThread.WaitUntil(widget.GetMapped, "the widget is showing");
            }
        }
    }
}
