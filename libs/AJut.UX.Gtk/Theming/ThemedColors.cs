namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut;
    using AJut.UX.Helpers;

    // ===========[ ThemedColors ]===============================================
    // The GTK side of AJut's "sane unthemed, AJut palette when themed" rule. A widget asks for its
    // colors by key each time it draws, and what a key answers depends on what is in effect:
    //  1. With the AJut theme loaded: AJut.UX's palette tables (AJutPalette), the same keys and
    //     values the WinUI3 theme dictionaries carry, for light or dark (IsDark) and in the touch
    //     variant while UsesTouchVariant is on. The colors an app has set (SetThemedColor) take the
    //     place of the palette's, for every key that leads to one of them.
    //  2. With no theme: the key's unthemed default, a light and dark pair in the colors of GTK's own
    //     built in theme, so a control looks like it belongs beside stock ones. See ThemedColorKeys.
    //
    // GTK has no color that changes by itself, the way a Mac's dynamic NSColor does, so a color here
    // is a plain value, looked up as a widget draws and never kept. Every change to what is in
    // effect redraws every window, and each widget then looks its colors up again. GTK's own widgets
    // are moved along with them, through StockWidgetTheme.
    //
    // Use it on the GTK thread, as with any widget.
    public static class ThemedColors
    {
        private static readonly Dictionary<string, LightDarkPair> g_unthemedDefaults = new Dictionary<string, LightDarkPair>();
        private static readonly Dictionary<string, string> g_themedAliases = new Dictionary<string, string>();
        private static readonly Dictionary<string, LightDarkPair> g_themedColors = new Dictionary<string, LightDarkPair>();

        // Each of AJut's palettes with the app's colors in it, made when it is first needed after one of those changes
        private static readonly Dictionary<AJutPalette.Table, AJutPalette.Table> g_palettesWithThemedColors = new Dictionary<AJutPalette.Table, AJutPalette.Table>();

        private static readonly HashSet<string> g_reportedMissingKeys = new HashSet<string>();
        private static bool g_isThemeLoaded;
        private static bool g_usesTouchVariant;
        private static bool? g_chosenIsDark;
        private static bool g_isFollowingGtk;

        // ===========[ Setup/Construction/Teardown ]===========================
        static ThemedColors ()
        {
            ThemedColorKeys.RegisterAll();
        }

        // ===========[ Events ]================================================
        /// <summary>
        /// Raised after <see cref="IsThemeLoaded"/> changes and every window has been asked to redraw. Only needed for colors
        /// kept somewhere rather than looked up while drawing.
        /// </summary>
        public static event EventHandler<EventArgs> ThemeLoadedChanged;

        /// <summary>Raised after <see cref="UsesTouchVariant"/> changes and every window has been asked to redraw</summary>
        public static event EventHandler<EventArgs> UsesTouchVariantChanged;

        /// <summary>Raised after any change to what is in effect, light and dark among them. For a control that has a color somewhere it can't look it up while drawing.</summary>
        internal static event EventHandler<EventArgs> ColorsInEffectChanged;

        // ===========[ Properties ]============================================
        /// <summary>True when the AJut palette is in effect. False means every control shows its unthemed default.</summary>
        public static bool IsThemeLoaded => g_isThemeLoaded;

        /// <summary>
        /// Whether the AJut palette is painted in its touch variant (<see cref="AJutPalette.LightTouch"/> or
        /// <see cref="AJutPalette.DarkTouch"/>), where buttons read as buttons from their fill alone, with no hover to show it
        /// and no borders. Off by default, as on every AJut stack. It only matters while <see cref="IsThemeLoaded"/>.
        /// </summary>
        public static bool UsesTouchVariant
        {
            get => g_usesTouchVariant;
            set
            {
                if (g_usesTouchVariant != value)
                {
                    g_usesTouchVariant = value;
                    ShowChange();
                    UsesTouchVariantChanged?.Invoke(null, EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Whether the UI is dark right now, which picks the palette when themed and the default when not. An
        /// <see cref="AppThemeManager"/> decides it. In an app without one it is whatever GTK is showing its own widgets in,
        /// which follows the desktop.
        /// </summary>
        public static bool IsDark => g_chosenIsDark ?? IsGtkDark();

        /// <summary>Dark or light as the app has chosen, or null to leave it to GTK</summary>
        internal static bool? ChosenIsDark
        {
            get => g_chosenIsDark;
            set
            {
                if (g_chosenIsDark != value)
                {
                    g_chosenIsDark = value;
                    ShowChange();
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Puts the AJut palette in effect, on AJut's controls and GTK's own widgets alike, and redraws every window. Call it once
        /// GTK has started: GTK's own widgets can't take the palette before that.
        /// </summary>
        public static void LoadTheme () => SetThemeLoaded(true);

        /// <summary>Goes back to the unthemed defaults and redraws every window</summary>
        public static void UnloadTheme () => SetThemeLoaded(false);

        /// <summary>
        /// The color a key shows right now. The key is a control key, a stock WinUI3 key the AJut theme overrides
        /// (ButtonBackground and the rest), or an AJut palette key. Ask again on every draw rather than keeping the answer.
        /// </summary>
        public static ColorArgb Get (string key)
        {
            if (!TryGet(key, out ColorArgb color))
            {
                ReportMissing(key, "drawing it clear");
            }

            return color;
        }

        /// <summary>The same color as <see cref="Get"/>, or false for a key that has none right now</summary>
        internal static bool TryGet (string key, out ColorArgb color)
        {
            // 1. Themed: a key can be pointed elsewhere first, and otherwise the tables follow its shared alias themselves
            if (g_isThemeLoaded && FindPalette().TryGetColor(FollowAlias(key), out color))
            {
                return true;
            }

            // 2. Unthemed, and themed for a key the palette has no solid color for
            if (g_unthemedDefaults.TryGetValue(key, out LightDarkPair unthemed))
            {
                color = IsDark ? unthemed.Dark : unthemed.Light;
                return true;
            }

            color = default;
            return false;
        }

        /// <summary>Logs that a key has no color right now, once per key rather than on every draw</summary>
        internal static void ReportMissing (string key, string whatHappens)
        {
            if (g_reportedMissingKeys.Add(key))
            {
                string why = !g_isThemeLoaded && IsInThePalette(key)
                    ? $"'{key}' has no unthemed default, and no theme is loaded"
                    : $"No unthemed default or palette entry for '{key}'";
                Logger.LogError($"[ThemedColors] {why}, {whatHappens}");
            }
        }

        /// <summary>
        /// The stops of the gradient a key shows, top to bottom, when the theme is loaded and the key's palette entry is a
        /// gradient (a few are, such as ToggleStrip's checked backgrounds). False otherwise: draw with <see cref="Get"/>.
        /// </summary>
        public static bool TryGetThemedGradient (string key, out IReadOnlyList<AJutGradientStop> stops)
        {
            if (g_isThemeLoaded
                && FindPalette().TryGetPaint(FollowAlias(key), out AJutThemePaint paint)
                && paint.IsGradient)
            {
                stops = paint.GradientStops;
                return true;
            }

            stops = null;
            return false;
        }

        /// <summary>
        /// Sets a palette key to colors of the app's own while the AJut theme is loaded, for a light UI and a dark one, and shows
        /// them right away. Every AJut control and GTK widget that takes the key follows, through however many other keys: set
        /// AJut_Color_PrimaryHighlight and the accent, a checked button, a switch that is on, and the rest all change. A gradient key
        /// can be set to one color this way too.
        /// </summary>
        /// <remarks>
        /// <para>
        /// AJut's highlight comes in shades, each a key of its own that isn't worked out from the others, so a brand color is set on
        /// all of them: AJut_Color_PrimaryHighlight, and the same name with Bright, Dark, Desat, and Tint after it. Tint is laid over
        /// other colors, so give it a low alpha.
        /// </para>
        /// <para>
        /// It stays until <see cref="RemoveThemedColor"/>, through every theme change, and the touch variant takes it too. With no
        /// theme loaded there is no palette to change: that is <see cref="SetUnthemedDefault"/>'s.
        /// </para>
        /// <para>
        /// A key of the app's own is fine as well. One that nothing knows yet is mentioned in the log, since it can also be a
        /// misspelled one; give a key of your own its unthemed default first. A blank key is logged and changes nothing.
        /// </para>
        /// </remarks>
        public static void SetThemedColor (string key, ColorArgb light, ColorArgb dark)
        {
            if (String.IsNullOrWhiteSpace(key))
            {
                Logger.LogError("[ThemedColors] A themed color needs a key to be set on, and was given none. Nothing changed.");
                return;
            }

            var colors = new LightDarkPair(light, dark);
            if (g_themedColors.TryGetValue(key, out LightDarkPair current))
            {
                if (current == colors)
                {
                    return;
                }
            }
            else if (!g_unthemedDefaults.ContainsKey(key) && !IsInThePalette(key))
            {
                Logger.LogInfo($"[WARNING] [ThemedColors] A color was set on '{key}', which is not a key of AJut's and has no unthemed default. Is it spelled right?");
            }

            g_themedColors[key] = colors;
            OnThemedColorsChanged();
        }

        /// <summary>Gives a key back the color the palette has for it, undoing <see cref="SetThemedColor"/>. Fine to call for a key that was never set.</summary>
        public static void RemoveThemedColor (string key)
        {
            if (key != null && g_themedColors.Remove(key))
            {
                OnThemedColorsChanged();
            }
        }

        /// <summary>
        /// Sets the colors a key shows when no theme is loaded, for a light UI and a dark one. AJut registers a pair for every
        /// key its controls use; call this to restyle a control in unthemed mode, or to add a key of your own.
        /// </summary>
        public static void SetUnthemedDefault (string key, ColorArgb light, ColorArgb dark)
        {
            // A new key that nothing has asked for yet can't be showing anywhere
            var colors = new LightDarkPair(light, dark);
            bool canBeShowing = g_unthemedDefaults.TryGetValue(key, out LightDarkPair current) ? current != colors : g_reportedMissingKeys.Remove(key);
            RegisterUnthemedDefault(key, light, dark);
            if (canBeShowing)
            {
                ShowChange();
            }
        }

        /// <summary>What <see cref="SetUnthemedDefault"/> does, without showing it. For AJut's own keys, which are registered before anything can be.</summary>
        internal static void RegisterUnthemedDefault (string key, ColorArgb light, ColorArgb dark) => g_unthemedDefaults[key] = new LightDarkPair(light, dark);

        /// <summary>
        /// Points a key at a different palette key for themed mode, ahead of the shared aliases AJut.UX's palette tables
        /// already follow. Use it for a key of your own, or to restyle one of AJut's. A color set on the key itself with
        /// <see cref="SetThemedColor"/> comes ahead of this. Pass null to remove an alias.
        /// </summary>
        public static void SetThemedAlias (string key, string paletteKey)
        {
            if (g_themedAliases.GetValueOrDefault(key) == paletteKey)
            {
                return;
            }

            if (paletteKey == null)
            {
                g_themedAliases.Remove(key);
            }
            else
            {
                g_themedAliases[key] = paletteKey;
            }

            if (g_isThemeLoaded)
            {
                ShowChange();
            }
        }

        /// <summary>Redraws every widget in every window. Everything here that changes the colors in effect calls this already.</summary>
        public static void RedrawAllWindows ()
        {
            // Colors can be set up before GTK is started, when there are no windows to redraw
            if (!Gtk.Functions.IsInitialized())
            {
                return;
            }

            Gio.ListModel windows = Gtk.Window.GetToplevels();
            for (uint index = 0; index < windows.GetNItems(); ++index)
            {
                if (windows.GetObject(index) is Gtk.Widget window)
                {
                    RedrawTree(window);
                }
            }
        }

        // ===========[ Helper Methods ]========================================
        private static string FollowAlias (string key) => !g_themedColors.ContainsKey(key) && g_themedAliases.TryGetValue(key, out string alias) ? alias : key;

        // The same keys are in every one of AJut's palettes, so any of them will do to ask
        private static bool IsInThePalette (string key) => AJutPalette.Light.TryGetPaint(FollowAlias(key), out _);

        /// <summary>The palette for the look right now, with the app's own colors in it</summary>
        private static AJutPalette.Table FindPalette ()
        {
            bool isDark = IsDark;
            AJutPalette.Table palette = AJutPalette.For(isDark, g_usesTouchVariant);
            if (g_themedColors.Count == 0)
            {
                return palette;
            }

            if (!g_palettesWithThemedColors.TryGetValue(palette, out AJutPalette.Table withThemedColors))
            {
                withThemedColors = palette.WithColors(g_themedColors.Select(pair => KeyValuePair.Create(pair.Key, isDark ? pair.Value.Dark : pair.Value.Light)));
                g_palettesWithThemedColors.Add(palette, withThemedColors);
            }

            return withThemedColors;
        }

        private static void OnThemedColorsChanged ()
        {
            g_palettesWithThemedColors.Clear();
            if (g_isThemeLoaded)
            {
                ShowChange();
            }
        }

        private static void SetThemeLoaded (bool isLoaded)
        {
            if (g_isThemeLoaded != isLoaded)
            {
                g_isThemeLoaded = isLoaded;
                ShowChange();
                ThemeLoadedChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        private static void ShowChange ()
        {
            // Colors can be set up before GTK is started, when there is no display to style and no window to redraw
            if (Gtk.Functions.IsInitialized())
            {
                StockWidgetTheme.Update();
                AppStylesheet.UpdateAll();
                RedrawAllWindows();
            }

            ColorsInEffectChanged?.Invoke(null, EventArgs.Empty);
        }

        // GTK's own answer, for an app that has not made one. On X11 GTK doesn't know what the desktop has, and stays light.
        private static bool IsGtkDark ()
        {
            if (!Gtk.Functions.IsInitialized())
            {
                return false;
            }

            Gtk.Settings settings = Gtk.Settings.GetDefault();
            if (!g_isFollowingGtk)
            {
                // For the life of the app, as the settings are
                g_isFollowingGtk = true;
                settings.OnNotify += OnGtkSettingChanged;
            }

            return settings.GtkInterfaceColorScheme == Gtk.InterfaceColorScheme.Dark;
        }

        private static void OnGtkSettingChanged (GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            if (g_chosenIsDark == null && e.Pspec.GetName() == "gtk-interface-color-scheme")
            {
                ShowChange();
            }
        }

        // GTK keeps what each widget drew last and reuses it until that widget itself is asked to redraw, so asking the window
        //  alone would leave everything in it as it was
        private static void RedrawTree (Gtk.Widget widget)
        {
            widget.QueueDraw();
            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                RedrawTree(child);
            }
        }

        // ===========[ Subclasses/structs ]====================================
        private readonly record struct LightDarkPair (ColorArgb Light, ColorArgb Dark);
    }
}
