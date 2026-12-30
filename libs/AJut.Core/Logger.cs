namespace AJut
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;

    /// <summary>
    /// Transmits logged information from any thread to any combination of a log file, the <see cref="Console"/>, the debug <see cref="Trace"/>, and an attached debugger.
    /// </summary>
    public partial class Logger : IDisposable
    {
        // 24 hour clock, since the 12 hour one needs an AM/PM marker that some cultures print as nothing at all
        private const string kDefaultLogFilenameFormat = "log-{0:MM.dd.yyyy-HH.mm.ss}.txt";
        private const string kDefaultDateTimeFormat = "MM.dd.yyyy-HH.mm.ss";
        private const long kDefaultLogFileSplitSizeBytes = 5L * 1024L * 1024L;

        /// <summary>
        /// How many lines can be queued for the log file before info lines start being dropped. Errors always get a place.
        /// </summary>
        internal const int kQueuedLineLimit = 50000;

        private static readonly TimeSpan kDefaultWriteWaitLimit = TimeSpan.FromMilliseconds(20);

        // One instance for the life of the process - retargeting the file never replaces it, so settings made before a
        //  log file is started (verbosity, scenarios, formats, output switches) carry through
        private static readonly Logger g_LoggerInstance = new Logger();
        private static readonly LogType kInfoType = new InfoLogType();
        private static readonly LogType kErrorType = new ErrorLogType();
        private static volatile Action<string> g_singleOverrideLogTarget;

        private readonly LogFileWriter m_fileWriter;
        private readonly LogVerbosityManager m_verbosityManager = new LogVerbosityManager();

        private volatile bool m_shouldLogToConsole;
        private volatile bool m_shouldLogToTrace;
        private volatile bool m_shouldLogToDebug;
        private volatile bool m_shouldLogToAttachedDebugger;
        private volatile bool m_isEnabled = true;
        private volatile eLogFlushMode m_flushMode = eLogFlushMode.FlushToDisk;
        private volatile string m_dateTimeFormat = kDefaultDateTimeFormat;
        private long m_slowWriteThresholdTicks;

        #region ========== Instance Code ==========
        private Logger ()
        {
            m_fileWriter = new LogFileWriter(this);
            SetDebugDefaults();
        }

        /// <summary>
        /// Set the debug defaults (only called in Debug)
        /// </summary>
        [Conditional("DEBUG")]
        private void SetDebugDefaults ()
        {
            m_shouldLogToConsole = true;
            m_shouldLogToTrace = true;
            //m_shouldLogToDebug = true;
        }

        /// <summary>
        /// The format of the log filename (given a <see cref="DateTime"/>). NOTE: Unlike -ALL- other properties, this will not change an actively running log file session, so set this before <see cref="CreateAndStartWritingToLogFileIn"/> is called.
        /// </summary>
        /// <remarks>
        /// Unlike -ALL- other properties, this will not change an actively running log file session, so set this before <see cref="CreateAndStartWritingToLogFileIn"/> is called.
        /// </remarks>
        public static string LogFilenameFormat { get; set; } = kDefaultLogFilenameFormat;

        /// <summary>
        /// The maximum file size in bytes before the logger splits to a new file. Set to 0 to disable splitting. Default is 5 MB.
        /// </summary>
        public static long LogFileSplitSizeBytes { get; set; } = kDefaultLogFileSplitSizeBytes;

        /// <summary>
        /// Sets a single override log target that supersedes all other outputs (console, trace, debug, file).
        /// When set, the formatted output string is passed to this action and no other target receives it.
        /// Pass null to clear the override and restore normal output routing.
        /// </summary>
        public static void SetSingleOverrideLogTarget (Action<string> target)
        {
            g_singleOverrideLogTarget = target;
        }

        /// <summary>
        /// The verbosity manager that controls what gets logged and supports dynamic scenario-based verbosity raising.
        /// </summary>
        public static LogVerbosityManager VerbosityManager => g_LoggerInstance.m_verbosityManager;

        /// <summary>
        /// Indicates if calls to <see cref="Logger"/> should additionally direct to <see cref="Console"/> (default to true in debug, false otherwise)
        /// </summary>
        public static bool ShouldLogToConsole
        {
            get => g_LoggerInstance.m_shouldLogToConsole;
            set => g_LoggerInstance.m_shouldLogToConsole = value;
        }

        /// <summary>
        /// Indicates if calls to <see cref="Logger"/> should additionally direct to <see cref="Trace"/> (default to true in debug, false otherwise)
        /// </summary>
        public static bool ShouldLogToTrace
        {
            get => g_LoggerInstance.m_shouldLogToTrace;
            set => g_LoggerInstance.m_shouldLogToTrace = value;
        }

        public static bool ShouldLogToDebug
        {
            get => g_LoggerInstance.m_shouldLogToDebug;
            set => g_LoggerInstance.m_shouldLogToDebug = value;
        }

        /// <summary>
        /// Indicates if every line should also go to an attached debugger (the Visual Studio Output window, for instance) - but
        /// only while one is attached, so with no debugger it costs one check a line. Unlike <see cref="ShouldLogToTrace"/>, this
        /// goes straight to the debugger and skips trace listeners entirely. Default is false.
        /// </summary>
        public static bool ShouldLogToAttachedDebugger
        {
            get => g_LoggerInstance.m_shouldLogToAttachedDebugger;
            set => g_LoggerInstance.m_shouldLogToAttachedDebugger = value;
        }

        /// <summary>
        /// How far each line is pushed before the log call returns - see <see cref="eLogFlushMode"/>. Default is
        /// <see cref="eLogFlushMode.FlushToDisk"/>, the safest and the slowest.
        /// </summary>
        /// <remarks>
        /// <see cref="eLogFlushMode.FlushToOS"/> is what most apps want: every line still survives the process crashing, without
        /// each one (and every other thread logging behind it) waiting on the drive.
        /// <para/>
        /// A log call only waits so long for this, see <see cref="WriteWaitLimit"/>.
        /// </remarks>
        public static eLogFlushMode FlushMode
        {
            get => g_LoggerInstance.m_flushMode;
            set => g_LoggerInstance.m_flushMode = value;
        }

        /// <summary>
        /// When a write to the log file takes at least this long, the logger adds a line of its own saying how long it took and
        /// how many lines queued up behind it, whatever the verbosity. <see cref="TimeSpan.Zero"/> (the default) turns this off.
        /// </summary>
        /// <remarks>
        /// A write that stalls gets one line for the whole stall, once it is over. The report line itself is never timed.
        /// </remarks>
        public static TimeSpan SlowWriteThreshold
        {
            get => TimeSpan.FromTicks(Interlocked.Read(ref g_LoggerInstance.m_slowWriteThresholdTicks));
            set => Interlocked.Exchange(ref g_LoggerInstance.m_slowWriteThresholdTicks, Math.Max(0L, value.Ticks));
        }

        /// <summary>
        /// The longest a log call waits for its line to get as far as <see cref="FlushMode"/> says. When a write takes longer than
        /// that (the drive has stalled, most likely), the call returns and leaves the line queued, and no other log call waits
        /// until the queue has caught up. Default is 20 milliseconds.
        /// </summary>
        /// <remarks>
        /// The lines logged during a stall still end up in the file, with two exceptions. A process that dies in the middle of one
        /// loses the lines logged since it began, so call <see cref="TryFlush"/> on the way down wherever there is the chance to.
        /// And once 50,000 lines are queued, an info line has to wait for room. While lines are still being written it does, even
        /// past this limit. When nothing has been for this long the write has stalled, and from then until the queue has caught
        /// up, info lines that find it full are dropped right away. A line in the log says how many were.
        /// <para/>
        /// To have every line in the file before its log call returns, however long that takes, set this to
        /// <see cref="Timeout.InfiniteTimeSpan"/>. <see cref="TimeSpan.Zero"/> never waits at all, and neither does
        /// <see cref="eLogFlushMode.Buffered"/> unless the queue is full. Can be changed at any time, including while other
        /// threads are logging.
        /// <para/>
        /// Windows only wakes a waiting thread every 15 milliseconds or so, which makes the default come to a little over 30 there.
        /// </remarks>
        public static TimeSpan WriteWaitLimit
        {
            get => g_LoggerInstance.m_fileWriter.WaitLimit;
            set => g_LoggerInstance.m_fileWriter.WaitLimit = value;
        }

        /// <summary>
        /// Opens the file at the path it is given for each log file started or split to, so that tests can hand the logger a
        /// stream they control. The stream should not buffer, since nothing flushes it.
        /// </summary>
        internal static Func<string, FileStream> LogFileOpener { get; set; } = OpenLogFile;

        /// <summary>
        /// How long the process would be held up for a stalled log if it exited right now
        /// </summary>
        internal static TimeSpan ExitFlushLimit => g_LoggerInstance.m_fileWriter.ExitFlushLimit;

        /// <summary>
        /// What the logger does when the process exits, so that tests can have it done without exiting
        /// </summary>
        /// <param name="noticeWaitLimit">How much longer to wait for the logger's own notices, once every line is out</param>
        internal static void FlushForExit (TimeSpan noticeWaitLimit) => g_LoggerInstance.m_fileWriter.FlushForExit(noticeWaitLimit);

        /// <summary>
        /// The format used when adding in date time to log statements
        /// </summary>
        public static string DateTimeFormat
        {
            get => g_LoggerInstance.m_dateTimeFormat;
            set => g_LoggerInstance.m_dateTimeFormat = value;
        }

        /// <summary>
        /// Indicates if the logger is currently enabled (if false, log info/error calls to <see cref="Logger"/> do nothing).
        /// </summary>
        public static bool IsEnabled => g_LoggerInstance.m_isEnabled;

        /// <summary>
        /// Enables logging
        /// </summary>
        public static void Enable ()
        {
            g_LoggerInstance.m_isEnabled = true;
        }

        /// <summary>
        /// Disables logging
        /// </summary>
        public static void Disable ()
        {
            ForceFlushToFile();
            g_LoggerInstance.m_isEnabled = false;
        }

        // Append, so reopening a file that already has lines in it carries on after them rather than writing over them
        private static FileStream OpenLogFile (string path)
        {
            // The writer hands over whole batches of lines, and has to know which ones the OS turned down. With a buffer in the
            //  stream as well, a failed write would leave its lines in there to be tried again by some later one.
            const int kUnbuffered = 0;
            return new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read, kUnbuffered);
        }

        /// <summary>
        /// Reads back everything logged to the current log file so far, waiting for as long as it takes for all of it to be
        /// written. The file stays open throughout, and lines logged afterward carry on appending to it.
        /// </summary>
        public static string ReadCurrentLogFromDisk ()
        {
            // Handing what is queued and buffered to the OS is all a reader needs, reads come through the same OS cache
            string logFilePath = g_LoggerInstance.m_fileWriter.FlushForReading();
            using (var stream = new FileStream(logFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>
        /// Disposes of the logger instance
        /// </summary>
        public void Dispose ()
        {
            m_fileWriter.SwitchToFile(null);
        }

        #endregion

        /// <summary>
        /// The file path that the logger is currently writing to
        /// </summary>
        public static string LogFilePath => g_LoggerInstance.m_fileWriter.LogFilePath;

        /// <summary>
        /// Sets up the log file for writing, closing whatever log file was open before. Every other setting on the logger
        /// (verbosity and scenarios, formats, flush mode, output switches) carries over untouched. Everything logged before this
        /// goes in the old file and everything after in the new one, so this waits for as long as the old file takes to finish.
        /// </summary>
        /// <param name="directoryPath">Path to the directory under which we should create a new log file, or null to close the current file and stop writing to disk</param>
        public static void CreateAndStartWritingToLogFileIn (string directoryPath)
        {
            string logFilePath = null;
            if (directoryPath != null)
            {
                string logFileName = AJut.IO.PathHelpers.SanitizeFileName(String.Format(LogFilenameFormat, DateTime.Now));
                logFilePath = Path.Combine(directoryPath, logFileName);
            }

            g_LoggerInstance.m_fileWriter.SwitchToFile(logFilePath);
        }

        /// <summary>
        /// Forces flushing all pending log statements all the way to the physical disk, waiting for as long as that takes
        /// </summary>
        /// <remarks>
        /// NOTE: Lines already reach the OS after each call unless <see cref="FlushMode"/> is <see cref="eLogFlushMode.Buffered"/>,
        /// or a write has stalled, which is enough to survive the process dying - this is for surviving the machine going down
        /// too. An app that is on its way down should use <see cref="TryFlush"/>, which can't be held up by a stalled drive.
        /// </remarks>
        public static void ForceFlushToFile ()
        {
            g_LoggerInstance.m_fileWriter.Flush(eLogFlushMode.FlushToDisk, Timeout.InfiniteTimeSpan)?.ThrowIfFailed();
        }

        /// <summary>
        /// Flushes everything logged so far, giving up after a time limit. This is the one to call when the app is going down:
        /// it gets out whatever a stalled write is still holding up, without risking being held up for good itself. It never
        /// throws over a file error.
        /// </summary>
        /// <param name="pushTo">How far to push. <see cref="eLogFlushMode.FlushToOS"/> is enough to survive the process dying,
        /// <see cref="eLogFlushMode.FlushToDisk"/> is for surviving the machine going down too. A flush always goes at least as
        /// far as the OS, so <see cref="eLogFlushMode.Buffered"/> means the same as <see cref="eLogFlushMode.FlushToOS"/> here</param>
        /// <param name="waitLimit">The longest to wait, whatever <see cref="WriteWaitLimit"/> is, or
        /// <see cref="Timeout.InfiniteTimeSpan"/> to wait for as long as it takes</param>
        /// <returns>True if everything logged before the call got that far. False if time ran out, in which case it all still goes
        /// out if the process lives long enough, or if the file is not taking lines, in which case some are already lost.</returns>
        public static bool TryFlush (eLogFlushMode pushTo, TimeSpan waitLimit)
        {
            LogFileWriter.FileRequest flush = g_LoggerInstance.m_fileWriter.Flush(pushTo, waitLimit);
            return flush != null && flush.Failure == null;
        }

        /// <summary>
        /// Indicates whether an info line at the given verbosity would be logged right now, so a hot path can skip building a
        /// message that would only be thrown away.
        /// </summary>
        /// <remarks>
        /// This only reads <see cref="LogVerbosityManager.EffectiveVerbosity"/>, it never runs scenarios - so don't guard a line
        /// that is itself meant to set off a scenario, since skipping it means the scenario never sees it. Past that it errs on
        /// the side of yes: it can say yes to a line a scenario's <see cref="LogVerbosityScenario.AppliesTo"/> then turns away, but
        /// never no to a line that would have been logged. Errors ignore verbosity, so there is nothing to ask here for those.
        /// </remarks>
        public static bool WouldLog (eLogVerbosity verbosity)
        {
            if (!g_LoggerInstance.m_isEnabled)
            {
                return false;
            }

            if (verbosity == eLogVerbosity.Force)
            {
                return true;
            }

            eLogVerbositySetting effective = g_LoggerInstance.m_verbosityManager.EffectiveVerbosity;
            return effective != eLogVerbositySetting.None && (int)verbosity <= (int)effective;
        }

        /// <summary>
        /// Log information
        /// </summary>
        /// <param name="message">The message to log</param>
        /// <param name="verbosity">The minimum manager verbosity required for this message to appear. Defaults to Normal.</param>
        /// <remarks>
        /// The <see cref="Logger"/> only differentiates between error, and not error - this is to log something that is not an error.
        /// </remarks>
        public static void LogInfo (string message, eLogVerbosity verbosity = eLogVerbosity.Normal)
            => DoLog(kInfoType, message, verbosity);

        /// <summary>
        /// Log information - but only if the target compilation is Debug.
        /// </summary>
        /// <param name="message">The message to log</param>
        /// <param name="verbosity">The minimum manager verbosity required for this message to appear. Defaults to Normal.</param>
        /// <remarks>
        /// The <see cref="Logger"/> only differentiates between error, and not error - this is to log something that is not an error.
        /// </remarks>
        [Conditional("DEBUG")]
        public static void LogDebugInfo (string message, eLogVerbosity verbosity = eLogVerbosity.Normal)
            => DoLog(kInfoType, message, verbosity);

        /// <summary>
        /// Log error
        /// </summary>
        /// <param name="message">The message to log</param>
        /// <remarks>
        /// The <see cref="Logger"/> only differentiates between error, and not error - this is to log something that *is* an error.
        /// </remarks>
        public static void LogError (string message)
        {
            DoLog(kErrorType, message);
        }

        /// <summary>
        /// Log an <see cref="Exception"/> as, using it's message as the log error text
        /// </summary>
        /// <param name="exc">The exception to log</param>
        /// <remarks>
        /// The <see cref="Logger"/> only differentiates between error, and not error - this is to log something that *is* an error.
        /// </remarks>
        public static void LogError (Exception exc)
        {
            DoLog(kErrorType, $"Exception Encountered: {exc}");
        }

        /// <summary>
        /// Log an error using a message, and text from an <see cref="Exception"/>
        /// </summary>
        /// <param name="message">The error message to log</param>
        /// <param name="exc">The exception to log</param>
        /// <remarks>
        /// The <see cref="Logger"/> only differentiates between error, and not error - this is to log something that *is* an error.
        /// </remarks>
        public static void LogError (string message, Exception exc)
        {
            DoLog(kErrorType, $"{message}\nException Encountered: {exc}");
        }

        /// <summary>
        /// Puts the logger back the way a fresh process has it: no log file, no override target, every setting at its default,
        /// and no scenarios. The logger is one static instance, so this is how tests keep from leaking settings into each other.
        /// </summary>
        internal static void ResetToDefaults ()
        {
            CreateAndStartWritingToLogFileIn(null);
            g_singleOverrideLogTarget = null;
            LogFilenameFormat = kDefaultLogFilenameFormat;
            LogFileSplitSizeBytes = kDefaultLogFileSplitSizeBytes;
            LogFileOpener = OpenLogFile;

            Logger logger = g_LoggerInstance;
            logger.m_fileWriter.ResetToDefaults();
            logger.m_shouldLogToConsole = false;
            logger.m_shouldLogToTrace = false;
            logger.m_shouldLogToDebug = false;
            logger.m_shouldLogToAttachedDebugger = false;
            logger.SetDebugDefaults();
            logger.m_isEnabled = true;
            logger.m_flushMode = eLogFlushMode.FlushToDisk;
            logger.m_dateTimeFormat = kDefaultDateTimeFormat;
            Interlocked.Exchange(ref logger.m_slowWriteThresholdTicks, 0L);
            logger.m_verbosityManager.ResetToDefaults();
        }

        private static void DoLog (LogType logType, string message, eLogVerbosity verbosity = eLogVerbosity.Normal)
        {
            Logger logger = g_LoggerInstance;
            if (!logger.m_isEnabled)
            {
                return;
            }

            // Scenarios evaluate BEFORE the gate check so a message that would be suppressed can still trigger a scenario which
            //  lets that same message through. The level comes back from this line's own pass through the scenarios, so another
            //  thread switching a scenario off in the meantime can't drop the line that switched it on.
            eLogVerbositySetting admitLevel = logger.m_verbosityManager.ProcessLogLine(message, logType.IsError);

            // Force verbosity bypasses all filtering (None gate and verbosity level gate).
            if (verbosity != eLogVerbosity.Force)
            {
                if (admitLevel == eLogVerbositySetting.None)
                {
                    return;
                }
                if (!logType.IsError && (int)verbosity > (int)admitLevel)
                {
                    return;
                }
            }

            logger.Emit(logType, message);
        }

        private void Emit (LogType logType, string message)
        {
            Action<string> overrideTarget = g_singleOverrideLogTarget;
            if (overrideTarget != null)
            {
                overrideTarget(logType.GenerateOutputText(message));
                return;
            }

            string output = m_fileWriter.WriteLine(logType, message);
            this.MirrorOutput(logType, output);
        }

        /// <summary>
        /// Sends a line the logger wrote about itself to the other outputs. Runs on the thread pool.
        /// </summary>
        private void MirrorNotice (string output)
        {
            try
            {
                this.MirrorOutput(kInfoType, output);
            }
            catch
            {
                // A trace listener that throws would normally throw at whoever logged. Nobody did here, and left to go it would
                //  end the process.
            }
        }

        private void MirrorOutput (LogType logType, string output)
        {
            if (m_shouldLogToConsole)
            {
                if (logType.IsError)
                {
                    Console.Error.WriteLine(output);
                }
                else
                {
                    Console.Out.WriteLine(output);
                }
            }

            if (m_shouldLogToTrace)
            {
                if (logType.IsError)
                {
                    Trace.TraceError(output);
                }
                else
                {
                    Trace.WriteLine(output);
                }
            }

            if (m_shouldLogToDebug)
            {
                Debug.WriteLine(output);
            }

            if (m_shouldLogToAttachedDebugger && Debugger.IsAttached)
            {
                Debugger.Log(0, null, output);
            }
        }

        private abstract class LogType
        {
            public virtual bool IsError { get; } = false;
            public abstract string GenerateOutputText (string message);
        };

        private class InfoLogType : LogType
        {
            public override string GenerateOutputText (string message) => $"\r\n[Info] {DateTime.Now.ToString(Logger.DateTimeFormat)} |   {message}";
        }

        private class ErrorLogType : LogType
        {
            public override bool IsError { get; } = true;
            public override string GenerateOutputText (string message) => $"\r\n[Error] {DateTime.Now.ToString(Logger.DateTimeFormat)} |   {message}";
        }
    }
}
