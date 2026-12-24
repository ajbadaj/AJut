namespace AJut.UX.Tests
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Text.RegularExpressions;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>An app's own style rules: the palette colors in them, what they win over, taking them away, and what is wrong with them</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AppStylesheetTests
    {
        private const string kHighlight = "AJut_Color_PrimaryHighlight";
        private const string kGradientKey = "AJut_Brush_PopOutControlBackground";

        // No rule of AJut's own names this one
        private const string kKeyOnlyTheAppNames = "AJut_Brush_SecondaryHighlight";

        private static readonly ColorArgb kPlain = new ColorArgb(0xFF, 1, 2, 3);
        private static readonly ColorArgb kLight = new ColorArgb(0xFF, 200, 100, 50);
        private static readonly ColorArgb kDark = new ColorArgb(0xFF, 100, 200, 150);

        private ErrorLog m_errors;
        private TestWindow m_window;
        private Gtk.Label m_label;

        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                ThemedColors.ChosenIsDark = false;
                m_label = Gtk.Label.New("Words");
                m_label.AddCssClass("app-word");
                m_window = new TestWindow(m_label);
            });
        }

        [TestCleanup]
        public void Teardown () => GtkTestThread.Run(() =>
        {
            m_window.Dispose();
            ThemedColors.RemoveThemedColor(kHighlight);
            ThemedColors.RemoveThemedColor(kKeyOnlyTheAppNames);
            ThemedColors.UnloadTheme();
            ThemedColors.ChosenIsDark = null;
        });

        [TestMethod]
        public void PaletteColor_ByName_FollowsTheThemeAndTheAppsOwnColors ()
        {
            GtkTestThread.Run(() =>
            {
                ThemedColors.LoadTheme();
                using AppStylesheet sheet = AppStylesheet.Add($".app-word {{ color: var(--ajut-{kKeyOnlyTheAppNames}); }}");
                Assert.AreEqual(_FromThePalette(AJutPalette.Light), ReadColor(m_label));

                ThemedColors.ChosenIsDark = true;
                Assert.AreEqual(_FromThePalette(AJutPalette.Dark), ReadColor(m_label));
                ThemedColors.SetThemedColor(kKeyOnlyTheAppNames, kLight, kDark);
                Assert.AreEqual(kDark, ReadColor(m_label));
                ThemedColors.ChosenIsDark = false;
                Assert.AreEqual(kLight, ReadColor(m_label));
                ThemedColors.RemoveThemedColor(kKeyOnlyTheAppNames);
                Assert.AreEqual(_FromThePalette(AJutPalette.Light), ReadColor(m_label));
            });
            m_errors.AssertIsClean();

            ColorArgb _FromThePalette (AJutPalette.Table palette)
            {
                Assert.IsTrue(palette.TryGetColor(kKeyOnlyTheAppNames, out ColorArgb color));
                return color;
            }
        }

        [TestMethod]
        public void KeyOfTheAppsOwn_Unthemed_FollowsItsUnthemedDefault ()
        {
            const string kKey = "AppStylesheetTests_Own-Key";
            GtkTestThread.Run(() =>
            {
                ThemedColors.SetUnthemedDefault(kKey, kLight, kDark);
                using AppStylesheet sheet = AppStylesheet.Add($".app-word {{ color: var( --ajut-{kKey} ); }}");
                Assert.AreEqual(kLight, ReadColor(m_label));
                ThemedColors.ChosenIsDark = true;
                Assert.AreEqual(kDark, ReadColor(m_label));
                ThemedColors.SetUnthemedDefault(kKey, kLight, kPlain);
                Assert.AreEqual(kPlain, ReadColor(m_label), "Changed while it is showing");
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Rules_OnAStockButton_WinUntilTheyAreTakenAway (bool isThemed)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                Gtk.Button button = Gtk.Button.NewWithLabel("Stock");
                m_window.Add(button);
                ColorArgb before = ReadColor(button);

                // As plain as a rule gets, against AJut's own for a button, which excludes eight classes
                AppStylesheet sheet = AppStylesheet.Add("button { color: rgb(1, 2, 3); }");
                Assert.AreEqual(kPlain, ReadColor(button));
                ThemedColors.ChosenIsDark = true;
                Assert.AreEqual(kPlain, ReadColor(button), "Still, after AJut's rules were written again");
                ThemedColors.ChosenIsDark = false;

                sheet.Dispose();
                Assert.AreEqual(before, ReadColor(button));
                sheet.Dispose();
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        public void SeveralSheets_ChangedAndTakenAway_EachIsItsOwn ()
        {
            GtkTestThread.Run(() =>
            {
                ThemedColors.LoadTheme();
                ThemedColors.SetThemedColor(kHighlight, kLight, kDark);
                AppStylesheet first = AppStylesheet.Add($".app-word {{ color: var(--ajut-{kHighlight}); }}");
                AppStylesheet second = AppStylesheet.Add(".app-word { color: rgb(1, 2, 3); }");
                Assert.AreEqual(kPlain, ReadColor(m_label), "The later one wins");

                second.Rules = null;
                Assert.AreEqual(String.Empty, second.Rules);
                Assert.AreEqual(kLight, ReadColor(m_label));
                second.Rules = ".app-word { color: var(--ajut-AJut_Brush_PrimaryHighlight); }";
                first.Dispose();
                Assert.AreEqual(kLight, ReadColor(m_label), "The color the first one named is still there for the second");
                second.Dispose();
                Assert.AreNotEqual(kLight, ReadColor(m_label));
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed, one color")]
        [DataRow(true, DisplayName = "Themed, a gradient")]
        public void GradientKey_AsABackground_IsWhatTheKeyIs (bool isThemed)
        {
            AppStylesheet sheet = GtkTestThread.Run(() =>
            {
                ThemedColors.SetUnthemedDefault(kGradientKey, kLight, kDark);
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                return AppStylesheet.Add($".app-word {{ background: var(--ajut-{kGradientKey}); }}");
            });
            string expected = isThemed ? "linear-gradient" : DrawnNodes.ColorText(kLight);
            GtkTestThread.WaitUntil(() => DrawnNodes.Read(m_label).Contains(expected, StringComparison.Ordinal), "the label drew its background");
            GtkTestThread.Run(sheet.Dispose);
            m_errors.AssertIsClean();
        }

        [TestMethod]
        public void BadRule_IsReportedAndSkipped_TheRestHold ()
        {
            GtkTestThread.Run(() =>
            {
                using AppStylesheet sheet = AppStylesheet.Add(".app-word {\n  colr: red;\n  color: rgb(1, 2, 3);\n}\n.other { color: 12; }\n");
                Assert.AreEqual(kPlain, ReadColor(m_label));
                Assert.AreEqual(2, sheet.Errors.Count, String.Join("; ", sheet.Errors));
                StringAssert.Contains(sheet.Errors[0], "line 2: colr: red;");
                StringAssert.Contains(sheet.Errors[1], "line 5");

                // A theme change says nothing more, and good rules clear what was said
                string logged = m_errors.Read();
                StringAssert.Contains(logged, "line 2: colr: red;");
                ThemedColors.LoadTheme();
                ThemedColors.ChosenIsDark = true;
                Assert.AreEqual(logged, m_errors.Read());
                sheet.Rules = ".app-word { color: rgb(1, 2, 3); }";
                Assert.IsEmpty(sheet.Errors);
            });
        }

        [TestMethod]
        [DataRow("not css at all", DisplayName = "Words")]
        [DataRow(".app-word { color: rgb(1, 2", DisplayName = "Cut off")]
        [DataRow("} } {", DisplayName = "Braces")]
        [DataRow("@import url(\"file:///not/there.css\");", DisplayName = "A file that isn't there")]
        public void RulesGtkCantReadAtAll_AreReported_AndTheNextOnesWork (string rules)
        {
            GtkTestThread.Run(() =>
            {
                using AppStylesheet sheet = AppStylesheet.Add(rules);
                Assert.IsNotEmpty(sheet.Errors);
                StringAssert.Contains(m_errors.Read(), "[AppStylesheet]");
                sheet.Rules = ".app-word { color: rgb(1, 2, 3); }";
                Assert.AreEqual(kPlain, ReadColor(m_label));
            });
        }

        [TestMethod]
        [DataRow(".app-word { color: var(--ajut-NoSuchKey_{0}); }", DisplayName = "Goes without")]
        [DataRow(".app-word { color: var(--ajut-NoSuchKey_{0}, rgb(1, 2, 3)); }", DisplayName = "Falls back")]
        public void KeyWithNoColor_IsReportedOnce_AndNothingTurnsInvisible (string rules)
        {
            string key = Guid.NewGuid().ToString("N");
            GtkTestThread.Run(() =>
            {
                ColorArgb before = ReadColor(m_label);
                bool hasFallback = rules.Contains("rgb", StringComparison.Ordinal);
                using AppStylesheet sheet = AppStylesheet.Add(rules.Replace("{0}", key));
                Assert.AreEqual(hasFallback ? kPlain : before, ReadColor(m_label));
                ThemedColors.LoadTheme();
                ThemedColors.UnloadTheme();
                Assert.AreEqual(1, Regex.Count(m_errors.Read(), "NoSuchKey_" + key));

                ThemedColors.SetUnthemedDefault("NoSuchKey_" + key, kLight, kDark);
                Assert.AreEqual(kLight, ReadColor(m_label), "Once it has one");
            });
        }

        [TestMethod]
        public void PaletteKey_Unthemed_SaysThatNoThemeIsLoaded ()
        {
            // Not named by another test, since a key is only reported once
            const string kKey = "AJut_Brush_SecondaryHighlightDark";
            GtkTestThread.Run(() =>
            {
                ColorArgb before = ReadColor(m_label);
                using AppStylesheet sheet = AppStylesheet.Add($".app-word {{ color: var(--ajut-{kKey}); }}");
                Assert.AreEqual(before, ReadColor(m_label));
                StringAssert.Contains(m_errors.Read(), $"'{kKey}' has no unthemed default, and no theme is loaded");
            });
        }

        [TestMethod]
        public void KeyInAComment_IsNotAskedFor ()
        {
            GtkTestThread.Run(() =>
            {
                using AppStylesheet sheet = AppStylesheet.Add("/* var(--ajut-Commented_Out) */ .app-word { color: rgb(1, 2, 3); } /* var(--ajut-Also_Out)");
                Assert.AreEqual(kPlain, ReadColor(m_label));
            });
            Assert.IsFalse(m_errors.Read().Contains("_Out'", StringComparison.Ordinal));
        }

        [TestMethod]
        public void RulesSetAfterDispose_AreReportedAndDoNothing ()
        {
            GtkTestThread.Run(() =>
            {
                ColorArgb before = ReadColor(m_label);
                AppStylesheet sheet = AppStylesheet.Add(String.Empty);
                sheet.Dispose();
                sheet.Rules = ".app-word { color: rgb(1, 2, 3); }";
                Assert.AreEqual(before, ReadColor(m_label));
            });
            StringAssert.Contains(m_errors.Read(), "[AppStylesheet]");
        }

        [TestMethod]
        public void WidgetWithRulesAndColorsStillInEffect_IsLetGo ()
        {
            AppStylesheet sheet = null;
            GtkTestThread.Run(ThemedColors.LoadTheme);
            CollectionCheck.IsLetGo(_Make, view => GtkTestThread.Run(() =>
            {
                ThemedColors.SetThemedColor(kHighlight, kDark, kLight);
                ThemedColors.ChosenIsDark = true;
                sheet.Rules += " .app-panel { padding: 1px; }";
            }));
            Assert.IsNotNull(sheet);
            GtkTestThread.Run(sheet.Dispose);
            m_errors.AssertIsClean();

            // What an app's page does as it is made, and the rules stay after it
            ThemedView _Make ()
            {
                sheet = AppStylesheet.Add($".app-panel label {{ color: var(--ajut-{kHighlight}); }}");
                ThemedColors.SetThemedColor(kHighlight, kLight, kDark);
                ThemedView view = ThemedView.New();
                view.AddCssClass("app-panel");
                view.BackgroundColorKey = kHighlight;
                view.Child = Gtk.Label.New("In it");
                return view;
            }
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void WindowClosed_WithItsRulesAndColorsStillInEffect_IsLetGo (bool isThemed)
        {
            const string kKey = "AppStylesheetTests_Window";
            AppStylesheet sheet = null;
            GtkTestThread.Run(() =>
            {
                ThemedColors.SetUnthemedDefault(kKey, kLight, kDark);
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }
            });

            WeakReference window = _OpenAndClose();
            GtkTestThread.WaitUntil(
                () =>
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    return !window.IsAlive;
                },
                "the closed window was collected"
            );
            GtkTestThread.Run(() =>
            {
                sheet.Dispose();
                ThemedColors.RemoveThemedColor(kKey);
            });
            m_errors.AssertIsClean();

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference _OpenAndClose ()
            {
                ThemedWindow window = GtkTestThread.Run(() =>
                {
                    sheet = AppStylesheet.Add($"window.app-window label {{ color: var(--ajut-{kKey}); }}");
                    ThemedColors.SetThemedColor(kKey, kDark, kLight);
                    ThemedWindow made = ThemedWindow.New();
                    made.AddCssClass("app-window");
                    made.WindowContents = Gtk.Label.New("In the window");
                    made.Present();
                    return made;
                });
                GtkTestThread.WaitUntil(() => window.WindowContents.GetMapped(), "the window is showing");
                GtkTestThread.Run(() =>
                {
                    Assert.AreEqual(isThemed ? kDark : kLight, ReadColor(window.WindowContents));
                    ThemedColors.ChosenIsDark = true;
                    window.Destroy();
                });
                return new WeakReference(window);
            }
        }

        // ===========[ Helper Methods ]===================================
        private static ColorArgb ReadColor (Gtk.Widget widget)
        {
            widget.GetColor(out Gdk.RGBA color);
            using (color)
            {
                return color.ToColorArgb();
            }
        }
    }
}
