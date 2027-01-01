namespace AJut.UX.Theming
{
    using System;
    using System.Diagnostics;
    using System.Threading.Tasks;
    using AJut;

    // ===========[ AppThemeManager ]============================================
    // Light, dark or follow the desktop for a GTK app, on AJut.UX's AppThemeResolver (the same
    // resolver every other stack's AppThemeManager wraps). The resolver decides which theme is in
    // effect; this class reads the desktop's, and applies the result through ThemedColors, which
    // redraws AJut's controls and moves GTK's own widgets with them.
    //
    // The desktop's choice comes from its settings portal, org.freedesktop.portal.Settings, which
    // GNOME, KDE, and the rest answer on the session bus, and which announces changes. GTK's own
    // GtkInterfaceColorScheme setting is not used: on X11 GTK never fills it in, and once a theme
    // here is applied through it, it says what the app chose and not what the desktop has. With no
    // portal to ask, the desktop counts as light.
    //
    // The choice is not remembered between runs. An app that wants that saves ThemeConfiguration
    // itself, and passes it back in as the fallback.
    //
    // Make it on the GTK thread, once GTK has started, and keep it for as long as the app runs.
    public sealed class AppThemeManager : IDisposable
    {
        private readonly IOSThemeSource m_osSource;
        private readonly AppThemeResolver m_resolver;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Creates the manager and applies the theme straight away, starting from <paramref name="fallback"/></summary>
        public AppThemeManager (eAppThemeConfiguration fallback = eAppThemeConfiguration.UseSameAsOS)
            : this(new DesktopThemeSource(), fallback)
        {
        }

        internal AppThemeManager (IOSThemeSource osSource, eAppThemeConfiguration fallback)
        {
            m_osSource = osSource;
            m_resolver = new AppThemeResolver(m_osSource, null, fallback);
            m_resolver.ThemeChanged += this.OnThemeChanged;
            m_resolver.ForceThemeChange(m_resolver.ThemeConfiguration);
        }

        public void Dispose ()
        {
            m_resolver.ThemeChanged -= this.OnThemeChanged;
            m_resolver.Dispose();
            (m_osSource as IDisposable)?.Dispose();
        }

        // ===========[ Events ]================================================
        /// <summary>Raised after a new theme has been applied</summary>
        public event EventHandler<EventArgs<eAppTheme>> ThemeChanged;

        private void OnThemeChanged (object sender, EventArgs<eAppTheme> e)
        {
            ThemedColors.ChosenIsDark = m_resolver.CurrentTheme == eAppTheme.Dark;
            this.ThemeChanged?.Invoke(this, e);
        }

        // ===========[ Properties ]============================================
        /// <summary>The resolver underneath, for binding to its INotifyPropertyChanged properties</summary>
        public AppThemeResolver Resolver => m_resolver;

        /// <summary>The user's choice: dark, light, or follow the desktop. Setting it applies the result.</summary>
        public eAppThemeConfiguration ThemeConfiguration
        {
            get => m_resolver.ThemeConfiguration;
            set => m_resolver.ThemeConfiguration = value;
        }

        /// <summary>The theme in effect</summary>
        public eAppTheme CurrentTheme => m_resolver.CurrentTheme;

        /// <summary>
        /// Whether the AJut palette is painted in its touch variant: lifted button surfaces and no button borders, for
        /// touch with no hover. Off by default. This is <see cref="ThemedColors.UsesTouchVariant"/>, which is where GTK
        /// switches the palette (beside <see cref="ThemedColors.IsThemeLoaded"/>, and with no theme manager needed); it is
        /// here too so an app sets it beside its theme choice, as on WPF and WinUI3.
        /// </summary>
        public bool UsesTouchVariant
        {
            get => ThemedColors.UsesTouchVariant;
            set => ThemedColors.UsesTouchVariant = value;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>Light or dark as the desktop's settings portal has it</summary>
        /// <remarks>
        /// The portal's documentation is at https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Settings.html.
        /// Its older Read is called rather than ReadOne, which desktops from before 2023 don't have. The two differ only in how
        /// many variants the answer is wrapped in.
        /// </remarks>
        private sealed class DesktopThemeSource : IOSThemeSource, IDisposable
        {
            private const string kPortalName = "org.freedesktop.portal.Desktop";
            private const string kPortalPath = "/org/freedesktop/portal/desktop";
            private const string kSettingsInterface = "org.freedesktop.portal.Settings";
            private const string kAppearanceNamespace = "org.freedesktop.appearance";
            private const string kColorSchemeKey = "color-scheme";

            private Gio.DBusProxy m_portal;
            private eAppTheme m_theme = eAppTheme.Light;

            public DesktopThemeSource ()
            {
                // Long enough for a portal that is running to answer. One the desktop has yet to start can take far longer, which
                //  an app's first window should not have to wait for, so that answer is picked up when it comes.
                const int kLongestStartUpWaitInMilliseconds = 500;

                try
                {
                    // Gio.DBusConnection has SignalSubscribe for this, but GirCore 0.8.1 can't bring its callback into C# and ends the
                    //  process when one arrives. The proxy's signal carries the same thing, and works.
                    m_portal = Gio.DBusProxy.NewForBusSync(
                        Gio.BusType.Session,
                        Gio.DBusProxyFlags.DoNotLoadProperties | Gio.DBusProxyFlags.DoNotAutoStartAtConstruction,
                        null,
                        kPortalName,
                        kPortalPath,
                        kSettingsInterface,
                        null
                    );
                    m_portal.OnGSignal += this.Portal_OnSignal;
                }
                catch (GLib.GException exc)
                {
                    Logger.LogInfo($"[WARNING] No session bus to ask for the desktop's color scheme, using light: {exc.Message}");
                    return;
                }

                Stopwatch waited = Stopwatch.StartNew();
                try
                {
                    using GLib.Variant question = BuildQuestion();
                    using GLib.Variant answer = m_portal.CallSync("Read", question, Gio.DBusCallFlags.None, kLongestStartUpWaitInMilliseconds, null);
                    m_theme = ReadTheme(answer.GetChildValue(0));
                }
                catch (GLib.GException) when (waited.ElapsedMilliseconds >= kLongestStartUpWaitInMilliseconds)
                {
                    // Told apart by the time it took, since GirCore gives an error's text, which is translated, and not its code
                    _ = this.ReadWhenPortalStartsAsync();
                }
                catch (GLib.GException exc)
                {
                    Logger.LogInfo($"[WARNING] The desktop has no settings portal to give its color scheme, using light: {exc.Message}");
                }
            }

            public void Dispose ()
            {
                if (m_portal != null)
                {
                    m_portal.OnGSignal -= this.Portal_OnSignal;
                    m_portal.Dispose();
                    m_portal = null;
                }
            }

            public event EventHandler OSThemeChanged;

            public eAppTheme GetOSTheme () => m_theme;

            private void Portal_OnSignal (Gio.DBusProxy sender, Gio.DBusProxy.GSignalSignalArgs e)
            {
                if (e.SignalName != "SettingChanged")
                {
                    return;
                }

                // (namespace, key, value), for every setting the portal has
                if (e.Parameters.GetChildValue(0).GetString(out _) == kAppearanceNamespace
                    && e.Parameters.GetChildValue(1).GetString(out _) == kColorSchemeKey)
                {
                    this.SetTheme(ReadTheme(e.Parameters.GetChildValue(2)));
                }
            }

            private async Task ReadWhenPortalStartsAsync ()
            {
                try
                {
                    using GLib.Variant question = BuildQuestion();
                    using GLib.Variant answer = await m_portal.GetConnection().CallAsync(kPortalName, kPortalPath, kSettingsInterface, "Read", question);
                    if (m_portal != null)
                    {
                        this.SetTheme(ReadTheme(answer.GetChildValue(0)));
                    }
                }
                catch (GLib.GException exc)
                {
                    Logger.LogInfo($"[WARNING] The desktop's settings portal never gave its color scheme, using light: {exc.Message}");
                }
            }

            private void SetTheme (eAppTheme theme)
            {
                if (m_theme != theme)
                {
                    m_theme = theme;
                    this.OSThemeChanged?.Invoke(this, EventArgs.Empty);
                }
            }

            private static GLib.Variant BuildQuestion () => GLib.Variant.NewTuple(new[]
            {
                GLib.Variant.NewString(kAppearanceNamespace),
                GLib.Variant.NewString(kColorSchemeKey),
            });

            // 0 is no preference, 1 dark, 2 light
            private static eAppTheme ReadTheme (GLib.Variant value)
            {
                const uint kPrefersDark = 1;

                while (value.GetTypeString() == "v")
                {
                    value = value.GetVariant();
                }

                return value.GetTypeString() == "u" && value.GetUint32() == kPrefersDark ? eAppTheme.Dark : eAppTheme.Light;
            }
        }
    }
}
