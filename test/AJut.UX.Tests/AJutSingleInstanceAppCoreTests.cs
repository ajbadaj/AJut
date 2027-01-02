namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Pipes;
    using System.Linq;
    using System.Runtime.Versioning;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Each <see cref="AJutSingleInstanceAppCore"/> here stands in for a copy of an app: what they share is the pipe, which doesn't
    /// care whether its two ends are in one process
    /// </summary>
    [TestClass]
    public class AJutSingleInstanceAppCoreTests
    {
        // Far longer than any of it takes, so a slow machine is only slower
        private static readonly TimeSpan kPlentyOfTime = TimeSpan.FromMinutes(2);

        // For when nobody is going to answer, and the test is about what comes after
        private static readonly TimeSpan kShortTimeout = TimeSpan.FromMilliseconds(200);

        private static readonly Action<Action> kRunRightAway = action => action();

        private readonly List<string> m_keys = new List<string>();

        [TestCleanup]
        public void Cleanup ()
        {
            // An app has one lock file and leaves it. These would leave one each, for every run.
            if (!OperatingSystem.IsWindows())
            {
                foreach (string key in m_keys)
                {
                    File.Delete($"{UnixInstanceLock.BuildPipePath(key)}.lock");
                }
            }
        }

        [TestMethod]
        public void AJutSingleInstanceApp_SecondCopy_GivesItsLaunchToTheFirstAndEnds ()
        {
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key));
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "--open", "notes.txt");
            Assert.IsFalse(second.TryClaim());

            AnotherLaunchEventArgs launch = launches.Take();
            CollectionAssert.AreEqual(new[] { "--open", "notes.txt" }, launch.Arguments.ToArray());
            Assert.AreEqual(@"C:\from here", launch.WorkingFolder);
        }

        [TestMethod]
        public void AJutSingleInstanceApp_DifferentKeys_AreDifferentApps ()
        {
            using AJutSingleInstanceAppCore one = MakeCopy(this.NewKey(), kShortTimeout);
            using AJutSingleInstanceAppCore other = MakeCopy(this.NewKey(), kShortTimeout);
            Assert.IsTrue(one.TryClaim());
            Assert.IsTrue(other.TryClaim());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_CopiesStartedTogether_ExactlyOneIsFirstAndHearsFromTheRest ()
        {
            const int kCopyCount = 8;
            string key = this.NewKey();
            var launches = new BlockingCollection<AnotherLaunchEventArgs>();
            AJutSingleInstanceAppCore[] copies = Enumerable.Range(0, kCopyCount)
                .Select(index => MakeCopy(key, kPlentyOfTime, index.ToString()))
                .ToArray();
            try
            {
                bool[] isFirst = new bool[kCopyCount];
                using var startLine = new Barrier(kCopyCount);
                Thread[] threads = copies.Select((copy, index) => new Thread(() =>
                {
                    copy.AnotherLaunchArrived += (sender, e) => launches.Add(e);
                    copy.StartDelivering(kRunRightAway);
                    startLine.SignalAndWait();
                    isFirst[index] = copy.TryClaim();
                })).ToArray();

                Array.ForEach(threads, thread => thread.Start());
                Array.ForEach(threads, thread => thread.Join());

                Assert.AreEqual(1, isFirst.Count(first => first), "How many copies were told they're first");
                string[] everyoneElse = Enumerable.Range(0, kCopyCount).Where(index => !isFirst[index]).Select(index => index.ToString()).ToArray();
                CollectionAssert.AreEquivalent(everyoneElse, launches.Select(launch => launch.Arguments.Single()).ToArray());
            }
            finally
            {
                Array.ForEach(copies, copy => copy.Dispose());
            }
        }

        [TestMethod]
        public async Task AJutSingleInstanceApp_LaunchBeforeTheAppIsListening_IsHeldUntilItIs ()
        {
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key));
            Assert.IsTrue(first.TryClaim());

            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "early");
            Task<bool> secondClaim = Task.Factory.StartNew(second.TryClaim, TaskCreationOptions.LongRunning);

            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.AreEqual("early", launches.Take().Arguments.Single());
            Assert.IsFalse(await secondClaim);
        }

        [TestMethod]
        public void AJutSingleInstanceApp_HungApp_IsReportedAndItsLateLaunchIsNotRaised ()
        {
            string key = this.NewKey();
            var hungUIThread = new BlockingCollection<Action>();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key));
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(hungUIThread.Add);
            Assert.IsTrue(first.TryClaim());

            // No callback, so this one ends
            using AJutSingleInstanceAppCore second = MakeCopy(key, kShortTimeout, "gave up");
            Assert.IsFalse(second.TryClaim());
            Action late = hungUIThread.Take();

            // The app is back once a third copy's launch is on its way, and by then it is done with the second's
            using AJutSingleInstanceAppCore third = MakeCopy(key, kPlentyOfTime, "waited");
            Task<bool> thirdClaim = Task.Factory.StartNew(third.TryClaim, TaskCreationOptions.LongRunning);
            Action current = hungUIThread.Take();
            late();
            current();

            Assert.IsFalse(thirdClaim.GetAwaiter().GetResult());
            Assert.AreEqual("waited", launches.Single().Arguments.Single());
        }

        [TestMethod]
        [DataRow(eUnansweredLaunchResponse.EndThisCopy, false)]
        [DataRow(eUnansweredLaunchResponse.RunAnyway, true)]
        public void AJutSingleInstanceApp_HungApp_TheCallbackDecides (eUnansweredLaunchResponse response, bool startsUp)
        {
            string key = this.NewKey();
            using AJutSingleInstanceAppCore first = MakeCopy(key, kShortTimeout);
            Assert.IsTrue(first.TryClaim());

            var calls = new List<UnansweredLaunch>();
            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key)
            {
                AnswerTimeout = kShortTimeout,
                OnRunningAppNotAnswering = unanswered =>
                {
                    calls.Add(unanswered);
                    return response;
                },
            });

            Assert.AreEqual(startsUp, second.TryClaim());
            Assert.AreEqual(new UnansweredLaunch(eUnansweredLaunchReason.TimedOut, Environment.ProcessId), calls.Single());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_TryAgainAfterTheHungAppIsGone_IsFirst ()
        {
            string key = this.NewKey();
            AJutSingleInstanceAppCore first = MakeCopy(key, kShortTimeout);
            Assert.IsTrue(first.TryClaim());

            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key)
            {
                AnswerTimeout = kShortTimeout,
                OnRunningAppNotAnswering = unanswered =>
                {
                    first.Dispose();
                    return eUnansweredLaunchResponse.TryAgain;
                },
            });

            Assert.IsTrue(second.TryClaim());

            using AJutSingleInstanceAppCore third = MakeCopy(key, kPlentyOfTime, "to the second");
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(second);
            second.StartDelivering(kRunRightAway);
            Assert.IsFalse(third.TryClaim());
            Assert.AreEqual("to the second", launches.Take().Arguments.Single());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_RunningCopyClosesWhileAsked_TheNewOneTakesOver ()
        {
            string key = this.NewKey();
            var closingUIThread = new BlockingCollection<Action>();
            var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key));
            CollectLaunches(first);
            first.StartDelivering(closingUIThread.Add);
            Assert.IsTrue(first.TryClaim());

            bool wasAsked = false;
            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key)
            {
                AnswerTimeout = kPlentyOfTime,
                OnRunningAppNotAnswering = unanswered =>
                {
                    wasAsked = true;
                    return eUnansweredLaunchResponse.EndThisCopy;
                },
            });

            Task<bool> secondClaim = Task.Factory.StartNew(second.TryClaim, TaskCreationOptions.LongRunning);
            closingUIThread.Take();
            first.Dispose();

            Assert.IsTrue(secondClaim.GetAwaiter().GetResult());
            Assert.IsFalse(wasAsked);
        }

        [TestMethod]
        public void AJutSingleInstanceApp_LaunchWithAnAttachment_IsSentOnceTheFirstIsReadyAndStaysUntilItIsHandled ()
        {
            string key = this.NewKey();
            string sent = null;
            bool isReady = false;
            bool wasReadyWhenSent = false;
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key))
            {
                ReceiveAttachment = async (launch, letItBeSent) =>
                {
                    isReady = true;
                    await letItBeSent();
                    return new AnotherLaunchEventArgs(new[] { sent }, launch.WorkingFolder);
                },
            };

            var uiThread = new BlockingCollection<Action>();
            first.StartDelivering(uiThread.Add);
            Assert.IsTrue(first.TryClaim());

            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key) { AnswerTimeout = kPlentyOfTime }, Array.Empty<string>(), @"C:\")
            {
                FindAttachment = () => processId =>
                {
                    wasReadyWhenSent = isReady;
                    sent = $"for {processId}";
                    return Task.CompletedTask;
                },
            };

            Task<bool> secondClaim = Task.Factory.StartNew(second.TryClaim, TaskCreationOptions.LongRunning);
            bool wasSecondStillThere = false;
            string arrived = null;
            first.AnotherLaunchArrived += (sender, e) =>
            {
                arrived = e.Arguments.Single();
                wasSecondStillThere = !secondClaim.IsCompleted;
            };
            uiThread.Take()();

            Assert.IsFalse(secondClaim.GetAwaiter().GetResult());
            Assert.AreEqual($"for {Environment.ProcessId}", arrived);
            Assert.IsTrue(wasReadyWhenSent, "The attachment was sent before the first copy was ready for it");
            Assert.IsTrue(wasSecondStillThere, "The second copy left while its attachment was in use");
        }

        [TestMethod]
        public void AJutSingleInstanceApp_CopySlowToReadItsAnswer_StillGetsIt ()
        {
            // A copy that misses its answer hands the same launch over a second time. This one sends by hand, to be slower
            //  than the real thing: the first copy is long done with the launch by the time the answer is read.
            TimeSpan kSlowness = TimeSpan.FromMilliseconds(100);
            const byte kAttachmentDone = 1;
            byte[] kAnswers = { 2, 1, 3 }; // send the attachment, the launch is taken, the handlers are done with it

            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(this.NewKey()))
            {
                StuckClientLimit = kPlentyOfTime,
                ReceiveAttachment = async (launch, letItBeSent) =>
                {
                    await letItBeSent();
                    return launch;
                },
            };
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            using var slow = new NamedPipeClientStream(".", first.PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            slow.Connect(kPlentyOfTime);
            slow.Write(LaunchMessage.Write(new[] { "real" }, @"C:\", hasAttachment: true));
            var answers = new List<byte> { (byte)slow.ReadByte() };
            slow.WriteByte(kAttachmentDone);

            launches.Take();
            Thread.Sleep(kSlowness);
            answers.Add((byte)slow.ReadByte());
            answers.Add((byte)slow.ReadByte());
            CollectionAssert.AreEqual(kAnswers, answers);
        }

        [TestMethod]
        public void AJutSingleInstanceApp_AttachmentThatCannotBeSent_TheLaunchStillArrives ()
        {
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key))
            {
                ReceiveAttachment = async (launch, letItBeSent) =>
                {
                    await letItBeSent();
                    return launch;
                },
            };
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key) { AnswerTimeout = kPlentyOfTime }, new[] { "real" }, @"C:\")
            {
                FindAttachment = () => processId => throw new InvalidOperationException("Nobody to send it to"),
            };
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("real", launches.Take().Arguments.Single());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_JunkOnThePipe_IsDroppedAndTheNextLaunchArrives ()
        {
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key));
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            byte[] good = LaunchMessage.Write(new[] { "cut short" }, @"C:\");
            byte[] tooBig = LaunchMessage.Write(Array.Empty<string>(), @"C:\");
            BitConverter.TryWriteBytes(tooBig.AsSpan(sizeof(int)), Int32.MaxValue);

            SendRaw(first.PipeName, "GET / HTTP/1.1"u8.ToArray());
            SendRaw(first.PipeName, tooBig);
            SendRaw(first.PipeName, good.AsSpan(0, good.Length - 1).ToArray());

            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "real");
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("real", launches.Single().Arguments.Single());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_ClientThatConnectsAndSendsNothing_IsDroppedForTheNextLaunch ()
        {
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key)) { StuckClientLimit = kShortTimeout };
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            // Still connected while the next copy tries, and the pipe only serves one at a time
            using var stuck = new NamedPipeClientStream(".", first.PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            stuck.Connect(kPlentyOfTime);

            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "real");
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("real", launches.Single().Arguments.Single());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_ClientsThatConnectAndLeave_DoNotStopLaterLaunches ()
        {
            const int kVisitCount = 10;
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key));
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            for (int visit = 0; visit < kVisitCount; ++visit)
            {
                SendRaw(first.PipeName, Array.Empty<byte>());
            }

            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "real");
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("real", launches.Single().Arguments.Single());
        }

        // Only Windows holds a client's leaving against the next one
        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public async Task AJutSingleInstanceApp_ClientThatLeftBeforeTheFirstWait_DoesNotStopLaterOnes ()
        {
            string pipeName = this.NewKey();
            using var pipe = new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                maxNumberOfServerInstances: 1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly
            );
            SendRaw(pipeName, Array.Empty<byte>());
            await Assert.ThrowsAsync<IOException>(() => pipe.WaitForConnectionAsync());

            AJutSingleInstanceAppCore.FreeForNextLaunch(pipe);

            Task nextClient = pipe.WaitForConnectionAsync();
            SendRaw(pipeName, Array.Empty<byte>());
            await nextClient;
        }

        // ------ The Mac and Linux, where a lock file decides who is first and the pipe is a file too

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        [UnsupportedOSPlatform("windows")]
        public void AJutSingleInstanceApp_FilesLeftByACopyThatWasKilled_AreTakenOver ()
        {
            string key = this.NewKey();
            using AJutSingleInstanceAppCore next = MakeCopy(key, kShortTimeout);
            File.WriteAllText(next.PipeName, String.Empty);
            File.WriteAllText($"{next.PipeName}.lock", String.Empty);

            // As far as this copy can use it, what one run with sudo leaves
            File.SetUnixFileMode($"{next.PipeName}.lock", UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            Assert.IsTrue(next.TryClaim());

            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(next);
            next.StartDelivering(kRunRightAway);
            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "real");
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("real", launches.Take().Arguments.Single());
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        [DataRow("no such folder/app", DisplayName = "The folder isn't there")]
        [DataRow("a name that is far too long for the address of a socket, which has room for about a hundred characters with the folder", DisplayName = "No socket can have the name")]
        public void AJutSingleInstanceApp_NowhereToKeepTheFiles_TheAppStartsAnyway (string name)
        {
            string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()} {name}");
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(this.NewKey())) { PipeName = path };
            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(this.NewKey())) { PipeName = path };
            try
            {
                Assert.IsTrue(first.TryClaim());
                Assert.IsTrue(second.TryClaim());
            }
            finally
            {
                if (File.Exists($"{path}.lock"))
                {
                    File.Delete($"{path}.lock");
                }
            }
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        [UnsupportedOSPlatform("windows")]
        public void AJutSingleInstanceApp_LockFileOfAnotherUser_IsReportedAsAccessDenied ()
        {
            if (Environment.IsPrivilegedProcess)
            {
                Assert.Inconclusive("Nothing is off limits to root");
            }

            var calls = new List<UnansweredLaunch>();
            using var copy = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(this.NewKey())
            {
                AnswerTimeout = kShortTimeout,
                OnRunningAppNotAnswering = unanswered =>
                {
                    calls.Add(unanswered);
                    return eUnansweredLaunchResponse.EndThisCopy;
                },
            });

            // What a file made by root with these rights is to anybody else
            string lockFile = $"{copy.PipeName}.lock";
            File.WriteAllText(lockFile, String.Empty);
            File.SetUnixFileMode(lockFile, UnixFileMode.None);
            try
            {
                Assert.IsFalse(copy.TryClaim());
                Assert.AreEqual(new UnansweredLaunch(eUnansweredLaunchReason.AccessDenied, null), calls.Single());
            }
            finally
            {
                File.Delete(lockFile);
            }
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public void AJutSingleInstanceApp_LaunchThatGaveUpWhileInLine_IsNotRaised ()
        {
            string key = this.NewKey();
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key)) { StuckClientLimit = kPlentyOfTime };
            BlockingCollection<AnotherLaunchEventArgs> launches = CollectLaunches(first);
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            // Everything the one in line sent is there to be read once the one ahead of it lets go, though it has left
            using (var ahead = new NamedPipeClientStream(".", first.PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly))
            {
                ahead.Connect(kPlentyOfTime);
                SendRaw(first.PipeName, LaunchMessage.Write(new[] { "gave up" }, "/"));
            }

            using AJutSingleInstanceAppCore second = MakeCopy(key, kPlentyOfTime, "real");
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("real", launches.Single().Arguments.Single());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_StartupToken_IsInUseByTheTimeTheEventIsRaised ()
        {
            string key = this.NewKey();
            string tokenInUse = null;
            string tokenWhenRaised = null;
            using var first = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key)) { UseStartupToken = token => tokenInUse = token };
            first.AnotherLaunchArrived += (sender, e) => tokenWhenRaised = tokenInUse;
            first.StartDelivering(kRunRightAway);
            Assert.IsTrue(first.TryClaim());

            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key) { AnswerTimeout = kPlentyOfTime }, new[] { "real" }, "/")
            {
                FindStartupToken = () => "the token",
            };
            Assert.IsFalse(second.TryClaim());
            Assert.AreEqual("the token", tokenWhenRaised);
        }

        [TestMethod]
        [DataRow("/Apps/My.app", "/Apps/My.app/Contents/MonoBundle/", true, DisplayName = "A Mac app, moved to its .app folder")]
        [DataRow("/", "/Apps/My.app/Contents/MonoBundle/", false, DisplayName = "A Mac app that wasn't moved")]
        [DataRow("/Apps/My.app", "/Apps/My.app.old/Contents/MonoBundle/", false, DisplayName = "Another app's folder")]
        [DataRow("/usr/share", "/opt/my-app/", false, DisplayName = "Linux")]
        public void AJutSingleInstanceApp_WorkingFolder_IsWhereTheStarterWasOnlyWhenTheAppWasMoved (string current, string program, bool isStarters)
        {
            string starters = Path.GetTempPath();
            Assert.AreEqual(isStarters ? starters : current, AJutSingleInstanceAppCore.DetermineWorkingFolder(current, program, starters));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("not/rooted")]
        [DataRow("/no such folder")]
        public void AJutSingleInstanceApp_WorkingFolderTheStarterDidNotGive_IsLeftAsItIs (string starters)
        {
            const string kCurrent = "/Apps/My.app";
            Assert.AreEqual(kCurrent, AJutSingleInstanceAppCore.DetermineWorkingFolder(kCurrent, "/Apps/My.app/Contents/MonoBundle/", starters));
        }

        private string NewKey ()
        {
            string key = $"AJut tests {Guid.NewGuid()}";
            m_keys.Add(key);
            return key;
        }

        private static AJutSingleInstanceAppCore MakeCopy (string key, TimeSpan answerTimeout, params string[] arguments)
            => new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key) { AnswerTimeout = answerTimeout }, arguments, @"C:\from here");

        private static BlockingCollection<AnotherLaunchEventArgs> CollectLaunches (AJutSingleInstanceAppCore copy)
        {
            var launches = new BlockingCollection<AnotherLaunchEventArgs>();
            copy.AnotherLaunchArrived += (sender, e) => launches.Add(e);
            return launches;
        }

        private static void SendRaw (string pipeName, byte[] bytes)
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(kPlentyOfTime);
            pipe.Write(bytes);
        }
    }
}
