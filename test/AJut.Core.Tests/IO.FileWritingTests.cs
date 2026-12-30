namespace AJut.Core.UnitTests
{
    using System;
    using System.IO;
    using System.Text;
    using AJut.IO;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class FileWritingTests
    {
        private const string kLongerOldText = "a much longer line of old text that was here before";

        private string m_root;
        private string m_path;

        [TestInitialize]
        public void Setup ()
        {
            m_root = Path.Combine(Path.GetTempPath(), "AJut.FileWritingTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(m_root);
            m_path = Path.Combine(m_root, "file.txt");
        }

        [TestCleanup]
        public void Teardown ()
        {
            Directory.Delete(m_root, recursive: true);
        }

        [TestMethod]
        [DataRow("HELLO")]
        [DataRow("a longer greeting")]
        [DataRow("yo")]
        public void FileTextTracker_WriteBack_ReplacesTheFilesText (string replacement)
        {
            File.WriteAllText(m_path, "hello world");
            var tracker = new FileTextTracker(m_path);
            Assert.IsTrue(tracker.UpdateTrackedString(tracker.Track(0, 5), replacement));

            tracker.WriteBack();

            Assert.AreEqual($"{replacement} world", File.ReadAllText(m_path));
        }

        [TestMethod]
        public void FileTextTracker_WriteBack_ThroughACallersOpener_ReplacesTheFilesText ()
        {
            File.WriteAllText(m_path, "hello world");
            var tracker = new FileTextTracker(m_path);
            Assert.IsTrue(tracker.UpdateTrackedString(tracker.Track(0, 5), "yo"));

            // OpenOrCreate is what File.OpenWrite does: the old text is still there when the stream is handed over
            tracker.WriteBack(path => new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write));

            Assert.AreEqual("yo world", File.ReadAllText(m_path));
        }

        [TestMethod]
        public void FileTextBuilder_OutputToFile_ReplacesTheFilesText ()
        {
            File.WriteAllText(m_path, kLongerOldText);
            var builder = new FileTextBuilder();
            builder.Write("short");

            Assert.IsTrue(builder.OutputToFile(m_path));

            Assert.AreEqual("short", File.ReadAllText(m_path));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void FileTextBuilder_OutputToFile_MakesANewFile (bool forceWritable)
        {
            string newFilePath = Path.Combine(m_root, "new folder", "new.txt");
            var builder = new FileTextBuilder();
            builder.Write("brand new");

            Assert.IsTrue(builder.OutputToFile(newFilePath, forceWritable));

            Assert.AreEqual("brand new", File.ReadAllText(newFilePath));
        }

        [TestMethod]
        public void FileTextBuilder_OutputTo_WithAnOffset_WritesTheRestOfTheText ()
        {
            var builder = new FileTextBuilder();
            builder.Write("skip this");
            using var stream = new MemoryStream();

            Assert.IsTrue(builder.OutputTo(stream, offset: 5));

            Assert.AreEqual("this", Encoding.UTF8.GetString(stream.ToArray()));
        }

        [TestMethod]
        public void FileHelpers_WriteStreamToFile_WritesTheStreamsFullContents ()
        {
            File.WriteAllText(m_path, kLongerOldText);
            byte[] contents = { 0, 1, 2, 253, 254, 255, 7 };
            using var stream = new MemoryStream();
            stream.Write(contents, 0, contents.Length);

            // Writing left the stream at its end, and the full contents are still what is asked for
            FileHelpers.WriteStreamToFile(m_path, stream);

            CollectionAssert.AreEqual(contents, File.ReadAllBytes(m_path));
        }
    }
}
