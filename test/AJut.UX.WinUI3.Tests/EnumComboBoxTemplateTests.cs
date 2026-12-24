namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Markup;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>That an <see cref="EnumComboBox"/> given a second template, as a new style does, fills it like the first</summary>
    [TestClass]
    public class EnumComboBoxTemplateTests
    {
        private const string kTemplate =
            "<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">"
            + "<ComboBox x:Name=\"PART_ComboBox\"/>"
            + "</ControlTemplate>";

        [TestMethod]
        public void EnumComboBox_SecondTemplate_ListsTheOptionsAndShowsTheSelection ()
        {
            TemplateOutcome outcome = XamlTestThread.Run(() =>
            {
                var control = new EnumComboBox { SelectedItem = eLevel.High, Template = (ControlTemplate)XamlReader.Load(kTemplate) };
                control.ApplyTemplate();
                ComboBox first = control.PART_ComboBox;

                control.Template = (ControlTemplate)XamlReader.Load(kTemplate);
                string failure = "";
                try
                {
                    control.ApplyTemplate();
                }
                catch (Exception e)
                {
                    failure = e.GetType().Name;
                }

                ComboBox second = control.PART_ComboBox;
                return new TemplateOutcome(
                    first != second,
                    failure,
                    string.Join(",", second.Items.Cast<EnumComboBox.EnumItemStorage>().Select(option => option.Name)),
                    (second.SelectedItem as EnumComboBox.EnumItemStorage)?.Name,
                    control.SelectedItem?.ToString()
                );
            });

            Assert.IsTrue(outcome.HasItsOwnComboBox, "The second template gave the control a combo box of its own");
            Assert.AreEqual("", outcome.Failure);
            Assert.AreEqual("Low,High", outcome.Options);
            Assert.AreEqual("High", outcome.ShownSelection);
            Assert.AreEqual("High", outcome.SelectedItem);
        }

        // ===========[ Subclasses/structs ]===================================
        private enum eLevel
        {
            Low,
            High,
        }

        private sealed record TemplateOutcome (bool HasItsOwnComboBox, string Failure, string Options, string ShownSelection, string SelectedItem);
    }
}
