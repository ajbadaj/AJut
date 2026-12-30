namespace AJut.OS.Run
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A trackable run of a process which runs as outlined by it's <see cref="ProcConfiguration"/>. Set it up to track the results however you would like, then run it start it up.
    /// Results will be captured for you, and should errors occur - error reports of the results can be generated.
    /// </summary>
    /// <example>
    /// ProcConfiguration m_p4ProcConfig = new ProcConfiguration("p4");
    /// ...
    /// ProcRunner p4 = m_p4ProcConfig.BuildRunner(timeout = 300);
    /// 
    /// var result = p4.Run("edit C:\\this.txt");
    /// if(!result.Success)
    /// {
    ///     Logger.LogError(result.GenerateFailureReport());
    /// }
    /// </example>
    public class ProcRunner
    {
        public ProcRunner (string processPath, string workingDir, eProcessDisplayRunMode displayMode, int timeout, bool failIfAnyErrors, ExitCodeChecker evaluateDidProcSucceed)
        {
            this.Configuration = new ProcConfiguration(processPath)
            {
                WorkingDir = workingDir,
                DisplayMode = displayMode,
                Timeout = timeout,
                FailIfAnyErrors = failIfAnyErrors,
                EvaluateDidProcSucceed = evaluateDidProcSucceed,
            };
        }
        internal ProcRunner (ProcConfiguration config)
        {
            this.Configuration = config;
        }


        public ProcConfiguration Configuration { get; set; }

        protected internal CancellationToken CancellationToken => m_cancellor.Token;

        public event EventHandler<ProcessOutputReceivedEventArgs> OutputReceived;

        private CancellationTokenSource m_cancellor = new CancellationTokenSource();

        /// <summary>
        /// Ends the run in progress, along with every process it started, and refuses any run after it. Runs that have already
        /// finished keep their results.
        /// </summary>
        public void Cancel ()
        {
            m_cancellor.Cancel();
        }

        /// <summary>
        /// Run the process
        /// </summary>
        /// <param name="arguments">The arguments to pass to the process (default=<c>null</c>)</param>
        public ProcRunResults Run (string arguments = null)
        {
            arguments = arguments ?? String.Empty;
            ProcRunResults results = new ProcRunResults(this.Configuration);
            CancellationToken cancellation = this.CancellationToken;
            if (cancellation.IsCancellationRequested)
            {
                results.FailedDueToCancellation();
                return results;
            }

            try
            {
                using Process proc = new Process { StartInfo = BuildStartInfo(this.Configuration, arguments) };
                var output = new OutputCollector(this);
                proc.OutputDataReceived += output.OnOutputReceived;
                proc.ErrorDataReceived += output.OnErrorReceived;
                proc.Start();

                // The registration lasts only as long as the run does. Letting go of it waits for a cancel already under way,
                //  so past that point it is settled whether this run was cancelled.
                bool wasCancelled = false;
                bool finishedInTime;
                using (cancellation.Register(_OnCancelled))
                {
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    finishedInTime = WaitForExitAndOutput(proc, output, this.Configuration.Timeout);
                }

                proc.OutputDataReceived -= output.OnOutputReceived;
                proc.ErrorDataReceived -= output.OnErrorReceived;

                if (finishedInTime)
                {
                    results.AllDone(output.GetOutputText(), output.GetErrorText(), proc.ExitCode);
                }
                else if (!wasCancelled)
                {
                    results.FailedDueToTimeout();
                }

                // Last, since a killed process leaves an exit code like any other, and its check could take that for a success
                if (wasCancelled)
                {
                    results.FailedDueToCancellation();
                }

                return results;

                void _OnCancelled ()
                {
                    wasCancelled = true;
                    KillWithEverythingItStarted(proc);
                }
            }
            catch (Exception exc)
            {
                results.FailedDueToException(exc);
                return results;
            }
        }

        /// <summary>
        /// Run the process asyncronously
        /// </summary>
        /// <param name="arguments">The arguments to pass to the process (default=<c>null</c>)</param>
        public async Task<ProcRunResults> RunAsync (string arguments = null)
        {
            return await Task.Run(() => Run(arguments), this.CancellationToken);
        }

        // ===========[ Helper Methods ]========================================
        internal static ProcessStartInfo BuildStartInfo (ProcConfiguration config, string arguments)
        {
            // Output can only be collected from a process started without the shell. A visible console program still gets its
            //  window that way, as long as it isn't asked to go without one.
            var startInfo = new ProcessStartInfo
            {
                FileName = config.ProccessPath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = config.DisplayMode == eProcessDisplayRunMode.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            if (!String.IsNullOrEmpty(config.WorkingDir))
            {
                startInfo.WorkingDirectory = config.WorkingDir;
            }

            return startInfo;
        }

        /// <summary>
        /// Waits for the process to exit and for the last of its output to be read. False when it ran out of time, and was
        /// killed for it.
        /// </summary>
        private static bool WaitForExitAndOutput (Process proc, OutputCollector output, int timeout)
        {
            if (timeout == ProcConfiguration.kNoTimeout)
            {
                // With no limit, this waits for the output too
                proc.WaitForExit();
                return true;
            }

            Stopwatch timer = Stopwatch.StartNew();
            if (!proc.WaitForExit(timeout))
            {
                // A killed process is gone in moments. The limit is for one the system can't end yet, stuck in a driver, say.
                const int kLongestWaitForAKill = 5000;
                KillWithEverythingItStarted(proc);
                proc.WaitForExit(kLongestWaitForAKill);
                return false;
            }

            // The process is done, but what it printed last may not have been read yet. That gets the time left, and never less
            //  than a moment, or a process that finished just in time would lose its output. It isn't waited for forever, since
            //  something the process started and left running can hold the output open.
            const int kShortestWaitForOutput = 1000;
            output.WaitForEnd(Math.Max(kShortestWaitForOutput, timeout - (int)timer.ElapsedMilliseconds));
            return true;
        }

        private static void KillWithEverythingItStarted (Process proc)
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch (Exception exc) when (exc is InvalidOperationException or Win32Exception or AggregateException)
            {
                // It finished by itself first, or something in its tree can't be ended. Either way there is no more to do, and
                //  throwing would come out of the caller's Cancel.
                Logger.LogError("[PROC-RUNNER] Could not kill all of a process that was cancelled or out of time", exc);
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>
        /// Gathers what one run prints. Output and errors are read on a thread each, so what they both add to is locked.
        /// </summary>
        private sealed class OutputCollector
        {
            private readonly ProcRunner m_owner;
            private readonly object m_textLock = new object();
            private readonly StringBuilder m_output = new StringBuilder();
            private readonly StringBuilder m_errors = new StringBuilder();
            private readonly TaskCompletionSource m_outputEnd = new TaskCompletionSource();
            private readonly TaskCompletionSource m_errorEnd = new TaskCompletionSource();

            public OutputCollector (ProcRunner owner)
            {
                m_owner = owner;
            }

            public void OnOutputReceived (object sender, DataReceivedEventArgs e)
            {
                // Null is how the end is told
                if (e.Data == null)
                {
                    m_outputEnd.TrySetResult();
                    return;
                }

                m_owner.OutputReceived?.Invoke(m_owner, ProcessOutputReceivedEventArgs.Output(e.Data));
                lock (m_textLock)
                {
                    m_output.AppendLine(e.Data);
                }
            }

            public void OnErrorReceived (object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null)
                {
                    m_errorEnd.TrySetResult();
                    return;
                }

                m_owner.OutputReceived?.Invoke(m_owner, ProcessOutputReceivedEventArgs.Error(e.Data));
                lock (m_textLock)
                {
                    m_output.AppendLine(e.Data);
                    m_errors.AppendLine(e.Data);
                }
            }

            public void WaitForEnd (int timeout) => Task.WaitAll(new Task[] { m_outputEnd.Task, m_errorEnd.Task }, timeout);

            /// <summary>Everything printed, errors included, in the order it was read</summary>
            public string GetOutputText ()
            {
                lock (m_textLock)
                {
                    return m_output.ToString();
                }
            }

            public string GetErrorText ()
            {
                lock (m_textLock)
                {
                    return m_errors.ToString();
                }
            }
        }
    }

}
