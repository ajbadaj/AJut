namespace AJut.Core.CrashHost
{
    using System;
    using System.IO;
    using System.Threading;
    using AJut;

    /// <summary>
    /// Logs the <see cref="CrashHostScript"/> lines into a fresh log file, then dies the way it was told to.
    /// Args: {<see cref="eCrashHostDeath"/>} {<see cref="eLogFlushMode"/>} {log directory} [<see cref="CrashHostScript.kStallArg"/>].
    /// For the process runner tests, it waits or prints instead: see <see cref="CrashHostScript.kWaitCommand"/> and <see cref="CrashHostScript.kPrintCommand"/>.
    /// </summary>
    internal static class Program
    {
        private static StallableFileStream g_logFile;

        private static int Main (string[] args)
        {
            switch (args[0])
            {
                case CrashHostScript.kWaitCommand:
                    PrintProcessId();
                    Thread.Sleep(CrashHostScript.kLongestWaitInMilliseconds);
                    return 0;

                case CrashHostScript.kPrintCommand:
                    PrintProcessId();
                    PrintLines(Int32.Parse(args[1]));
                    return 0;
            }

            CrashHostNatives.SuppressCrashDialogs();

            eCrashHostDeath death = Enum.Parse<eCrashHostDeath>(args[0]);
            Logger.ShouldLogToConsole = false;
            Logger.ShouldLogToTrace = false;
            Logger.FlushMode = Enum.Parse<eLogFlushMode>(args[1]);
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            bool shouldStall = args.Length > 3 && args[3] == CrashHostScript.kStallArg;
            if (shouldStall)
            {
                Logger.LogFileOpener = OpenStallableLogFile;
            }

            Logger.CreateAndStartWritingToLogFileIn(args[2]);

            for (int index = 0; index < CrashHostScript.kBurstLineCount; ++index)
            {
                Logger.LogInfo($"{CrashHostScript.kBurstTag} {index}");
            }

            Logger.LogError(CrashHostScript.kErrorTag);

            for (int index = 0; index < CrashHostScript.kTrailingLineCount; ++index)
            {
                Logger.LogInfo($"{CrashHostScript.kTrailingTag} {index}");
            }

            Logger.LogInfo(CrashHostScript.kLastTag);

            if (shouldStall)
            {
                LogIntoAStall();
            }

            Die(death);
            return 0;
        }

        private static FileStream OpenStallableLogFile (string path)
        {
            g_logFile = new StallableFileStream(path);
            return g_logFile;
        }

        private static void LogIntoAStall ()
        {
            // As short as it goes without being no wait at all, since every one of these lines is meant to be left behind
            Logger.WriteWaitLimit = TimeSpan.FromMilliseconds(1);
            g_logFile.Stall();
            for (int index = 0; index < CrashHostScript.kStalledLineCount; ++index)
            {
                Logger.LogInfo($"{CrashHostScript.kStalledTag} {index}");
            }
        }

        private static void PrintProcessId () => Console.WriteLine(CrashHostScript.kProcessIdPrefix + Environment.ProcessId);

        private static void PrintLines (int lineCount)
        {
            var errors = new Thread(_PrintErrors);
            errors.Start();
            for (int index = 0; index < lineCount; ++index)
            {
                Console.Out.WriteLine(CrashHostScript.kOutputLine);
            }

            errors.Join();

            void _PrintErrors ()
            {
                for (int index = 0; index < lineCount; ++index)
                {
                    Console.Error.WriteLine(CrashHostScript.kErrorLine);
                }
            }
        }

        private static void Die (eCrashHostDeath death)
        {
            switch (death)
            {
                case eCrashHostDeath.FailFast:
                    Environment.FailFast("Crash host failing fast on purpose");
                    break;

                case eCrashHostDeath.StackOverflow:
                    RecurseForever(0);
                    break;

                case eCrashHostDeath.UnhandledException:
                    var thrower = new Thread(ThrowUnhandled);
                    thrower.Start();
                    thrower.Join();
                    break;

                case eCrashHostDeath.AccessViolation:
                    CrashHostNatives.StartThreadThatAccessViolates();
                    Thread.Sleep(Timeout.Infinite);
                    break;
            }
        }

        // The + 1 after the call keeps it from being turned into a loop
        private static int RecurseForever (int depth) => RecurseForever(depth + 1) + 1;

        private static void ThrowUnhandled ()
        {
            throw new InvalidOperationException("Crash host throwing unhandled on purpose");
        }
    }
}
