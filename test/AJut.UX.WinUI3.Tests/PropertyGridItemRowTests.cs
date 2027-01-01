namespace AJut.UX.WinUI3.Tests
{
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Markup;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>That a <see cref="PropertyGridItemRow"/> keeps showing what its target says as the target changes</summary>
    [TestClass]
    public class PropertyGridItemRowTests
    {
        private const string kTemplate =
            "<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">"
            + "<TextBlock x:Name=\"PART_SubtitleText\"/>"
            + "</ControlTemplate>";

        [TestMethod]
        public void PropertyGridItemRow_SubtitleChanged_ShowsTheNewOne ()
        {
            Outcomes outcomes = XamlTestThread.Run(() =>
            {
                var target = new PropertyEditTarget("Speed", () => 1) { Subtitle = "First" };
                var row = new PropertyGridItemRow { Template = (ControlTemplate)XamlReader.Load(kTemplate) };
                row.ApplyTemplate();
                row.DataContext = FlatTreeItem.CreateRoot(target);
                SubtitleOutcome atFirst = ReadSubtitle(row);

                target.Subtitle = "Second";
                SubtitleOutcome changed = ReadSubtitle(row);

                target.Subtitle = null;
                SubtitleOutcome cleared = ReadSubtitle(row);

                target.Subtitle = "Third";
                return new Outcomes(atFirst, changed, cleared, ReadSubtitle(row));
            });

            Assert.AreEqual(new SubtitleOutcome("First", IsShown: true), outcomes.AtFirst, "The subtitle the target came with");
            Assert.AreEqual(new SubtitleOutcome("Second", IsShown: true), outcomes.Changed, "The subtitle changed");
            Assert.AreEqual(new SubtitleOutcome("", IsShown: false), outcomes.Cleared, "The subtitle cleared");
            Assert.AreEqual(new SubtitleOutcome("Third", IsShown: true), outcomes.SetAgain, "The subtitle set again");
        }

        private static SubtitleOutcome ReadSubtitle (PropertyGridItemRow row)
        {
            // The template is only the subtitle's text block
            var text = (TextBlock)Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(row, 0);
            return new SubtitleOutcome(text.Text, text.Visibility == Visibility.Visible);
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record SubtitleOutcome (string Text, bool IsShown);
        private sealed record Outcomes (SubtitleOutcome AtFirst, SubtitleOutcome Changed, SubtitleOutcome Cleared, SubtitleOutcome SetAgain);
    }
}
