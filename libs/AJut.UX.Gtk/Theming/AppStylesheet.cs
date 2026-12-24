namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using AJut;
    using AJut.UX.Helpers;

    // ===========[ AppStylesheet ]==============================================
    // An app's own GTK style rules, with the palette's colors in them by name. Some of what GTK
    // draws can only be styled this way: a label's text color, for one, has no call that sets it.
    //
    //     AppStylesheet.Add("""
    //         label.warning { color: var(--ajut-AJut_Brush_PrimaryHighlight); }
    //         """);
    //     label.AddCssClass("warning");
    //
    // A color is var(--ajut-SomeKey), with any key ThemedColors.Get answers: AJut's own, a stock
    // WinUI3 one, or the app's. It follows every theme change, light and dark, and a color set with
    // ThemedColors.SetThemedColor. The rules hold for every window, themed and unthemed alike.
    //
    // Good to know:
    //  * They win over AJut's rules and the desktop theme's, however specific those are. Only what
    //    users put in their own gtk.css comes after. Between two of an app's sheets that say
    //    different things, the later one wins where they are equally specific.
    //  * GTK's theme paints most surfaces as background-image, over the background color, so say
    //    "background-image: none" beside a background-color, or set both with "background".
    //  * A key that is a gradient is one here too. Write "background: var(--ajut-SomeKey)", which
    //    takes either: with no theme loaded the same key is one color.
    //  * A key can only be named here if it is letters, digits, "_" and "-".
    //
    // What goes wrong is logged and never thrown. GTK skips a rule it can't read and keeps the
    // rest, and Errors has what it said. A key with no color right now leaves out what takes it, as
    // if it hadn't been written, unless it is given something to fall back on:
    // var(--ajut-SomeKey, gray). Most of AJut's palette keys have no color with no theme loaded, so
    // give those an unthemed default (ThemedColors.SetUnthemedDefault) in an app that can be
    // unthemed.
    //
    // Use it on the GTK thread, once GTK has started, as with any widget.
    public sealed class AppStylesheet : IDisposable
    {
        // Over all of AJut's own, which are at 600 and 601, and under a user's gtk.css (GTK_STYLE_PROVIDER_PRIORITY_USER, 800)
        private const uint kPriorityOverAJutsRules = 700;

        private static readonly List<AppStylesheet> g_sheets = new List<AppStylesheet>();

        // The colors all of the sheets name, in one of their own. A theme change only loads this again, and never the app's rules.
        private static Gtk.CssProvider g_colorsProvider;
        private static string g_loadedColors = String.Empty;

        private readonly List<string> m_errors = new List<string>();
        private Gtk.CssProvider m_provider;
        private string m_rules;
        private IReadOnlyCollection<string> m_colorKeys;
        private bool m_isDisposed;

        // ===========[ Setup/Construction/Teardown ]===========================
        private AppStylesheet (string rules)
        {
            this.TakeRules(rules);
        }

        /// <summary>
        /// Puts rules in effect in every window, now and later. They stay for as long as the app runs, whether or not what this
        /// returns is kept. Keep it to change them, or to dispose it and take them away again.
        /// </summary>
        /// <param name="rules">GTK CSS, with palette colors as <c>var(--ajut-SomeKey)</c></param>
        public static AppStylesheet Add (string rules)
        {
            var sheet = new AppStylesheet(rules);
            g_sheets.Add(sheet);
            if (Gtk.Functions.IsInitialized())
            {
                UpdateAll();
            }
            else
            {
                Logger.LogError("[AppStylesheet] Rules were added before GTK started, and wait for the first theme change after it has. Add them in the application's OnActivate.");
            }

            return sheet;
        }

        /// <summary>Takes the rules away, and every widget goes back to how it looked without them</summary>
        public void Dispose ()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            g_sheets.Remove(this);
            if (m_provider != null)
            {
                Gtk.StyleContext.RemoveProviderForDisplay(Gdk.Display.GetDefault(), m_provider);
                m_provider.OnParsingError -= OnParsingError;
                m_provider = null;
                UpdateColors();
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>The rules. Setting them puts the new ones in place of the old. Null is no rules.</summary>
        public string Rules
        {
            get => m_rules;
            set
            {
                if (m_isDisposed)
                {
                    Logger.LogError("[AppStylesheet] Rules were set on a stylesheet that has been taken away, and have no effect. Add a new one.");
                    return;
                }

                if (m_rules == (value ?? String.Empty))
                {
                    return;
                }

                this.TakeRules(value);
                if (m_provider != null)
                {
                    // The colors first, so the new rules never show without them
                    UpdateColors();
                    this.LoadRules();
                }
            }
        }

        /// <summary>What GTK couldn't read in <see cref="Rules"/>, and skipped, in its own words with the line it is on. Empty when it read them all.</summary>
        public IReadOnlyList<string> Errors => m_errors;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Puts the colors the sheets name in step with what <see cref="ThemedColors"/> has in effect right now</summary>
        internal static void UpdateAll ()
        {
            UpdateColors();
            foreach (AppStylesheet sheet in g_sheets)
            {
                sheet.EnsureInPlace();
            }
        }

        // ===========[ Helper Methods ]========================================
        private void TakeRules (string rules)
        {
            m_rules = rules ?? String.Empty;
            m_colorKeys = StockWidgetTheme.FindKeys(m_rules);
        }

        private void EnsureInPlace ()
        {
            Gdk.Display display = Gdk.Display.GetDefault();
            if (m_provider != null || display == null)
            {
                return;
            }

            m_provider = Gtk.CssProvider.New();
            m_provider.OnParsingError += OnParsingError;
            this.LoadRules();
            Gtk.StyleContext.AddProviderForDisplay(display, m_provider, kPriorityOverAJutsRules);
        }

        // GTK says what it can't read while this runs, through OnParsingError
        private void LoadRules ()
        {
            m_errors.Clear();
            m_provider.LoadFromString(m_rules);
        }

        private static void UpdateColors ()
        {
            Gdk.Display display = Gdk.Display.GetDefault();
            if (display == null)
            {
                return;
            }

            string colors = BuildColors();
            if (colors == g_loadedColors)
            {
                return;
            }

            if (g_colorsProvider == null)
            {
                g_colorsProvider = Gtk.CssProvider.New();
                Gtk.StyleContext.AddProviderForDisplay(display, g_colorsProvider, StockWidgetTheme.kPriorityOverTheTheme);
            }

            // Every widget there is restyles itself when this is loaded
            g_loadedColors = colors;
            g_colorsProvider.LoadFromString(colors);
        }

        private static string BuildColors ()
        {
            var css = new StringBuilder();
            css.AppendLine(":root {");
            foreach (string key in g_sheets.SelectMany(sheet => sheet.m_colorKeys).Distinct())
            {
                if (ThemedColors.TryGetThemedGradient(key, out IReadOnlyList<AJutGradientStop> stops))
                {
                    StockWidgetTheme.AppendVariable(css, key, StockWidgetTheme.ToCss(stops));
                }
                else if (ThemedColors.TryGet(key, out ColorArgb color))
                {
                    StockWidgetTheme.AppendVariable(css, key, StockWidgetTheme.ToCss(color));
                }
                else
                {
                    // Left undeclared, which GTK takes as the rule not having said anything. Declared clear, text would be invisible.
                    ThemedColors.ReportMissing(key, "so the app's style rules go without it");
                }
            }

            return css.AppendLine("}").ToString();
        }

        private static void OnParsingError (Gtk.CssProvider sender, Gtk.CssProvider.ParsingErrorSignalArgs e)
        {
            AppStylesheet sheet = g_sheets.Find(candidate => candidate.m_provider == sender);
            if (sheet == null)
            {
                return;
            }

            int line = (int)e.Section.GetStartLocation().Lines;
            string[] lines = sheet.m_rules.Split('\n');
            string text = line < lines.Length ? lines[line].Trim() : String.Empty;
            string error = $"{e.Error.Message}, on line {line + 1}: {text}";
            sheet.m_errors.Add(error);
            Logger.LogError($"[AppStylesheet] GTK can't read this in the app's style rules, and skipped it. {error}");
        }
    }
}
