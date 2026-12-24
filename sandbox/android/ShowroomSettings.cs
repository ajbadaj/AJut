namespace AJutShowRoomAndroid
{
    using AJut;
    using AJut.UX.Theming;
    using Android.App;

    /// <summary>
    /// The showroom's own settings, as a model the theme bar binds to. One for the life of the app. Android applies a
    /// theme as views are made, so the activity is recreated after any of these change: by the app's
    /// <see cref="AppThemeManager"/> for a light or dark switch, the way every AJut showroom picks light or dark, and by
    /// the shell for the others.
    /// </summary>
    public sealed class ShowroomSettings : NotifyPropertyChanged
    {
        // AJut's own default for the touch variant, read before the showroom changes it: off, as on every stack
        private static readonly bool kSystemUsesTouchVariant = ThemeColors.UsesTouchVariant;

        // Every key with AJut's blue in it, since AJut doesn't work them out from each other (the pressed button's is only
        // blue in the dark touch palette), and the panel behind a page
        private static readonly ThemedColor[] kAppColors = new[]
        {
            ThemedColor.FromArgb("AJut_Color_PrimaryHighlight", light: 0xFF7A3FC0, dark: 0xFF8E5BD6),
            ThemedColor.FromArgb("AJut_Color_PrimaryHighlightDark", light: 0xFF54288A, dark: 0xFF5E3699),
            ThemedColor.FromArgb("AJut_Color_PrimaryHighlightBright", light: 0xFF9A5CE6, dark: 0xFFB58CF0),
            ThemedColor.FromArgb("AJut_Color_PrimaryHighlightDesat", light: 0xFFA58BC4, dark: 0xFF8D7AA8),
            ThemedColor.FromArgb("AJut_Color_PrimaryHighlightTint", light: 0x377A3FC0, dark: 0x378E5BD6),
            ThemedColor.FromArgb("AJut_Color_ListSelection", light: 0xFF9A5CE6, dark: 0xFF6A3FA8),
            ThemedColor.FromArgb("AJut_Color_ListSelectionBackground", light: 0x199A5CE6, dark: 0x19B58CF0),
            ThemedColor.FromArgb("AJut_Color_TreeSelection", light: 0xFF7A3FC0, dark: 0xFF6A3FA8),
            ThemedColor.FromArgb("AJut_Brush_ButtonBackgroundPressed", light: 0xFFCCCCCC, dark: 0xFF4F2F7F),
            ThemedColor.FromArgb("AJut_Color_PanelBackground", light: 0xFFFBF7F0, dark: 0xFF241F1C),
        };

        private eThemeMode m_themeMode = eThemeMode.System;
        private bool m_useAJutTheme;
        private bool m_usesAppColors;
        private bool m_usesTouchVariantChoice = kSystemUsesTouchVariant;
        private AppThemeManager? m_theme;

        // ===========[ Properties ]===================================
        public static ShowroomSettings Instance { get; } = new ShowroomSettings();

        /// <summary>
        /// The app's theme manager, made by the first <see cref="ApplyTheme"/> and kept for the life of the app. It keeps
        /// nothing between launches, so a launch's extras always decide the look.
        /// </summary>
        public AppThemeManager? Theme => m_theme;

        /// <summary>Dark or Light forces the app's light or dark; System follows the device's, with AJut's touch default.</summary>
        public eThemeMode ThemeMode
        {
            get => m_themeMode;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_themeMode, value))
                {
                    ThemeColors.UsesTouchVariant = this.UsesTouchVariant;
                    this.RaisePropertiesChanged(nameof(UsesTouchVariant), nameof(CanChooseTouch));
                    if (m_theme != null)
                    {
                        m_theme.ThemeConfiguration = ToConfiguration(value);
                    }
                }
            }
        }

        /// <summary>Whether AJut controls paint the AJut palette rather than their plain defaults.</summary>
        public bool UseAJutTheme
        {
            get => m_useAJutTheme;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_useAJutTheme, value))
                {
                    ThemeColors.IsThemeLoaded = value;
                    this.RaisePropertyChanged(nameof(CanChooseTouch));
                }
            }
        }

        /// <summary>
        /// Whether the AJut theme paints its touch variant. Under System it is AJut's default (off); under Dark or Light
        /// it is the choice made here, and setting it while System is picked changes nothing.
        /// </summary>
        public bool UsesTouchVariant
        {
            get => (m_themeMode == eThemeMode.System) ? kSystemUsesTouchVariant : m_usesTouchVariantChoice;
            set
            {
                if ((m_themeMode == eThemeMode.System) || (m_usesTouchVariantChoice == value))
                {
                    return;
                }

                m_usesTouchVariantChoice = value;
                ThemeColors.UsesTouchVariant = value;
                this.RaisePropertyChanged();
            }
        }

        /// <summary>Whether the showroom lays colors of its own over the AJut palette, as an app with a brand does. They only show with the AJut theme on.</summary>
        public bool UsesAppColors
        {
            get => m_usesAppColors;
            set
            {
                if (!this.SetAndRaiseIfChanged(ref m_usesAppColors, value))
                {
                    return;
                }

                foreach (ThemedColor color in kAppColors)
                {
                    if (value)
                    {
                        ThemeColors.SetThemedColor(color);
                    }
                    else
                    {
                        ThemeColors.RemoveThemedColor(color.Key);
                    }
                }
            }
        }

        /// <summary>The touch switch only means something with the AJut theme on and a light or dark picked.</summary>
        public bool CanChooseTouch => m_useAJutTheme && (m_themeMode != eThemeMode.System);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Gives <paramref name="activity"/> the light or dark picked; call it from the activity's AttachBaseContext. The
        /// first call makes the app's <see cref="Theme"/>.
        /// </summary>
        public void ApplyTheme (Activity activity)
        {
            m_theme ??= new AppThemeManager(activity, ToConfiguration(m_themeMode), persistInSharedPreferences: false);
            m_theme.ApplyTo(activity);
        }

        // ===========[ Helper Methods ]===================================
        private static eAppThemeConfiguration ToConfiguration (eThemeMode mode)
        {
            switch (mode)
            {
                case eThemeMode.Dark: return eAppThemeConfiguration.Dark;
                case eThemeMode.Light: return eAppThemeConfiguration.Light;
                default: return eAppThemeConfiguration.UseSameAsOS;
            }
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>The light or dark the showroom shows, in the order the theme bar offers them.</summary>
        public enum eThemeMode
        {
            /// <summary>Dark, whatever the device is set to</summary>
            Dark,

            /// <summary>Light, whatever the device is set to</summary>
            Light,

            /// <summary>The device's own light or dark, with AJut's touch default</summary>
            System,
        }
    }
}
