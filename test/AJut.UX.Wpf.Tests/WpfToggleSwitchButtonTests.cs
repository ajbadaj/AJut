namespace AJut.UX.Tests
{
    using System.Windows;
    using System.Windows.Controls.Primitives;
    using System.Windows.Data;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What a click on a <see cref="ToggleSwitchButton"/> does to a bound <see cref="ToggleSwitchButton.IsChecked"/>. WPF
    /// objects need an STA thread, so each test runs on one.
    /// </summary>
    [TestClass]
    public class WpfToggleSwitchButtonTests
    {
        [TestMethod]
        public void WpfToggleSwitchButton_ClickedWithAPlainBinding_WritesTheModelAndKeepsFollowingIt ()
        {
            StaTestThread.Run(() =>
            {
                // No Mode, which is all a stock ToggleButton needs
                var model = new AutoSaveModel();
                var toggle = new ToggleSwitchButton();
                toggle.SetBinding(ToggleSwitchButton.IsCheckedProperty, new Binding(nameof(AutoSaveModel.IsOn)) { Source = model });

                Click(toggle);
                Assert.IsTrue(toggle.IsChecked);
                Assert.IsTrue(model.IsOn, "The click reached the model");

                model.IsOn = false;
                Assert.IsFalse(toggle.IsChecked, "The switch still follows the model after a click");
            });
        }

        [TestMethod]
        public void WpfToggleSwitchButton_ClickedWithAOneWayBinding_KeepsFollowingTheModel ()
        {
            StaTestThread.Run(() =>
            {
                var model = new AutoSaveModel();
                var toggle = new ToggleSwitchButton();
                toggle.SetBinding(ToggleSwitchButton.IsCheckedProperty, new Binding(nameof(AutoSaveModel.IsOn)) { Source = model, Mode = BindingMode.OneWay });

                Click(toggle);
                Assert.IsTrue(toggle.IsChecked);

                model.IsOn = true;
                model.IsOn = false;
                Assert.IsFalse(toggle.IsChecked, "The switch still follows the model after a click");
            });
        }

        // ===========[ Helpers ]===================================
        private static void Click (ToggleSwitchButton toggle) => toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        // ===========[ Subclasses/structs ]===================================
        private sealed class AutoSaveModel : NotifyPropertyChanged
        {
            private bool m_isOn;
            public bool IsOn
            {
                get => m_isOn;
                set => this.SetAndRaiseIfChanged(ref m_isOn, value);
            }
        }
    }
}
