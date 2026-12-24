namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Everything WPF's palettes say differently from WinUI3's on purpose. A key that isn't named here is the same on both, a
    /// new one included.
    /// </summary>
    public static class WpfThemeDifferences
    {
        /// <summary>
        /// The palette keys WPF doesn't have. Nearly all are the color behind a brush: a WPF brush whose color isn't a key gives
        /// the color itself, or takes the next key along when that color is another key's.
        /// </summary>
        public static readonly IReadOnlySet<string> kLeftOut = new HashSet<string>
        {
            "AJut_Color_PrimaryHighlightTint",
            "AJut_Color_ImportantText",
            "AJut_Color_NormalText",
            "AJut_Color_HighlightText",
            "AJut_Color_InteractiveText",
            "AJut_Color_InteractiveTextUnfocused",
            "AJut_Color_HighContrastText",
            "AJut_Color_SymbolForeground",
            "AJut_Color_SymbolForegroundPressed",
            "AJut_Color_SymbolForegroundHighlight",
            "AJut_Color_ListBackground",
            "AJut_Color_ListBorder",
            "AJut_Color_ListSelection",
            "AJut_Color_ListSelectionBackground",
            "AJut_Color_TreeSelection",
            "AJut_Color_ListItemHover",
            "AJut_Color_BorderCommonHover",
            "AJut_Color_ButtonBorder",
            "AJut_Color_PanelBackground",
            "AJut_Color_InnerPanelBackground",
            "AJut_Color_InnerPanelBackgroundHover",
            "AJut_Color_NavigationPanelBackground",
            "AJut_Color_PanelBorder",
            "AJut_Color_TextBoxBackground",
            "AJut_Color_TextBoxBorder",
            "AJut_Color_ChromeButtonBackground",
            "AJut_Color_ChromeButtonForeground",
            "AJut_Color_ChromeButtonHoverBackground",
            "AJut_Color_ChromeButtonHoverForeground",
            "AJut_Color_ChromeButtonPressedBackground",
            "AJut_Color_ChromeButtonPressedForeground",
            "AJut_Color_ChromeButtonInactiveBackground",
            "AJut_Color_ChromeButtonInactiveForeground",
            "AJut_Color_ChromeCloseButtonHighlight",
            "AJut_Color_ChromeCloseButtonHoverBackground",
            "AJut_Color_ChromeCloseButtonHoverForeground",
            "AJut_Color_ChromeCloseButtonPressedBackground",
            "AJut_Color_ChromeCloseButtonPressedForeground",
            "AJut_Brush_ChromeCloseButtonHoverBackground",
            "AJut_Brush_ChromeCloseButtonPressedBackground",
            "AJut_Color_TitleBarBackground",
            "AJut_Color_TitleBarBackgroundInactive",
            "AJut_Color_TitleBarForeground",
            "AJut_Brush_TitleBarForegroundDesat",
            "AJut_Color_DrawerBackground",
            "AJut_Color_BadStuff",
        };

        /// <summary>The brushes only WPF has, and the WinUI3 color each one takes</summary>
        public static readonly IReadOnlyList<ThemeEntry> kOnlyInWpf =
        [
            new ThemeEntry("AJut_Brush_ChromeButtonHoverForeground", new AliasValue("AJut_Color_ChromeButtonHoverForeground", ThemeNumber.One)),
        ];

        /// <summary>The keys that have a value of their own on WPF. Its light title bar is blue, where WinUI3's is gray.</summary>
        public static readonly ThemeTable kOwnLightValues = new ThemeTable(
            "WPF's own light values",
            [new ThemeEntry("AJut_Brush_TitleBarBackground", new ColorValue(ThemeColor.ParseOrNull("#0273D1"), ThemeNumber.One))]
        );

        /// <summary>
        /// A WinUI3 table as WPF has it: without the keys WPF leaves out, and with the brushes only WPF has where the color each
        /// one takes would have been
        /// </summary>
        public static IEnumerable<ThemeEntry> KeysOf (ThemeTable table)
        {
            foreach (ThemeEntry entry in table.Entries)
            {
                if (kOnlyInWpf.Any(only => only.Key == entry.Key))
                {
                    throw new AJutDevException(eExitCode.Failed, $"{table.Name} gives {entry.Key}, which {nameof(WpfThemeDifferences)}.{nameof(kOnlyInWpf)} says only WPF has. Take it off that list.");
                }

                if (!kLeftOut.Contains(entry.Key))
                {
                    yield return entry;
                }

                foreach (ThemeEntry only in kOnlyInWpf.Where(only => only.Value is AliasValue alias && alias.Key == entry.Key))
                {
                    yield return only;
                }
            }
        }
    }
}
