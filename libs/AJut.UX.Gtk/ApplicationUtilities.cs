namespace AJut.UX
{
    using System;
    using System.IO;
    using System.Threading;
    using AJut.IO;
    using AJut.Security;

    // CrashLogging: this library is let into AJut.UX's internals for something else, so it can see the copy there as well as the one
    //  it compiles for itself, and the compiler says that it picked its own. That is the right one: see AssemblyAttributes.cs there.
#pragma warning disable CS0436

    // ===========[ ApplicationUtilities ]=======================================
    // Standard setup for a GTK app, taking the same ApplicationSetupConfig every other stack's setup
    // takes: the app data root (AppStorage), crypto obfuscation's seed, logging, unhandled exception
    // reporting, and the synchronization context BindingSet needs. Call it on the GTK thread, once
    // GTK has started: first thing in the application's OnActivate or OnStartup is a good place.
    //
    // The app data root is the one the XDG base directory specification gives: $XDG_DATA_HOME/<app
    // name>, which is ~/.local/share/<app name> unless the user moved it. The app name is the
    // config's SharedProjectName when it has one, otherwise its ProjectName. It is not the
    // Gtk.Application's id, since setup can run before there is an application, and the folder can't
    // depend on when setup was called. A config's StorageRootOverride is the root exactly as given,
    // the same as on every stack. Its ApplicationStorageRoot and StorageRootIsolation are Windows
    // special folder settings, and are not used here, as on AppKit and Android.
    //
    // Repeat timing is left on AJut.UX's own default (see RepeatClickSchedule): GTK has no setting
    // for how fast a held button repeats.
    public static class ApplicationUtilities
    {
        private static bool g_isSetup;
        private static bool g_blockReentrancy;
        private static WeakReference<Exception> g_reportedFromCallback;

        // ===========[ Properties ]============================================
        /// <summary>The project name setup was run with</summary>
        public static string ProjectName { get; private set; }

        /// <summary>The shared project name setup was run with, or null</summary>
        public static string SharedProjectName { get; private set; }

        /// <summary>The folder this app may write to, kept in <see cref="AppStorage.AppDataRoot"/> and set by setup</summary>
        public static string AppDataRoot => AppStorage.AppDataRoot;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Sets up the app: the <see cref="AppDataRoot"/>, crypto obfuscation's seed, logging (when the config asks for it),
        /// and unhandled exception reporting (when the config gives a processor). Runs once; later calls do nothing.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Crypto obfuscation is seeded during this call, per <see cref="ApplicationSetupConfig.CryptoSeedSource"/>. To seed
        /// with something else entirely, call <see cref="CryptoObfuscation.SeedDefaults"/> yourself once setup has run; the
        /// last call wins.
        /// </para>
        /// <para>
        /// An exception out of a GTK signal handler, a click or a text change, ends the app unless the config has a
        /// processor and the processor answers that it was handled. One out of a GLib timeout or idle callback, or off the
        /// GTK thread, ends the app whatever the processor answers.
        /// </para>
        /// </remarks>
        public static void RunOnetimeSetup (ApplicationSetupConfig config)
        {
            if (g_isSetup)
            {
                return;
            }

            ProjectName = config.ProjectName;
            SharedProjectName = config.SharedProjectName;
            EnsureSynchronizationContext();
            FinalizerGate.EnsureStarted();

            AppStorage.SetAppDataRoot(DetermineAppDataRoot(config, Environment.GetEnvironmentVariable("XDG_DATA_HOME")));
            CryptoObfuscation.SeedDefaults(config.DetermineCryptoSeed());

            // These subscriptions are deliberately for the life of the app: they exist to outlive everything else, so an
            // unhandled exception can still log. The g_isSetup guard keeps them from ever being added twice.
            if (config.OnExceptionReceived != null)
            {
                AppDomain.CurrentDomain.UnhandledException += _OnUnhandledException;
                GLib.UnhandledException.SetHandler(_OnExceptionFromCallback);
            }

            if (config.SetupLogging)
            {
                string logsDir = AppStorage.DetermineLogsDirectory(AppDataRoot, ProjectName, SharedProjectName, config.StorageRootIsolation);
                Directory.CreateDirectory(logsDir);
                Logger.CreateAndStartWritingToLogFileIn(logsDir);
                if (config.AgeMaxInDaysToKeepLogs != -1)
                {
                    AppStorage.PurgeLogsOlderThan(TimeSpan.FromDays(config.AgeMaxInDaysToKeepLogs), logsDir);
                }
            }

            g_isSetup = true;

            void _OnUnhandledException (object sender, UnhandledExceptionEventArgs e)
            {
                CrashLogging.Begin();

                // The same exception can be here on its way out after _OnExceptionFromCallback reported it. Then the flush is all that is
                //  left to do: the app looked like it would carry on, so there hasn't been one.
                bool isAlreadyReported = (g_reportedFromCallback != null)
                    && g_reportedFromCallback.TryGetTarget(out Exception reported)
                    && ReferenceEquals(reported, e.ExceptionObject);
                if (!isAlreadyReported
                    && _Report(new UnhandledExceptionReport(e.ExceptionObject, e.IsTerminating))
                    && e.IsTerminating)
                {
                    Logger.LogError("Tried to handle unhandled exception - but termination is moving ahead.");
                }

                CrashLogging.End(e.IsTerminating ? CrashLogging.eOutcome.Ends : CrashLogging.eOutcome.Survived);
            }

            // An exception can't unwind through GTK's own frames, so GirCore catches one that leaves a callback and hands it here.
            //  Left alone it prints the exception and exits. What happens after this returns depends on the callback. From a
            //  signal handler the app carries on, which is what makes the processor's answer count. A timeout or an idle
            //  callback has an answer to give back to GLib and none to give, so there GirCore throws it again and the runtime
            //  ends the process, by way of _OnUnhandledException above.
            void _OnExceptionFromCallback (Exception exception)
            {
                const int kExitCodeForUnhandledException = 1;

                g_reportedFromCallback = new WeakReference<Exception>(exception);
                CrashLogging.Begin();
                bool isHandled = _Report(new UnhandledExceptionReport(exception, null));
                CrashLogging.End(isHandled ? CrashLogging.eOutcome.Survived : CrashLogging.eOutcome.Ends);
                if (!isHandled)
                {
                    Environment.Exit(kExitCodeForUnhandledException);
                }
            }

            bool _Report (UnhandledExceptionReport report)
            {
                if (g_blockReentrancy)
                {
                    return false;
                }

                g_blockReentrancy = true;
                try
                {
                    Logger.LogError($"Unhandled exception received: {report.ExceptionObject}");
                    return config.OnExceptionReceived(report);
                }
                catch
                {
                    // Reporting an exception must never be the thing that throws
                    return false;
                }
                finally
                {
                    g_blockReentrancy = false;
                }
            }
        }

        /// <summary>Builds a path under this app's <see cref="AppDataRoot"/> (set by <see cref="RunOnetimeSetup"/>)</summary>
        public static string BuildAppDataProjectPath (params string[] pathParts) => AppStorage.BuildAppDataPath(pathParts);

        /// <summary>Deletes every log older than <paramref name="age"/> (by last write time), when logging has started</summary>
        public static void PurgeAllLogsOlderThan (TimeSpan age)
        {
            string logsDir = Path.GetDirectoryName(Logger.LogFilePath);
            if (logsDir != null)
            {
                AppStorage.PurgeLogsOlderThan(age, logsDir);
            }
        }

        // ===========[ Helper Methods ]========================================
        // The config's override exactly as given, otherwise the user's data folder with the app's name appended. The
        // folder is made either way.
        internal static string DetermineAppDataRoot (ApplicationSetupConfig config, string xdgDataHome)
        {
            if (config.StorageRootOverride != null)
            {
                Directory.CreateDirectory(config.StorageRootOverride);
                return config.StorageRootOverride;
            }

            // The specification says to ignore a relative path here
            string dataFolder = Path.IsPathRooted(xdgDataHome)
                ? xdgDataHome
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");

            string root = Path.Combine(dataFolder, PathHelpers.SanitizeFileName(config.SharedProjectName ?? config.ProjectName));
            Directory.CreateDirectory(root);
            return root;
        }

        // BindingSet refuses to start without a synchronization context, since it brings changes made on other threads back
        //  with one. GirCore installs its own when an application or a main loop is run through RunWithSynchronizationContext.
        //  An app that calls plain Run, or builds its first window before running, has none, and gets the same one here.
        private static void EnsureSynchronizationContext ()
        {
            if (SynchronizationContext.Current == null)
            {
                SynchronizationContext.SetSynchronizationContext(new GLib.Internal.MainLoopSynchronizationContext());
            }
        }
    }
}
