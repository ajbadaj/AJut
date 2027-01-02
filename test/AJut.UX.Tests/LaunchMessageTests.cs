namespace AJut.UX.Tests
{
    using System;
    using System.Buffers.Binary;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class LaunchMessageTests
    {
        [TestMethod]
        public void LaunchMessage_ComesBackAsItWasWritten ()
        {
            // The last argument is a file name with half a surrogate pair in it, which Windows allows
            string[] arguments = { "--open", "", "my file.txt", "say \"hi\"", "caf\u00E9 \u65E5\u672C.txt", "broken\uD83D.txt" };

            Assert.IsTrue(TryRead(LaunchMessage.Write(arguments, @"C:\some folder"), out AnotherLaunchEventArgs launch));
            CollectionAssert.AreEqual(arguments, (string[])launch.Arguments);
            Assert.AreEqual(@"C:\some folder", launch.WorkingFolder);
        }

        [TestMethod]
        public void LaunchMessage_NoArguments_ComesBackEmpty ()
        {
            Assert.IsTrue(TryRead(LaunchMessage.Write(Array.Empty<string>(), @"C:\"), out AnotherLaunchEventArgs launch));
            Assert.IsEmpty(launch.Arguments);
        }

        [TestMethod]
        public void LaunchMessage_LongestCommandLineAndFolder_Fit ()
        {
            // The most Linux lets through is 6 MB, which an argument takes its characters, an ending, and a pointer out of. Few long
            //  ones and many short ones are the two ways to fill it.
            const int kLongestCommandLine = 6 * 1024 * 1024;
            const int kLongestArgument = 128 * 1024;
            const int kOverhead = 9;
            string[] fewLong = new string[kLongestCommandLine / kLongestArgument];
            string[] manyShort = new string[kLongestCommandLine / (1 + kOverhead)];
            Array.Fill(fewLong, new string('x', kLongestArgument));
            Array.Fill(manyShort, "x");

            foreach (string[] arguments in new[] { fewLong, manyShort })
            {
                Assert.IsTrue(TryRead(LaunchMessage.Write(arguments, new string('x', Int16.MaxValue)), out AnotherLaunchEventArgs launch));
                Assert.HasCount(arguments.Length, launch.Arguments);
            }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void LaunchMessage_StartupToken_ComesBackWithTheLaunch (bool hasAttachment)
        {
            byte[] body = LaunchMessage.Write(new[] { "one" }, "/", hasAttachment, "the token").AsSpan(LaunchMessage.kHeaderSize).ToArray();
            Assert.IsTrue(LaunchMessage.TryReadBody(body, out AnotherLaunchEventArgs launch, out bool readHasAttachment, out string startupToken));
            Assert.AreEqual("one", launch.Arguments[0]);
            Assert.AreEqual(hasAttachment, readHasAttachment);
            Assert.AreEqual("the token", startupToken);
        }

        [TestMethod]
        public void LaunchMessage_HeaderThatIsNotALaunch_IsRefused ()
        {
            Assert.IsFalse(LaunchMessage.TryReadHeader(new byte[LaunchMessage.kHeaderSize], out _));
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(LaunchMessage.kMaxBodySize + 1)]
        [DataRow(Int32.MaxValue)]
        public void LaunchMessage_HeaderAskingForABadSize_IsRefused (int bodySize)
        {
            byte[] message = LaunchMessage.Write(Array.Empty<string>(), @"C:\");
            BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(sizeof(int)), bodySize);
            Assert.IsFalse(LaunchMessage.TryReadHeader(message.AsSpan(0, LaunchMessage.kHeaderSize), out _));
        }

        [TestMethod]
        public void LaunchMessage_BodyCutShortAnywhere_IsRefused ()
        {
            byte[] body = LaunchMessage.Write(new[] { "one", "two" }, @"C:\").AsSpan(LaunchMessage.kHeaderSize).ToArray();
            for (int length = 0; length < body.Length; ++length)
            {
                Assert.IsFalse(LaunchMessage.TryReadBody(body.AsSpan(0, length), out _, out _, out _), $"The first {length} bytes were read as a launch");
            }
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(3)]
        [DataRow(Int32.MaxValue)]
        public void LaunchMessage_ArgumentCountThatIsNotTrue_IsRefused (int argumentCount)
        {
            const string kFolder = @"C:\";
            byte[] body = LaunchMessage.Write(new[] { "one", "two" }, kFolder).AsSpan(LaunchMessage.kHeaderSize).ToArray();
            int countOffset = (2 * sizeof(int)) + (kFolder.Length * sizeof(char));
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(countOffset), argumentCount);
            Assert.IsFalse(LaunchMessage.TryReadBody(body, out _, out _, out _));
        }

        [TestMethod]
        public void LaunchMessage_MoreThanTheLaunchInTheBody_IsRefused ()
        {
            byte[] body = LaunchMessage.Write(new[] { "one" }, @"C:\").AsSpan(LaunchMessage.kHeaderSize).ToArray();
            Array.Resize(ref body, body.Length + 1);
            Assert.IsFalse(LaunchMessage.TryReadBody(body, out _, out _, out _));
        }

        private static bool TryRead (byte[] message, out AnotherLaunchEventArgs launch)
        {
            launch = null;
            return LaunchMessage.TryReadHeader(message.AsSpan(0, LaunchMessage.kHeaderSize), out int bodySize)
                && (bodySize == message.Length - LaunchMessage.kHeaderSize)
                && LaunchMessage.TryReadBody(message.AsSpan(LaunchMessage.kHeaderSize), out launch, out _, out _);
        }
    }
}
