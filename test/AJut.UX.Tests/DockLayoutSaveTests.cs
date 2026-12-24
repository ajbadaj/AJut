namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>Saving a layout over one that is already there: the one it replaces is kept beside it as a backup</summary>
    [TestClass]
    public class DockLayoutSaveTests
    {
        private string m_folder;

        [TestInitialize]
        public void MakeFolder ()
        {
            m_folder = Path.Combine(Path.GetTempPath(), "ajut-dock-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(m_folder);
        }

        [TestCleanup]
        public void DeleteFolder () => Directory.Delete(m_folder, recursive: true);

        [TestMethod]
        public void DockLayoutSave_OverALayout_KeepsTheOneItReplacesAsABackup ()
        {
            string path = Path.Combine(m_folder, "test.layout");
            SaveLayout(path, panelCount: 1);
            Assert.IsFalse(File.Exists(path + ".bak"), "The first save replaces nothing");
            string first = File.ReadAllText(path);

            SaveLayout(path, panelCount: 2);

            Assert.IsTrue(File.Exists(path + ".bak"), "A save keeps the layout it replaces");
            Assert.AreEqual(first, File.ReadAllText(path + ".bak"));
            Assert.AreNotEqual(first, File.ReadAllText(path));
            CollectionAssert.AreEquivalent(new[] { path, path + ".bak" }, Directory.GetFiles(m_folder), "Nothing else is left behind");
        }

        // An app that saves as it closes can save the same layout run after run, and a backup of that would be no different
        //  from the layout itself
        [TestMethod]
        public void DockLayoutSave_TheSameLayoutAgain_KeepsTheBackupOfTheOneBefore ()
        {
            string path = Path.Combine(m_folder, "test.layout");
            SaveLayout(path, panelCount: 1);
            string first = File.ReadAllText(path);

            SaveLayout(path, panelCount: 2);
            SaveLayout(path, panelCount: 2);

            Assert.IsTrue(File.Exists(path + ".bak"), "A save keeps the layout it replaces");
            Assert.AreEqual(first, File.ReadAllText(path + ".bak"));
        }

        private static void SaveLayout (string path, int panelCount)
        {
            var manager = new TestDockingManager { UseRealLayoutFiles = true };
            DockZoneViewModel root = manager.RegisterRoot().ViewModel;
            for (int index = 0; index < panelCount; ++index)
            {
                manager.DockNewPanel<FakeDockPanel>(root);
            }

            Assert.IsTrue(manager.SaveDockLayoutToFile(path));
            manager.Dispose();
        }
    }
}
