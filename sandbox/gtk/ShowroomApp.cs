namespace AJutShowRoomGtk
{
    using System.Collections.ObjectModel;
    using AJut;
    using AJut.UX;
    using AJut.UX.Theming;

    /// <summary>What the whole showroom shares: its setup, and which theme it is in</summary>
    public static class ShowroomApp
    {
        // ===========[ Properties ]============================================
        /// <summary>Light, dark or follow the desktop</summary>
        public static AppThemeManager ThemeManager { get; private set; }

        /// <summary>
        /// Whether the AJut palette is loaded. Off shows every control unthemed, in GTK's own colors, which is the other half of
        /// what each control page has to look right in.
        /// </summary>
        public static bool UseThemes
        {
            get => ThemedColors.IsThemeLoaded;
            set
            {
                if (value)
                {
                    ThemedColors.LoadTheme();
                }
                else
                {
                    ThemedColors.UnloadTheme();
                }
            }
        }

        /// <summary>What other copies of the showroom were started with, newest first, for the Single Instance page</summary>
        public static ObservableCollection<string> OtherLaunches { get; } = new ObservableCollection<string>();

        // ===========[ Public Interface Methods ]==============================
        /// <summary>App setup: the app data folder (shared with the other showrooms), logging and exception reporting</summary>
        public static void SetUp ()
        {
            ApplicationUtilities.RunOnetimeSetup(new ApplicationSetupConfig("Gtk_ShowRoom")
            {
                SharedProjectName = "AJut.ShowRoom",
                OnExceptionReceived = LogException,
            });
            Logger.LogInfo("Starting up AJut Show Room for GTK");
        }

        /// <summary>Starts out with the AJut theme on, following the desktop</summary>
        public static void StartTheming ()
        {
            UseThemes = true;
            ThemeManager = new AppThemeManager();
        }

        public static void StopTheming ()
        {
            ThemeManager?.Dispose();
            ThemeManager = null;
        }

        // ===========[ Helper Methods ]========================================
        // Setup has already logged it, and the showroom keeps going where the platform lets it, as the others do
        private static bool LogException (UnhandledExceptionReport report) => true;
    }
}
