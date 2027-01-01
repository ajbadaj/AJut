namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Threading;
    using AJut;
    using AJut.Core.CrashHost;

    /// <summary>The ways <see cref="ExitHost"/> can end</summary>
    public enum eExitHostEnd
    {
        /// <summary>The program gets to the end and returns</summary>
        Returns,

        /// <summary>An exception nobody catches, on a thread of its own</summary>
        ThreadThrows,

        /// <summary>An exception out of a signal handler, which the app's processor doesn't handle</summary>
        SignalHandlerThrows,

        /// <summary>An exception out of a timeout, which ends the app even though its processor says it was handled</summary>
        TimeoutThrows,
    }

    /// <summary>What the log file of <see cref="ExitHost"/> does by the time it ends</summary>
    public enum eExitHostLogFile
    {
        /// <summary>It never finishes another write</summary>
        StallsForGood,

        /// <summary>It is stuck when the app's exception processor is called, and works again a little later</summary>
        StallsForAMoment,

        /// <summary>It fails every write</summary>
        RefusesWrites,
    }

    /// <summary>
    /// What this project does when it is run as a program rather than as tests: a small app set up with
    /// <see cref="ApplicationUtilities.RunOnetimeSetup"/> that ends one way, with something wrong with its log file. Setup is once for a
    /// process, and the tests couldn't outlive the end of theirs. It opens no window and needs no display.
    /// Args: {<see cref="eExitHostEnd"/>} {<see cref="eExitHostLogFile"/>} {app data folder}.
    /// </summary>
    internal static class ExitHost
    {
        public const string kFailure = "[WHAT-WENT-WRONG]";

        private static StallableFileStream g_logFile;
        private static eExitHostEnd g_end;
        private static eExitHostLogFile g_logFileState;

        private static int Main (string[] args)
        {
            g_end = Enum.Parse<eExitHostEnd>(args[0]);
            g_logFileState = Enum.Parse<eExitHostLogFile>(args[1]);
            CrashHostNatives.SuppressCrashDialogs();

            // 1. The app, with a log file that can be made to misbehave
            GLib.Module.Initialize();
            Gio.Module.Initialize();
            Logger.ShouldLogToConsole = false;
            Logger.LogFileOpener = OpenLogFile;
            ApplicationUtilities.RunOnetimeSetup(new ApplicationSetupConfig("ExitHost")
            {
                StorageRootOverride = args[2],
                OnExceptionReceived = OnExceptionReceived,
            });

            // 2. Trouble with the file, and a line that meets it
            if (g_logFileState == eExitHostLogFile.RefusesWrites)
            {
                g_logFile.WriteFailure = new IOException("Refused on purpose");
            }
            else
            {
                g_logFile.Stall();
            }

            Logger.LogInfo("The last line before the end");

            // An app can have its log calls wait for as long as a write takes, which mustn't keep a crash from ending it
            if (g_logFileState == eExitHostLogFile.StallsForGood)
            {
                Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            }

            // 3. The end
            End();
            return 0;
        }

        private static FileStream OpenLogFile (string path)
        {
            g_logFile = new StallableFileStream(path);
            return g_logFile;
        }

        private static void End ()
        {
            switch (g_end)
            {
                case eExitHostEnd.ThreadThrows:
                    var thrower = new Thread(Throw);
                    thrower.Start();
                    thrower.Join();
                    break;

                case eExitHostEnd.SignalHandlerThrows:
                    Gio.SimpleAction action = Gio.SimpleAction.New("throw", null);
                    action.OnActivate += (sender, e) => Throw();
                    action.Activate(null);
                    break;

                case eExitHostEnd.TimeoutThrows:
                    GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 0, ThrowFromTimeout);
                    GLib.MainLoop.New(null, false).RunWithSynchronizationContext();
                    break;
            }
        }

        private static void Throw () => throw new InvalidOperationException(kFailure);

        private static bool ThrowFromTimeout ()
        {
            Throw();
            return GLib.Constants.SOURCE_REMOVE;
        }

        private static bool OnExceptionReceived (UnhandledExceptionReport report)
        {
            if (g_logFileState == eExitHostLogFile.StallsForAMoment)
            {
                new Thread(ReleaseLogFileSoon) { IsBackground = true }.Start();
            }

            return g_end == eExitHostEnd.TimeoutThrows;
        }

        private static void ReleaseLogFileSoon ()
        {
            // An app that isn't waiting for its log has to be gone by then, and one that is waits five times as long
            const int kMillisecondsStuck = 2000;
            Thread.Sleep(kMillisecondsStuck);
            g_logFile.Release();
        }
    }
}
