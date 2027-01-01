namespace AJut.UX.WinUI3.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What <see cref="PathSelectionControl"/> makes of its FileFilter for the dialogs it opens</summary>
    [TestClass]
    public class PathSelectionControlTests
    {
        [TestMethod]
        public void ReadFileTypeChoices_TwoGroupsOfOneName_KeepsTheExtensionsOfBoth ()
        {
            Assert.AreEqual("Images: .png .jpg", Describe(PathSelectionControl.ReadFileTypeChoices("Images|*.png|Images|*.jpg")));
        }

        [TestMethod]
        public void ReadOpenFileTypeChoices_SeveralGroups_StartsOnAllOfThemTogether ()
        {
            List<PathSelectionControl.FileTypeChoice> choices = PathSelectionControl.ReadOpenFileTypeChoices("PNG|*.png|JPEG|*.jpg;*.jpeg", out int initialIndex);
            Assert.AreEqual("PNG: .png | JPEG: .jpg .jpeg | All files: .png .jpg .jpeg", Describe(choices));
            Assert.AreEqual(2, initialIndex);
        }

        [TestMethod]
        public void ReadOpenFileTypeChoices_AGroupThatTakesAnyFile_StartsOnThatOne ()
        {
            List<PathSelectionControl.FileTypeChoice> choices = PathSelectionControl.ReadOpenFileTypeChoices("Text (*.txt)|*.txt|Any File (*.*)|*.*", out int initialIndex);
            Assert.AreEqual("Text (*.txt): .txt | Any File (*.*): *", Describe(choices));
            Assert.AreEqual(1, initialIndex);
        }

        [TestMethod]
        public void ReadOpenFileTypeChoices_OneGroup_IsAllThereIs ()
        {
            List<PathSelectionControl.FileTypeChoice> choices = PathSelectionControl.ReadOpenFileTypeChoices("Images|*.png;*.jpg", out int initialIndex);
            Assert.AreEqual("Images: .png .jpg", Describe(choices));
            Assert.AreEqual(0, initialIndex);
        }

        [TestMethod]
        public void ReadOpenFileTypeChoices_NoFilter_LeavesItToTheDialog ()
        {
            Assert.IsEmpty(PathSelectionControl.ReadOpenFileTypeChoices("*.*", out int initialIndex));
            Assert.AreEqual(-1, initialIndex);
        }

        private static string Describe (IEnumerable<PathSelectionControl.FileTypeChoice> choices)
        {
            return string.Join(" | ", choices.Select(choice => $"{choice.Name}: {string.Join(" ", choice.Extensions)}"));
        }
    }
}
