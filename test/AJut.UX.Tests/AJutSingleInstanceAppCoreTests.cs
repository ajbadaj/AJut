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
    [OSCondition(OperatingSystems.Windows)]
    [SupportedOSPlatform("windows")]
    public class AJutSingleInstanceAppCoreTests
    {
        // Far longer than any of it takes, so a slow machine is only slower
        private static readonly TimeSpan kPlentyOfTime = TimeSpan.FromMinutes(2);

        // For when nobody is going to answer, and the test is about what comes after
        private static readonly TimeSpan kShortTimeout = TimeSpan.FromMilliseconds(200);

        private static readonly Action<Action> kRunRightAway = action => action();

        [TestMethod]
        public void AJutSingleInstanceApp_SecondCopy_GivesItsLaunchToTheFirstAndEnds ()
        {
            string key = NewKey();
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
            using AJutSingleInstanceAppCore one = MakeCopy(NewKey(), kShortTimeout);
            using AJutSingleInstanceAppCore other = MakeCopy(NewKey(), kShortTimeout);
            Assert.IsTrue(one.TryClaim());
            Assert.IsTrue(other.TryClaim());
        }

        [TestMethod]
        public void AJutSingleInstanceApp_CopiesStartedTogether_ExactlyOneIsFirstAndHearsFromTheRest ()
        {
            const int kCopyCount = 8;
            string key = NewKey();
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
            string key = NewKey();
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
            string key = NewKey();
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
            string key = NewKey();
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
            string key = NewKey();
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
            string key = NewKey();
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
        public void AJutSingleInstanceApp_JunkOnThePipe_IsDroppedAndTheNextLaunchArrives ()
        {
            string key = NewKey();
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
            string key = NewKey();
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
            string key = NewKey();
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

        [TestMethod]
        public async Task AJutSingleInstanceApp_ClientThatLeftBeforeTheFirstWait_DoesNotStopLaterOnes ()
        {
            string pipeName = NewKey();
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

        private static string NewKey () => $"AJut tests {Guid.NewGuid()}";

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
