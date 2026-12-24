namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>Where an app's data goes on Linux</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ApplicationUtilitiesTests
    {
        private string m_folder;

        [TestInitialize]
        public void Setup () => m_folder = Directory.CreateTempSubdirectory("ajut-gtk-tests-").FullName;

        [TestCleanup]
        public void Teardown () => Directory.Delete(m_folder, true);

        [TestMethod]
        public void DetermineAppDataRoot_UserMovedTheirDataFolder_GoesUnderItByProjectName ()
        {
            string root = ApplicationUtilities.DetermineAppDataRoot(new ApplicationSetupConfig("Thing"), m_folder);

            Assert.AreEqual(Path.Combine(m_folder, "Thing"), root);
            Assert.IsTrue(Directory.Exists(root), "The folder was made");
        }

        [TestMethod]
        public void DetermineAppDataRoot_ProjectsWithASharedName_ShareAFolder ()
        {
            var config = new ApplicationSetupConfig("Thing") { SharedProjectName = "Suite" };

            Assert.AreEqual(Path.Combine(m_folder, "Suite"), ApplicationUtilities.DetermineAppDataRoot(config, m_folder));
        }

        [TestMethod]
        public void DetermineAppDataRoot_RootGiven_IsUsedAsItIs ()
        {
            string given = Path.Combine(m_folder, "given");
            var config = new ApplicationSetupConfig("Thing") { StorageRootOverride = given };

            Assert.AreEqual(given, ApplicationUtilities.DetermineAppDataRoot(config, m_folder));
            Assert.IsTrue(Directory.Exists(given), "The folder was made");
        }

        [TestMethod]
        [DataRow(null, DisplayName = "Not set")]
        [DataRow("", DisplayName = "Set to nothing")]
        [DataRow("relative/path", DisplayName = "Relative, which the specification says to ignore")]
        public void DetermineAppDataRoot_NoUsableDataFolderSet_GoesInTheUsersLocalShare (string xdgDataHome)
        {
            string name = "ajut-gtk-tests-" + Guid.NewGuid().ToString("N");
            string root = ApplicationUtilities.DetermineAppDataRoot(new ApplicationSetupConfig(name), xdgDataHome);
            Directory.Delete(root);

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Assert.AreEqual(Path.Combine(home, ".local", "share", name), root);
        }
    }
}
