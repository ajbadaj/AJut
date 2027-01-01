namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How an app ends when something is wrong with its log file: it always does end, and what it was crashing from is in the log if
    /// the file will take it. Each one is an app of its own, see <see cref="ExitHost"/>.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ApplicationExitTests
    {
        // Far longer than the ten seconds an app gives a stalled log on its way out
        private static readonly TimeSpan kLongestWait = TimeSpan.FromSeconds(60);

        private string m_folder;

        [TestInitialize]
        public void Setup () => m_folder = Directory.CreateTempSubdirectory("ajut-gtk-tests-").FullName;

        [TestCleanup]
        public void Teardown () => Directory.Delete(m_folder, true);

        // All at once, since each takes those ten seconds
        [TestMethod]
        public async Task LogFileStalledForGood_AppEndsAnyway ()
        {
            eExitHostEnd[] ends = Enum.GetValues<eExitHostEnd>();
            EndedApp[] apps = await Task.WhenAll(ends.Select(end => this.RunApp(end, eExitHostLogFile.StallsForGood)));

            IEnumerable<eExitHostEnd> stuck = apps.Where(app => app.ExitCode == null).Select(app => app.End);
            Assert.AreEqual(String.Empty, String.Join(", ", stuck), "These were still waiting on the log file");
            Assert.AreEqual(0, apps[0].ExitCode, "It returned, so it ended well");
        }

        [TestMethod]
        [DataRow(eExitHostEnd.ThreadThrows)]
        [DataRow(eExitHostEnd.SignalHandlerThrows)]
        [DataRow(eExitHostEnd.TimeoutThrows)]
        public async Task LogFileStalledForAMoment_WhatWentWrongIsInItOnce (eExitHostEnd end)
        {
            EndedApp app = await this.RunApp(end, eExitHostLogFile.StallsForAMoment);

            Assert.IsNotNull(app.ExitCode, "It never ended");
            Assert.AreNotEqual(0, app.ExitCode, "It crashed");
            Assert.AreEqual(1, app.LogText.Split(ExitHost.kFailure).Length - 1, "How many times the log says why: " + app.LogText);
        }

        [TestMethod]
        public async Task LogFileRefusedAWrite_AppStillEndsWell ()
        {
            EndedApp app = await this.RunApp(eExitHostEnd.Returns, eExitHostLogFile.RefusesWrites);
            Assert.AreEqual(0, app.ExitCode, app.Errors);
        }

        // ===========[ Helper Methods ]===================================
        private async Task<EndedApp> RunApp (eExitHostEnd end, eExitHostLogFile logFile)
        {
            string dataFolder = Path.Combine(m_folder, end.ToString());
            string program = Path.Combine(AppContext.BaseDirectory, typeof(ExitHost).Assembly.GetName().Name);
            var startInfo = new ProcessStartInfo(program, new[] { end.ToString(), logFile.ToString(), dataFolder })
            {
                UseShellExecute = false,
                RedirectStandardError = true,
            };

            using (Process process = Process.Start(startInfo))
            {
                Task<string> errors = process.StandardError.ReadToEndAsync();
                int? exitCode = null;
                try
                {
                    await process.WaitForExitAsync().WaitAsync(kLongestWait);
                    exitCode = process.ExitCode;
                }
                catch (TimeoutException)
                {
                    process.Kill();
                }

                Assert.IsTrue(Directory.Exists(dataFolder), "The app never got as far as its setup: " + await errors);
                string logFilePath = Directory.GetFiles(dataFolder, "*", SearchOption.AllDirectories).Single();
                return new EndedApp(end, exitCode, File.ReadAllText(logFilePath), await errors);
            }
        }

        // ===========[ Subclasses/structs ]===================================
        /// <param name="End">How it was told to end</param>
        /// <param name="ExitCode">Null when it was still going after <see cref="kLongestWait"/></param>
        /// <param name="LogText">What reached its log file</param>
        /// <param name="Errors">What it wrote on standard error</param>
        private sealed record EndedApp (eExitHostEnd End, int? ExitCode, string LogText, string Errors);
    }
}
