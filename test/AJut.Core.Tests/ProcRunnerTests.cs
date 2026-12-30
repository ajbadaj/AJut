namespace AJut.Core.UnitTests
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using AJut.Core.CrashHost;
    using AJut.OS.Run;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Runs <see cref="CrashHostScript"/>'s wait and print commands through a <see cref="ProcRunner"/>
    /// </summary>
    [TestClass]
    public class ProcRunnerTests
    {
        // A limit for what should take no time at all, long enough for a machine that is busy with other things
        private const int kGenerousLimit = 60000;

        [TestMethod]
        public void Run_PastItsTimeout_KillsTheProcess ()
        {
            // A timeout the process did not get as far as printing its id in proves nothing, so try again with a longer one
            const int kFirstTimeout = 2000;
            for (int timeout = kFirstTimeout; timeout <= kGenerousLimit; timeout *= 2)
            {
                var listener = new Listener();
                ProcRunResults results = RunHost(CrashHostScript.kWaitCommand, listener, timeout);

                Assert.IsTrue(results.IsFailureDueToTimeout);
                Assert.IsFalse(results.Success);
                if (listener.ProcessId is int processId)
                {
                    bool wasLeftRunning = KillIfRunning(processId);
                    Assert.IsFalse(wasLeftRunning, "The timed out process was still running after Run returned");
                    return;
                }
            }

            Assert.Fail("The process never printed its id");
        }

        [TestMethod]
        public void Cancel_WhileRunning_EndsTheRunAsCancelledAndNeverAsASuccess ()
        {
            // An exit code check that takes anything, which would call a killed process a success
            var listener = new Listener();
            ProcRunner runner = BuildHostRunner(listener, ProcConfiguration.kNoTimeout);
            runner.Configuration.EvaluateDidProcSucceed = _ => true;

            // What the caller of Run sees is what the results say as it returns, not what they come to say later
            bool wasSuccessAsReturned = false;
            bool wasCancelledAsReturned = false;
            Task run = Task.Run(_Run);
            Assert.IsTrue(listener.HeardProcessId.Wait(kGenerousLimit), "The process never printed its id");
            runner.Cancel();

            Assert.IsTrue(run.Wait(kGenerousLimit), "The run outlasted its cancel");
            Assert.IsFalse(KillIfRunning(listener.ProcessId.Value));
            Assert.IsTrue(wasCancelledAsReturned);
            Assert.IsFalse(wasSuccessAsReturned);

            void _Run ()
            {
                ProcRunResults results = runner.Run(CrashHostScript.kWaitCommand);
                wasSuccessAsReturned = results.Success;
                wasCancelledAsReturned = results.WasCancelled;
            }
        }

        [TestMethod]
        public void Cancel_AfterARunFinished_LeavesItsResultsAlone ()
        {
            ProcRunner runner = BuildHostRunner(new Listener(), ProcConfiguration.kNoTimeout);
            ProcRunResults results = runner.Run($"{CrashHostScript.kPrintCommand} 1");
            Assert.IsTrue(results.Success, results.GenerateFailureReport());

            runner.Cancel();

            Assert.IsTrue(results.Success, "The run had already finished");
            Assert.IsFalse(results.WasCancelled);
        }

        [TestMethod]
        public void Run_WithATimeout_ReturnsEverythingTheProcessPrinted ()
        {
            // Few enough lines that the process can exit without anyone having read them, and a listener that takes its time
            const int kLineCount = 100;
            var listener = new Listener { WaitsForTheProcessToExit = true };

            ProcRunResults results = RunHost($"{CrashHostScript.kPrintCommand} {kLineCount}", listener, kGenerousLimit);

            Assert.IsTrue(results.Success, results.GenerateFailureReport());
            Assert.AreEqual(kLineCount, CountLines(results.OutputText, CrashHostScript.kOutputLine));
            Assert.AreEqual(kLineCount, CountLines(results.ErrorText, CrashHostScript.kErrorLine));
        }

        [TestMethod]
        public void Run_OutputAndErrorsAtOnce_KeepsEveryLineOfBoth ()
        {
            const int kLineCount = 20000;
            ProcRunResults results = RunHost($"{CrashHostScript.kPrintCommand} {kLineCount}", new Listener(), ProcConfiguration.kNoTimeout);

            Assert.IsTrue(results.Success, results.GenerateFailureReport());
            Assert.AreEqual(kLineCount, CountLines(results.OutputText, CrashHostScript.kOutputLine));
            Assert.AreEqual(kLineCount, CountLines(results.OutputText, CrashHostScript.kErrorLine));
            Assert.AreEqual(kLineCount, CountLines(results.ErrorText, CrashHostScript.kErrorLine));
        }

        // Checked without starting anything, since a visible process would put a window on the screen of whoever runs this
        [TestMethod]
        [DataRow(eProcessDisplayRunMode.Hidden, false)]
        [DataRow(eProcessDisplayRunMode.Visible, true)]
        public void BuildStartInfo_CollectsTheOutput_WhetherOrNotThereIsAWindow (eProcessDisplayRunMode displayMode, bool hasWindow)
        {
            ProcessStartInfo startInfo = ProcRunner.BuildStartInfo(new ProcConfiguration("any") { DisplayMode = displayMode }, "");

            Assert.AreEqual(hasWindow, !startInfo.CreateNoWindow);
            Assert.IsTrue(startInfo.RedirectStandardOutput && startInfo.RedirectStandardError);
            Assert.IsFalse(startInfo.UseShellExecute, "Process.Start refuses to redirect the output of a process started through the shell");
        }

        // ===========[ Helper Methods ]========================================
        private static ProcRunResults RunHost (string arguments, Listener listener, int timeout) => BuildHostRunner(listener, timeout).Run(arguments);

        private static ProcRunner BuildHostRunner (Listener listener, int timeout)
        {
            string fileName = "AJut.Core.CrashHost" + (OperatingSystem.IsWindows() ? ".exe" : "");
            var config = new ProcConfiguration(Path.Combine(AppContext.BaseDirectory, fileName))
            {
                Timeout = timeout,
                FailIfAnyErrors = false,
            };

            // The runner goes when the test does, and takes the listener with it
            ProcRunner runner = config.BuildRunner();
            runner.OutputReceived += listener.OnOutputReceived;
            return runner;
        }

        private static int CountLines (string text, string line)
        {
            int count = 0;
            foreach (string candidate in text.Split(Environment.NewLine))
            {
                if (candidate == line)
                {
                    ++count;
                }
            }

            return count;
        }

        private static bool KillIfRunning (int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                if (process.HasExited)
                {
                    return false;
                }

                process.Kill();
                return true;
            }
            catch (ArgumentException)
            {
                // What GetProcessById throws when nothing is running with that id
                return false;
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>Hears the process id the host prints first</summary>
        private sealed class Listener
        {
            private int m_processId;

            public ManualResetEventSlim HeardProcessId { get; } = new ManualResetEventSlim();
            public int? ProcessId => this.HeardProcessId.IsSet ? m_processId : null;

            /// <summary>Holds up the reading of the output until the process that printed it is gone</summary>
            public bool WaitsForTheProcessToExit { get; init; }

            public void OnOutputReceived (object sender, ProcessOutputReceivedEventArgs e)
            {
                if (!e.OutputText.StartsWith(CrashHostScript.kProcessIdPrefix))
                {
                    return;
                }

                m_processId = Int32.Parse(e.OutputText.Substring(CrashHostScript.kProcessIdPrefix.Length));
                this.HeardProcessId.Set();
                if (this.WaitsForTheProcessToExit)
                {
                    WaitForExit(m_processId);

                    // Long enough for a run that doesn't wait for its output to have returned without it
                    const int kHeadStart = 500;
                    Thread.Sleep(kHeadStart);
                }
            }

            private static void WaitForExit (int processId)
            {
                try
                {
                    using Process process = Process.GetProcessById(processId);
                    process.WaitForExit(kGenerousLimit);
                }
                catch (ArgumentException)
                {
                    // Already gone
                }
            }
        }
    }
}
