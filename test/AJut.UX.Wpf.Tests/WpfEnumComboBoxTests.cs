namespace AJut.UX.Tests
{
    using System.ComponentModel;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Data;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WPF EnumComboBox: the values its combo box lists, and a value it does not list. WPF objects need an STA thread, so
    /// each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfEnumComboBoxTests
    {
        private static readonly Size kMeasureSize = new Size(200, 50);

        [TestMethod]
        public void WpfEnumComboBox_ListsTheValuesInDeclarationOrder_WithoutTheHiddenOnes ()
        {
            StaTestThread.Run(() =>
            {
                var enumBox = new EnumComboBox { SelectedItem = eWithHidden.Low };
                LayOut(enumBox);

                CollectionAssert.AreEqual(new object[] { eWithHidden.High, eWithHidden.Low, eWithHidden.Mid }, enumBox.PART_ComboBox.Items.Cast<object>().ToArray());
                Assert.AreEqual(eWithHidden.Low, enumBox.PART_ComboBox.SelectedItem);
            });
        }

        [TestMethod]
        public void WpfEnumComboBox_AHiddenValue_ShowsAsNothingPicked_AndTheBoundValueIsLeftAlone ()
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings { Level = eWithHidden.NotBrowsable };
                var enumBox = new EnumComboBox();
                enumBox.SetBinding(EnumComboBox.SelectedItemProperty, new Binding(nameof(Settings.Level)) { Source = settings, Mode = BindingMode.TwoWay });
                LayOut(enumBox);
                Assert.IsNull(enumBox.PART_ComboBox.SelectedItem, "The list has no such value to pick");
                Assert.AreEqual(eWithHidden.NotBrowsable, enumBox.SelectedItem);
                Assert.AreEqual(eWithHidden.NotBrowsable, settings.Level);

                // A pick works from there
                enumBox.PART_ComboBox.SelectedItem = eWithHidden.High;
                Assert.AreEqual(eWithHidden.High, settings.Level);

                // Going back to a hidden value does not leave the last pick showing
                enumBox.SelectedItem = eWithHidden.Excluded;
                Assert.IsNull(enumBox.PART_ComboBox.SelectedItem, "The value before it still shows");
                Assert.AreEqual(eWithHidden.Excluded, settings.Level);
            });
        }

        // ===========[ Helpers ]===============================================
        // A measure and arrange applies the control's template, which makes its combo box
        private static void LayOut (FrameworkElement control)
        {
            var host = new Grid();
            host.Children.Add(control);
            host.Measure(kMeasureSize);
            host.Arrange(new Rect(kMeasureSize));
            host.UpdateLayout();
        }

        // ===========[ Subclasses/structs ]===================================
        public enum eWithHidden
        {
            High = 3,
            Low = 1,
            [Browsable(false)]
            NotBrowsable = 0,
            [ExcludeFromSelection]
            Excluded = 4,
            Mid = 2,
        }

        private sealed class Settings
        {
            public eWithHidden Level { get; set; }
        }
    }
}
