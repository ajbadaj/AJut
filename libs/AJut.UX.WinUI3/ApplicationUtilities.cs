namespace AJut.UX
{
    using AJut.Security;
    using Microsoft.UI.Xaml;
    using System;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;

    public static class ApplicationUtilities
    {
        // What WinUI3 setup roots app data in when a config does not say: local, never roaming, the same as WPF
        private const Environment.SpecialFolder kDefaultStorageRoot = Environment.SpecialFolder.LocalApplicationData;

        private static bool g_isSetup = false;
        private static bool g_blockReentrancy = false;
        public static string g_sharedProjectName = null;
        public static string ProjectName { get; private set; }
        /// <summary>The folder this app may write to, kept in <see cref="AppStorage.AppDataRoot"/> and set by setup</summary>
        public static string AppDataRoot => AppStorage.AppDataRoot;

        /// <summary>
        /// Sets up your application with standard project setup mechanisms including optionally logging, exception processing, and configuration of the <see cref="AppDataRoot"/>
        /// </summary>
        /// <param name="application">The application being setup</param>
        /// <param name="config">The setup config, which is the same type the WPF surface takes</param>
        /// <remarks>
        /// Crypto obfuscation is seeded during this call, per <see cref="ApplicationSetupConfig.CryptoSeedSource"/>. To seed
        /// with something else entirely, call <see cref="AJut.Security.CryptoObfuscation.SeedDefaults"/> yourself once setup
        /// has run - the last call wins.
        /// </remarks>
        public static void RunOnetimeSetup(Application application, ApplicationSetupConfig config)
        {
            if (g_isSetup)
            {
                return;
            }

            g_sharedProjectName = config.SharedProjectName;
            ProjectName = config.ProjectName;

            AppStorage.SetAppDataRoot(DetermineAppDataRoot(config));
            CryptoObfuscation.SeedDefaults(config.DetermineCryptoSeed());

            TypeXT.RegisterSpecialDouble<GridLength>(gl => gl.Value);
            GridLengthJsonConverter.Register();
            SetPlatformDefaults();

            // Static-event subs below are intentionally app-lifetime. The g_isSetup guard
            // prevents re-entry, and these handlers exist precisely to outlive everything
            // else so an unhandled exception can still log. No -= path is
            // appropriate here - if you find yourself wanting one, add a real shutdown
            // method instead of unhooking these piecemeal.
            if (config.OnExceptionReceived != null)
            {
                AppDomain.CurrentDomain.UnhandledException += _OnHandleException;
                application.UnhandledException += _AppOnUnhandledException;

                // Keeps any native crash filter the host set up before this, and runs it first on a crash - see Setup for why
                NativeCrashHandler.Setup();
            }


            if (config.SetupLogging)
            {
                string logsDir = DetermineLogsDirectory(AppDataRoot, ProjectName, g_sharedProjectName, config.StorageRootIsolation);
                Directory.CreateDirectory(logsDir);
                Logger.CreateAndStartWritingToLogFileIn(logsDir);
                if (config.AgeMaxInDaysToKeepLogs != -1)
                {
                    PurgeAllLogsOlderThan(TimeSpan.FromDays(config.AgeMaxInDaysToKeepLogs), logsDir);
                }
            }

            g_isSetup = true;

            void _OnHandleException (object sender, System.UnhandledExceptionEventArgs e)
            {
                if (g_blockReentrancy)
                {
                    return;
                }

                g_blockReentrancy = true;
                CrashLogging.Begin();
                try
                {
                    Logger.LogError($"Unhandled exception received: {e.ExceptionObject}");
                    if (config.OnExceptionReceived(new UnhandledExceptionReport(e.ExceptionObject, e.IsTerminating)))
                    {
                        if (e.IsTerminating)
                        {
                            Logger.LogError("Tried to handle unhandled exception - but termination is moving ahead.");
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    g_blockReentrancy = false;
                }

                CrashLogging.End(e.IsTerminating ? CrashLogging.eOutcome.Ends : CrashLogging.eOutcome.Survived);
            }
            void _AppOnUnhandledException (object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
            {
                if (g_blockReentrancy)
                {
                    return;
                }

                g_blockReentrancy = true;
                CrashLogging.Begin();
                try
                {
                    Logger.LogError($"Unhandled exception received: {e.Exception}");
                    if (config.OnExceptionReceived(new UnhandledExceptionReport(e.Exception, null)))
                    {
                        e.Handled = true;
                    }
                }
                catch
                {
                }
                finally
                {
                    g_blockReentrancy = false;
                }

                CrashLogging.End(e.Handled ? CrashLogging.eOutcome.Survived : CrashLogging.eOutcome.MightEnd);
            }
        }

        /// <summary>
        /// Manually purge all logs that are outside of the given time span (evaluated by last write time)
        /// </summary>
        public static void PurgeAllLogsOlderThan(TimeSpan age)
        {
            // Nothing to purge if the logger never started
            string logsDir = Path.GetDirectoryName(Logger.LogFilePath);
            if (logsDir != null)
            {
                PurgeAllLogsOlderThan(age, logsDir);
            }
        }

        /// <summary>
        /// Sets the shared defaults AJut's controls follow to WinUI3's own: an AJutRepeatButton with no Delay or Interval of
        /// its own repeats on the stock RepeatButton's timing, 250 ms then every 250 ms (the Windows App SDK documents both
        /// defaults as 250). Called from <see cref="RunOnetimeSetup"/>; an app that wants its own timing calls
        /// <see cref="AJut.UX.Controls.RepeatClickSchedule.SetDefaults"/> after that.
        /// </summary>
        internal static void SetPlatformDefaults ()
        {
            const int kStockRepeatButtonDelayMilliseconds = 250;
            const int kStockRepeatButtonIntervalMilliseconds = 250;
            AJut.UX.Controls.RepeatClickSchedule.SetDefaults(
                TimeSpan.FromMilliseconds(kStockRepeatButtonDelayMilliseconds),
                TimeSpan.FromMilliseconds(kStockRepeatButtonIntervalMilliseconds)
            );
        }

        /// <summary>
        /// Builds a string path for something relative to this application's app data root folder (assumes it was setup via the <see cref="RunOnetimeSetup"/> function).
        /// </summary>
        public static string BuildAppDataProjectPath(params string[] pathParts)
        {
            return Path.Combine(ApplicationUtilities.AppDataRoot, Path.Combine(pathParts));
        }

        /// <summary>
        /// Works out what the <see cref="AppDataRoot"/> should be from the setup config, ensuring the folder exists either way.
        /// </summary>
        /// <remarks>
        /// Split out of <see cref="RunOnetimeSetup(Application, ApplicationSetupConfig)"/> so the precedence and the verbatim handling can be tested without standing up an <see cref="Application"/>.
        /// </remarks>
        internal static string DetermineAppDataRoot(ApplicationSetupConfig config)
            => AppStorage.DetermineSpecialFolderRoot(config, kDefaultStorageRoot);

        /// <summary>
        /// Works out where logs go under the app data root: a folder per project whenever that root is shared, straight
        /// into Logs otherwise.
        /// </summary>
        internal static string DetermineLogsDirectory(string appDataRoot, string projectName, string sharedProjectName, eStorageRootIsolation storageRootIsolation)
            => AppStorage.DetermineLogsDirectory(appDataRoot, projectName, sharedProjectName, storageRootIsolation);

        private static void PurgeAllLogsOlderThan(TimeSpan age, string logsDir)
            => AppStorage.PurgeLogsOlderThan(age, logsDir);

        private static class NativeCrashHandler
        {
            private const uint EXCEPTION_ACCESS_VIOLATION = 0xC0000005;
            private const uint EXCEPTION_STACK_OVERFLOW = 0xC00000FD;
            private const int EXCEPTION_CONTINUE_SEARCH = 0;
            private const int EXCEPTION_CONTINUE_EXECUTION = -1;

            [StructLayout(LayoutKind.Sequential)]
            private struct EXCEPTION_RECORD
            {
                public uint ExceptionCode;
                public uint ExceptionFlags;
                public IntPtr ExceptionRecordPtr;
                public IntPtr ExceptionAddress;
                public uint NumberParameters;
                // ExceptionInformation is variable length, we'll read first two manually
                public IntPtr ExceptionInformation0; // 0 = read, 1 = write, 8 = DEP
                public IntPtr ExceptionInformation1; // The address that was accessed
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct EXCEPTION_POINTERS
            {
                public IntPtr ExceptionRecord;
                public IntPtr ContextRecord;
            }

            [DllImport("kernel32.dll")]
            private static extern IntPtr SetUnhandledExceptionFilter(IntPtr lpTopLevelExceptionFilter);

            private delegate int UnhandledExceptionFilterDelegate(IntPtr exceptionPointersPtr);
            private static UnhandledExceptionFilterDelegate g_handler;
            private static IntPtr g_previousFilter;

            public static void Setup()
            {
                g_handler = OnNativeException;

                // A process only gets one of these filters - setting one replaces whatever was there, and hands back what it
                //  replaced. So a filter the host set up before this (a crash reporter writing a dump, say) only ever runs if
                //  this one calls it, and it gets called FIRST: after a native crash the heap may be corrupt, and the host's
                //  filter should get its chance before this does anything that allocates. Anything that sets a filter AFTER
                //  this replaces it, and has to chain to it the same way or this never runs.
                g_previousFilter = SetUnhandledExceptionFilter(Marshal.GetFunctionPointerForDelegate(g_handler));
            }

            private static int OnNativeException(IntPtr exceptionPointersPtr)
            {
                int result = g_previousFilter == IntPtr.Zero ? EXCEPTION_CONTINUE_SEARCH : CallFilter(g_previousFilter, exceptionPointersPtr);
                if (result == EXCEPTION_CONTINUE_EXECUTION)
                {
                    // The earlier filter dealt with it and the app carries on, so there is no crash to report
                    return result;
                }

                CrashLogging.Begin();
                try
                {
                    var message = DecodeExceptionInfo(exceptionPointersPtr);
                    Logger.LogError($"The app will crash due to an unhandled (and likely unhandle-able) lower level crash. Partially decoded crash details:\n{message}");
                }
                catch (Exception ex)
                {
                    Logger.LogError($"Native crash (failed to decode: {ex.Message})");
                }

                CrashLogging.End(CrashLogging.eOutcome.Ends);
                return result;
            }

            /// <summary>
            /// Calls a filter through its raw function pointer. Wrapping the pointer in a delegate breaks when the filter was
            /// itself made from a managed delegate, as a C# host's would be: the runtime hands back that original delegate, its
            /// type isn't ours, and the cast throws. The raw call works whatever made the filter, and allocates nothing.
            /// </summary>
            private static unsafe int CallFilter(IntPtr filter, IntPtr exceptionPointersPtr)
                => ((delegate* unmanaged[Stdcall]<IntPtr, int>)filter)(exceptionPointersPtr);

            private static string DecodeExceptionInfo(IntPtr exceptionPointersPtr)
            {
                if (exceptionPointersPtr == IntPtr.Zero)
                {
                    return "Native crash (null exception pointers)";
                }

                var pointers = Marshal.PtrToStructure<EXCEPTION_POINTERS>(exceptionPointersPtr);
                if (pointers.ExceptionRecord == IntPtr.Zero)
                {
                    return "Native crash (null exception record)";
                }

                var record = Marshal.PtrToStructure<EXCEPTION_RECORD>(pointers.ExceptionRecord);

                string exceptionType = record.ExceptionCode switch
                {
                    EXCEPTION_ACCESS_VIOLATION => "ACCESS_VIOLATION",
                    EXCEPTION_STACK_OVERFLOW => "STACK_OVERFLOW",
                    _ => $"0x{record.ExceptionCode:X8}"
                };

                string accessDetails = "";
                if (record.ExceptionCode == EXCEPTION_ACCESS_VIOLATION && record.NumberParameters >= 2)
                {
                    string accessType = record.ExceptionInformation0.ToInt64() switch
                    {
                        0 => "reading from",
                        1 => "writing to",
                        8 => "DEP violation at",
                        _ => "accessing"
                    };
                    accessDetails = $" ({accessType} address 0x{record.ExceptionInformation1:X})";
                }

                return $"Native crash: {exceptionType}{accessDetails} at 0x{record.ExceptionAddress:X}";
            }
        }
    }
}
