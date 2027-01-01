namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The theme choice reaching AJut's colors and GTK's own widgets</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AppThemeManagerTests
    {
        private readonly Desktop m_desktop = new Desktop();
        private ErrorLog m_errors;
        private AppThemeManager m_manager;
        private TestWindow m_window;
        private Gtk.Button m_stockButton;

        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                m_stockButton = Gtk.Button.NewWithLabel("Stock");
                m_window = new TestWindow(m_stockButton);
            });
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_manager?.Dispose();
                m_window.Dispose();
                ThemedColors.UnloadTheme();
                ThemedColors.UsesTouchVariant = false;
                ThemedColors.ChosenIsDark = null;
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        public void ThemeConfiguration_FollowingTheDesktop_ChangesWithItUntilAThemeIsChosen () => GtkTestThread.Run(() =>
        {
            m_manager = new AppThemeManager(m_desktop, eAppThemeConfiguration.UseSameAsOS);
            Assert.IsFalse(ThemedColors.IsDark, "The desktop is light");

            m_desktop.Become(eAppTheme.Dark);
            Assert.IsTrue(ThemedColors.IsDark, "The desktop went dark");

            m_manager.ThemeConfiguration = eAppThemeConfiguration.Light;
            Assert.IsFalse(ThemedColors.IsDark, "Light was chosen");
            m_desktop.Become(eAppTheme.Light);
            m_desktop.Become(eAppTheme.Dark);
            Assert.IsFalse(ThemedColors.IsDark, "Light is still chosen, whatever the desktop does");

            m_manager.ThemeConfiguration = eAppThemeConfiguration.UseSameAsOS;
            Assert.IsTrue(ThemedColors.IsDark, "Back to following the desktop, which is dark");
        });

        [TestMethod]
        [DataRow(false, false, DisplayName = "Light")]
        [DataRow(true, false, DisplayName = "Dark")]
        [DataRow(false, true, DisplayName = "Light touch")]
        [DataRow(true, true, DisplayName = "Dark touch")]
        public void LoadTheme_StockWidgets_TakeThePaletteAndGiveItBack (bool isDark, bool isTouch) => GtkTestThread.Run(() =>
        {
            m_manager = new AppThemeManager(m_desktop, isDark ? eAppThemeConfiguration.Dark : eAppThemeConfiguration.Light);
            string themeNameBefore = Gtk.Settings.GetDefault().GtkThemeName;
            ColorArgb unthemed = this.ReadStockTextColor();

            // Everything is changed after the theme is loaded, so this also covers the stylesheet following each change
            ThemedColors.LoadTheme();
            m_manager.UsesTouchVariant = isTouch;
            m_manager.ThemeConfiguration = isDark ? eAppThemeConfiguration.Light : eAppThemeConfiguration.Dark;
            m_manager.ThemeConfiguration = isDark ? eAppThemeConfiguration.Dark : eAppThemeConfiguration.Light;

            Assert.IsTrue(AJutPalette.For(isDark, isTouch).TryGetColor("ButtonForeground", out ColorArgb palette));
            Assert.AreEqual(palette, this.ReadStockTextColor(), "Themed, a stock button's text is the palette's");

            ThemedColors.UnloadTheme();
            Assert.AreEqual(unthemed, this.ReadStockTextColor(), "Unthemed, it is GTK's again");
            Assert.AreEqual(themeNameBefore, Gtk.Settings.GetDefault().GtkThemeName);
        });

        [TestMethod]
        public void IsDark_AppWithNoManager_IsWhateverGtkShows () => GtkTestThread.Run(() =>
        {
            Gtk.Settings settings = Gtk.Settings.GetDefault();
            try
            {
                settings.GtkInterfaceColorScheme = Gtk.InterfaceColorScheme.Dark;
                Assert.IsTrue(ThemedColors.IsDark);
                ColorArgb unthemed = this.ReadStockTextColor();
                ThemedColors.LoadTheme();
                ThemedColors.UnloadTheme();
                Assert.AreEqual(unthemed, this.ReadStockTextColor(), "GTK's widgets are still dark once the theme has come and gone");

                ThemedColors.LoadTheme();
                settings.GtkInterfaceColorScheme = Gtk.InterfaceColorScheme.Light;
                settings.GtkInterfaceColorScheme = Gtk.InterfaceColorScheme.Dark;
                Assert.IsTrue(AJutPalette.Dark.TryGetColor("ButtonForeground", out ColorArgb dark));
                Assert.AreEqual(dark, this.ReadStockTextColor(), "The palette on stock widgets followed");
            }
            finally
            {
                settings.ResetProperty("gtk-interface-color-scheme");
            }

            Assert.IsFalse(ThemedColors.IsDark);
        });

        [TestMethod]
        public void StockWidgetTheme_EveryKeyItsRulesName_IsASolidColorInEveryPalette ()
        {
            foreach (AJutPalette.Table palette in new[] { AJutPalette.Light, AJutPalette.Dark, AJutPalette.LightTouch, AJutPalette.DarkTouch })
            {
                foreach (string key in StockWidgetTheme.FindKeys())
                {
                    Assert.IsTrue(palette.TryGetColor(key, out _), $"{key} is not in {palette.ThemeName}");
                }
            }
        }

        // ===========[ Helper Methods ]===================================
        private ColorArgb ReadStockTextColor ()
        {
            m_stockButton.GetColor(out Gdk.RGBA color);
            using (color)
            {
                return color.ToColorArgb();
            }
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class Desktop : IOSThemeSource
        {
            private eAppTheme m_theme = eAppTheme.Light;

            public event EventHandler OSThemeChanged;

            public eAppTheme GetOSTheme () => m_theme;

            public void Become (eAppTheme theme)
            {
                m_theme = theme;
                this.OSThemeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
