namespace AJut.UX.Tests
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using AJut;
    using AJut.Core.CrashHost;
    using AJut.UX;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What the unhandled exception hooks do to the log around a crash. The hooks themselves need a running app on each UI
    /// stack; this is the part they share.
    /// </summary>
    [TestClass]
    [DoNotParallelize] // There is one logger, and these change its settings
    public class CrashLoggingTests
    {
        private static readonly TimeSpan kWaitTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan kShortLimit = TimeSpan.FromMilliseconds(20);

        private readonly TimeSpan m_defaultFlushLimit = CrashLogging.FlushLimit;
        private string m_tempDir;
        private StallableFileStream m_logFile;

        [TestInitialize]
        public void TestSetup ()
        {
            Logger.ResetToDefaults();
            Logger.ShouldLogToConsole = false;
            Logger.ShouldLogToTrace = false;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.LogFileOpener = this.OpenLogFile;
            m_tempDir = Path.Combine(Path.GetTempPath(), $"AJut_CrashLoggingTests_{Guid.NewGuid():N}");
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
        }

        [TestCleanup]
        public void TestCleanup ()
        {
            m_logFile.Release();
            CrashLogging.FlushLimit = m_defaultFlushLimit;
            Logger.ResetToDefaults();
            try
            {
                Directory.Delete(m_tempDir, true);
            }
            catch { }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Crash_LimitWaitsForever_GetsPastAStalledLog (bool isCertainToEnd)
        {
            CrashLogging.FlushLimit = TimeSpan.FromMilliseconds(200);
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            m_logFile.Stall();

            var crash = new Thread(Crash) { IsBackground = true };
            crash.Start();
            Assert.IsTrue(crash.Join(kWaitTimeout), "The crash was held up for as long as the log was stalled.");

            m_logFile.Release();
            Assert.IsTrue(Logger.TryFlush(eLogFlushMode.FlushToOS, kWaitTimeout));
            StringAssert.Contains(Logger.ReadCurrentLogFromDisk(), "WHAT-WENT-WRONG");

            void Crash ()
            {
                CrashLogging.Begin();
                Logger.LogError("WHAT-WENT-WRONG");
                CrashLogging.End(isCertainToEnd ? CrashLogging.eOutcome.Ends : CrashLogging.eOutcome.MightEnd);
            }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SurvivedCrash_LeavesTheAppTheLimitItSet (bool wasInDoubt)
        {
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            CrashLogging.Begin();
            CrashLogging.End(wasInDoubt ? CrashLogging.eOutcome.MightEnd : CrashLogging.eOutcome.Survived);
            Assert.AreEqual(Timeout.InfiniteTimeSpan, Logger.WriteWaitLimit);
        }

        [TestMethod]
        public void SurvivedCrash_HandlerChangedTheLimit_KeepsTheChange ()
        {
            TimeSpan setByTheHandler = TimeSpan.FromSeconds(3);
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            CrashLogging.Begin();
            Logger.WriteWaitLimit = setByTheHandler;
            CrashLogging.End(CrashLogging.eOutcome.Survived);
            Assert.AreEqual(setByTheHandler, Logger.WriteWaitLimit);
        }

        [TestMethod]
        public void Crash_LimitAlreadyShorter_IsNotRaised ()
        {
            Logger.WriteWaitLimit = TimeSpan.Zero;
            CrashLogging.Begin();
            Assert.AreEqual(TimeSpan.Zero, Logger.WriteWaitLimit);
            CrashLogging.End(CrashLogging.eOutcome.Ends);
            Assert.AreEqual(TimeSpan.Zero, Logger.WriteWaitLimit);
        }

        [TestMethod]
        public void TwoCrashesAtOnce_FirstIsDone_SecondStillGetsPastAStalledLog ()
        {
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            CrashLogging.Begin();
            CrashLogging.Begin();
            CrashLogging.End(CrashLogging.eOutcome.Survived);

            m_logFile.Stall();
            var crash = new Thread(LogTheSecondCrash) { IsBackground = true };
            crash.Start();
            Assert.IsTrue(crash.Join(kWaitTimeout), "The second crash was held up for as long as the log was stalled.");

            m_logFile.Release();
            CrashLogging.End(CrashLogging.eOutcome.Survived);
            Assert.AreEqual(Timeout.InfiniteTimeSpan, Logger.WriteWaitLimit, "With both crashes survived, the app should have the limit it set.");

            static void LogTheSecondCrash () => Logger.LogError("WHAT-ELSE-WENT-WRONG");
        }

        [TestMethod]
        public void TwoCrashesAtOnce_OneEndsTheApp_LimitStaysLowered ()
        {
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            CrashLogging.Begin();
            CrashLogging.Begin();
            CrashLogging.End(CrashLogging.eOutcome.Ends);
            CrashLogging.End(CrashLogging.eOutcome.Survived);
            Assert.AreNotEqual(Timeout.InfiniteTimeSpan, Logger.WriteWaitLimit, "The app is going down, and was left to wait on a stalled log for good.");
        }

        [TestMethod]
        public void SeveralHooksForOneCrash_ShareOneFlushLimit ()
        {
            CrashLogging.FlushLimit = TimeSpan.FromSeconds(1);
            Logger.WriteWaitLimit = kShortLimit;
            m_logFile.Stall();
            Logger.LogError("WHAT-WENT-WRONG");

            TimeSpan first = TimeOneHook();
            TimeSpan second = TimeOneHook();
            Assert.IsTrue(first >= CrashLogging.FlushLimit, $"The first hook gave up after {first.TotalMilliseconds}ms, before the limit.");
            Assert.IsTrue(second < first / 2, $"The first hook had used up the limit in {first.TotalMilliseconds}ms, and the second still waited {second.TotalMilliseconds}ms.");

            static TimeSpan TimeOneHook ()
            {
                var timer = Stopwatch.StartNew();
                CrashLogging.Begin();
                CrashLogging.End(CrashLogging.eOutcome.Ends);
                return timer.Elapsed;
            }
        }

        private FileStream OpenLogFile (string path)
        {
            m_logFile = new StallableFileStream(path);
            return m_logFile;
        }
    }
}
