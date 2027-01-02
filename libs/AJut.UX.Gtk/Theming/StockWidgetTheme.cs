namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using System.Text.RegularExpressions;
    using AJut;
    using AJut.UX.Helpers;

    // ===========[ StockWidgetTheme ]===========================================
    // The AJut palette on GTK's own widgets: buttons, entries, check boxes, drop-downs, popovers,
    // scroll bars, and the window behind them. AJut's own controls draw themselves from
    // ThemedColors, and GTK's are styled with CSS, so while the AJut theme is loaded one stylesheet
    // is laid over GTK's for the whole display. Unthemed there is none, and they look as the
    // desktop has them.
    //
    // To theme another stock widget, or a part of an AJut control that is one, add its rules to
    // kRules below. A color is var(--ajut-SomeKey), with any key ThemedColors.Get answers. Nothing
    // else is needed: every key the rules name is found in them and declared above them with the
    // color it has right now.
    //
    // Three things about GTK's CSS shape the rules:
    //  * This sheet has a higher priority than GTK's theme, and with GTK that beats specificity. A
    //    plain "button" rule here wins over the theme's "button.flat", so what must keep its own
    //    look is left out with :not().
    //  * The theme paints most surfaces as background-image, over the background color. Every
    //    surface here says background-image: none, or its color never shows.
    //  * A rule can only change what it names. Anything not covered here keeps the look of GTK's
    //    built in theme in light or dark, which Update keeps in step with ThemedColors.IsDark.
    //
    // The rules an app adds are AppStylesheet's, which names colors the same way.
    internal static partial class StockWidgetTheme
    {
        /// <summary>What a color key is written as in the rules, ahead of its name</summary>
        internal const string kVariablePrefix = "--ajut-";

        /// <summary>The text in a PropertyGrid's rows, and what a nullable's editor says while it has no value</summary>
        internal const string kPropertyTextClass = "ajut-property-text";
        internal const string kPropertyNotSetClass = "ajut-property-not-set";

        // The rules are written over this theme's own, so it is the one in effect while they are. A desktop's theme can put
        //  its borders, images, and sizes anywhere.
        private const string kGtkThemeUnderTheRules = "Default";

        // GTK_STYLE_PROVIDER_PRIORITY_APPLICATION in gtkstyleprovider.h, which GirCore has no name for: over the desktop's
        //  theme, under what the user puts in their own gtk.css
        internal const uint kPriorityOverTheTheme = 600;

        private const string kColorSchemeSetting = "gtk-interface-color-scheme";

        private static Gtk.CssProvider g_provider;
        private static string g_loadedCss;
        private static bool g_isSchemeSet;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Puts GTK's own widgets in step with what <see cref="ThemedColors"/> has in effect right now</summary>
        public static void Update ()
        {
            Gdk.Display display = Gdk.Display.GetDefault();
            if (display == null)
            {
                return;
            }

            UpdateStylesheet(display);
            UpdateColorScheme();
        }

        // ===========[ Helper Methods ]===================================
        private static void UpdateStylesheet (Gdk.Display display)
        {
            if (ThemedColors.IsThemeLoaded)
            {
                string css = BuildCss();
                if (g_provider != null)
                {
                    // Every widget there is restyles itself when this is loaded, so not for a color the rules don't take
                    if (css != g_loadedCss)
                    {
                        g_loadedCss = css;
                        g_provider.LoadFromString(css);
                    }

                    return;
                }

                g_provider = Gtk.CssProvider.New();
                g_provider.OnParsingError += OnParsingError;
                g_loadedCss = css;
                g_provider.LoadFromString(css);
                SetGtkThemeName(kGtkThemeUnderTheRules);
                Gtk.StyleContext.AddProviderForDisplay(display, g_provider, kPriorityOverTheTheme);
            }
            else if (g_provider != null)
            {
                Gtk.StyleContext.RemoveProviderForDisplay(display, g_provider);
                g_provider.OnParsingError -= OnParsingError;
                g_provider = null;
                g_loadedCss = null;
                SetGtkThemeName(null);
            }
        }

        // Light or dark, once an app has said which. Until then GTK follows the desktop by itself, and ThemedColors.IsDark follows
        //  GTK.
        private static void UpdateColorScheme ()
        {
            Gtk.Settings settings = Gtk.Settings.GetDefault();
            if (ThemedColors.ChosenIsDark is bool isDark)
            {
                g_isSchemeSet = true;
                settings.GtkInterfaceColorScheme = isDark ? Gtk.InterfaceColorScheme.Dark : Gtk.InterfaceColorScheme.Light;
            }
            else if (g_isSchemeSet)
            {
                g_isSchemeSet = false;
                settings.ResetProperty(kColorSchemeSetting);
            }
        }

        /// <summary>Puts one of GTK's themes under the rules, or with null goes back to following the desktop's</summary>
        private static void SetGtkThemeName (string name)
        {
            Gtk.Settings settings = Gtk.Settings.GetDefault();
            if (name == null)
            {
                // Reset rather than set to what it was before: the desktop's theme can have been changed since
                settings.ResetProperty("gtk-theme-name");
            }
            else
            {
                settings.GtkThemeName = name;
            }

            // GTK 4.22 loads the theme again whenever its name is set, even to the name it had, and what it loads is light until the
            //  color scheme is set again too, while the setting still says dark. UpdateColorScheme does that for an app that has
            //  chosen. For one that hasn't, going back to the desktop's scheme is enough, unless the app set GTK's own itself.
            Gtk.InterfaceColorScheme scheme = settings.GtkInterfaceColorScheme;
            settings.ResetProperty(kColorSchemeSetting);
            if (settings.GtkInterfaceColorScheme != scheme)
            {
                settings.GtkInterfaceColorScheme = scheme;
            }
        }

        /// <summary>The whole stylesheet, in the colors in effect right now</summary>
        internal static string BuildCss ()
        {
            var css = new StringBuilder(kRules.Length * 2);
            css.AppendLine(":root {");
            foreach (string key in FindKeys())
            {
                AppendVariable(css, key, ToCss(ThemedColors.Get(key)));
            }

            css.AppendLine("}");
            css.Append(kRules);
            return css.ToString();
        }

        /// <summary>Every color key the rules name, once each</summary>
        internal static IReadOnlyCollection<string> FindKeys () => FindKeys(kRules);

        /// <summary>Every color key that <paramref name="rules"/> take a color from, once each</summary>
        internal static IReadOnlyCollection<string> FindKeys (string rules)
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Match match in CommentOrColorKey().Matches(rules))
            {
                if (match.Groups[1].Success)
                {
                    keys.Add(match.Groups[1].Value);
                }
            }

            return keys;
        }

        // A comment is matched to be passed over, along with any key in it
        [GeneratedRegex(@"/\*[\s\S]*?(?:\*/|$)|var\(\s*" + kVariablePrefix + "([A-Za-z0-9_-]+)")]
        private static partial Regex CommentOrColorKey ();

        /// <summary>Declares what a color key is, inside a :root rule</summary>
        internal static void AppendVariable (StringBuilder css, string key, string value)
        {
            css.Append("  ").Append(kVariablePrefix).Append(key).Append(": ").Append(value).AppendLine(";");
        }

        internal static string ToCss (ColorArgb color)
        {
            const double kByteMax = 255.0;
            return String.Create(CultureInfo.InvariantCulture, $"rgba({color.R}, {color.G}, {color.B}, {color.A / kByteMax:0.###})");
        }

        /// <summary>A gradient from top to bottom. In CSS that is an image, which "background" takes and "background-color" doesn't.</summary>
        internal static string ToCss (IReadOnlyList<AJutGradientStop> stops)
        {
            var css = new StringBuilder("linear-gradient(to bottom");
            foreach (AJutGradientStop stop in stops)
            {
                css.Append(CultureInfo.InvariantCulture, $", {ToCss(stop.Color)} {stop.Offset:0.####%}");
            }

            return css.Append(')').ToString();
        }

        private static void OnParsingError (Gtk.CssProvider sender, Gtk.CssProvider.ParsingErrorSignalArgs e)
        {
            Logger.LogError($"[StockWidgetTheme] GTK can't read a rule, and skipped it: {e.Error.Message} (at {e.Section?.ToString()})");
        }

        // ===========[ The rules ]===================================
        // The buttons that look like buttons. GTK gives each of the others its own look: a flat one, a link, the two it colors to
        //  suggest or warn, and a window's caption buttons.
        private const string kPlainButton = ":not(.flat):not(.link):not(.suggested-action):not(.destructive-action):not(.minimize):not(.maximize):not(.close)";

        private const string kRules = $$"""

            /* The window, its title bar, and text */
            window.background {
              color: var(--ajut-AJut_Brush_NormalText);
              background-color: var(--ajut-AJut_Brush_PanelBackground);
            }
            window.ajut-window.background { background-color: var(--ajut-AJut_Brush_RootPanelBackground); }
            headerbar {
              color: var(--ajut-AJut_Brush_TitleBarForeground);
              background-color: var(--ajut-AJut_Brush_TitleBarBackground);
              background-image: none;
              border-color: var(--ajut-AJut_Brush_PanelBorder);
              box-shadow: none;
            }
            headerbar:backdrop {
              color: var(--ajut-AJut_Brush_TitleBarForegroundDesat);
              background-color: var(--ajut-AJut_Brush_TitleBarBackgroundInactive);
            }
            .ajut-titlebar, .ajut-titlebar > headerbar { min-height: 0; }

            /* A ThemedWindow's border, which GTK draws as the inmost ring of its shadow. A window with nothing behind it to cast a
               shadow on is solid-csd, and has a frame inside its edge. The shadow's size never changes, only its colors: GTK
               sizes the window by it. */
            window.ajut-window.csd:not(.maximized):not(.fullscreen):not(.solid-csd) {
              box-shadow: 0 3px 9px 1px rgba(0, 0, 0, 0.5), 0 0 0 1px var(--ajut-AJut_Brush_WindowGlowBorder);
            }
            window.ajut-window.csd:backdrop:not(.maximized):not(.fullscreen):not(.solid-csd) {
              box-shadow: 0 3px 9px 1px rgba(0, 0, 0, 0.2), 0 0 0 1px var(--ajut-AJut_ThemedWindowRootControl_InactiveBorderBrush);
            }
            window.ajut-window.ajut-close-hover.csd:not(.maximized):not(.fullscreen):not(.solid-csd) {
              box-shadow: 0 3px 9px 1px rgba(0, 0, 0, 0.5), 0 0 0 1px var(--ajut-AJut_ThemedWindowRootControl_CloseHoverBorderBrush);
            }
            /* GTK's own dialogs. Their edge is black in dark, which runs together with the shadow into one thick border. */
            window.csd:not(.ajut-window):not(.popup):not(.maximized):not(.fullscreen):not(.solid-csd) {
              box-shadow: 0 3px 9px 1px rgba(0, 0, 0, 0.5), 0 0 0 1px var(--ajut-AJut_Brush_WindowGlowBorder);
            }
            window.csd:backdrop:not(.ajut-window):not(.popup):not(.maximized):not(.fullscreen):not(.solid-csd) {
              box-shadow: 0 3px 9px 1px rgba(0, 0, 0, 0.2), 0 0 0 1px var(--ajut-AJut_ThemedWindowRootControl_InactiveBorderBrush);
            }
            window.ajut-window.solid-csd {
              border-color: var(--ajut-AJut_Brush_WindowGlowBorder);
              box-shadow: inset 0 0 0 4px var(--ajut-AJut_Brush_TitleBarBackground);
            }
            window.ajut-window.solid-csd:backdrop {
              border-color: var(--ajut-AJut_ThemedWindowRootControl_InactiveBorderBrush);
              box-shadow: inset 0 0 0 4px var(--ajut-AJut_Brush_TitleBarBackgroundInactive);
            }
            window.ajut-window.ajut-close-hover.solid-csd { border-color: var(--ajut-AJut_ThemedWindowRootControl_CloseHoverBorderBrush); }

            windowcontrols > button { color: var(--ajut-AJut_Color_ChromeButtonForeground); }
            windowcontrols > button:backdrop { color: var(--ajut-AJut_Color_ChromeButtonInactiveForeground); }
            windowcontrols > button > image { background-color: transparent; }
            windowcontrols > button:hover > image {
              color: var(--ajut-AJut_Color_ChromeButtonHoverForeground);
              background-color: var(--ajut-AJut_Color_ChromeButtonHoverBackground);
            }
            windowcontrols > button.close:hover > image {
              color: var(--ajut-AJut_Color_ChromeCloseButtonHoverForeground);
              background-color: var(--ajut-AJut_Color_ChromeCloseButtonHoverBackground);
            }
            separator { background-color: var(--ajut-AJut_Brush_BorderCommon); }

            /* Buttons, toggle buttons, and the button of a drop-down */
            button{{kPlainButton}} {
              color: var(--ajut-ButtonForeground);
              background-color: var(--ajut-ButtonBackground);
              background-image: none;
              border-color: var(--ajut-ButtonBorderBrush);
              border-radius: 4px;
              box-shadow: none;
              text-shadow: none;
            }
            button{{kPlainButton}}:hover {
              color: var(--ajut-ButtonForegroundPointerOver);
              background-color: var(--ajut-ButtonBackgroundPointerOver);
              border-color: var(--ajut-ButtonBorderBrushPointerOver);
            }
            button{{kPlainButton}}:active {
              color: var(--ajut-ButtonForegroundPressed);
              background-color: var(--ajut-ButtonBackgroundPressed);
              border-color: var(--ajut-ButtonBorderBrushPressed);
            }
            button{{kPlainButton}}:checked {
              color: var(--ajut-ToggleButtonForegroundChecked);
              background-color: var(--ajut-ToggleButtonBackgroundChecked);
              border-color: var(--ajut-ToggleButtonBorderBrushChecked);
            }
            button{{kPlainButton}}:checked:hover {
              color: var(--ajut-ToggleButtonForegroundCheckedPointerOver);
              background-color: var(--ajut-ToggleButtonBackgroundCheckedPointerOver);
              border-color: var(--ajut-ToggleButtonBorderBrushCheckedPointerOver);
            }
            button{{kPlainButton}}:disabled {
              color: var(--ajut-ButtonForegroundDisabled);
              background-color: var(--ajut-ButtonBackgroundDisabled);
              border-color: var(--ajut-ButtonBorderBrushDisabled);
            }

            /* Text entries */
            entry, spinbutton:not(.vertical) {
              color: var(--ajut-AJut_Brush_InteractiveTextUnfocused);
              caret-color: var(--ajut-AJut_Brush_InteractiveText);
              background-color: var(--ajut-AJut_Brush_TextBoxBackground);
              background-image: none;
              border-color: var(--ajut-AJut_Brush_TextBoxBorder);
              border-radius: 4px;
              outline-style: none;
              box-shadow: none;
            }
            entry:focus-within, spinbutton:focus-within:not(.vertical) {
              color: var(--ajut-AJut_Brush_InteractiveText);
              border-color: var(--ajut-AJut_Brush_PrimaryHighlight);
            }
            entry:hover, spinbutton:hover:not(.vertical) { border-color: var(--ajut-AJut_Brush_PrimaryHighlightBright); }
            entry:disabled, spinbutton:disabled:not(.vertical) {
              color: var(--ajut-TextControlForegroundDisabled);
              background-color: var(--ajut-TextControlBackgroundDisabled);
              border-color: var(--ajut-TextControlBorderBrushDisabled);
            }
            text > placeholder { color: var(--ajut-TextControlPlaceholderForeground); }

            /* The text in a NumericEditor, a PathSelectionControl, and a DateTimeEditIngressControl, which has no entry around it. GTK's own rule
               for dim-label fades it, and the color says it here. */
            text.ajut-number, text.ajut-path, text.ajut-date { color: var(--ajut-TextControlForeground); caret-color: var(--ajut-TextControlForeground); }
            text.ajut-number.dim-label, text.ajut-path.dim-label, text.ajut-date.dim-label { color: var(--ajut-TextControlForegroundDisabled); opacity: 1; }

            /* The text in an EditableTextBlock, as a label and while it is edited. The control fades its own placeholder. */
            label.ajut-editable { color: var(--ajut-AJut_Brush_NormalText); }
            label.ajut-editable:disabled { color: var(--ajut-TextControlForegroundDisabled); }
            text.ajut-editable { color: var(--ajut-AJut_Brush_InteractiveText); caret-color: var(--ajut-AJut_Brush_InteractiveText); }
            text.ajut-editable > placeholder { color: var(--ajut-AJut_Brush_NormalText); }

            /* A PropertyGrid's rows */
            label.ajut-property-text { color: var(--ajut-AJut_PropertyGridItemRow_LabelForeground); }
            label.ajut-property-not-set { color: var(--ajut-AJut_NullableEditor_NotSetForeground); }

            text > selection, textview > text > selection, label > selection {
              color: inherit;
              background-color: rgb(from var(--ajut-TextControlSelectionHighlightColor) r g b / 0.4);
            }
            textview, textview > text {
              color: var(--ajut-AJut_Brush_InteractiveText);
              caret-color: var(--ajut-AJut_Brush_InteractiveText);
            }
            textview { background-color: var(--ajut-AJut_Brush_TextBoxBackground); }
            spinbutton:not(.vertical) > button.image-button {
              color: var(--ajut-AJut_Brush_InteractiveTextUnfocused);
              background-color: transparent;
              border-color: var(--ajut-AJut_Brush_TextBoxBorder);
              border-radius: 0;
            }
            spinbutton:not(.vertical) > button.image-button:hover {
              color: var(--ajut-ButtonForegroundPointerOver);
              background-color: var(--ajut-ButtonBackgroundPointerOver);
            }
            spinbutton:not(.vertical) > button.image-button:active {
              color: var(--ajut-ButtonForegroundPressed);
              background-color: var(--ajut-ButtonBackgroundPressed);
            }
            spinbutton:not(.vertical) > button.image-button:disabled { color: var(--ajut-ButtonForegroundDisabled); }

            /* Check boxes and radio buttons */
            check, radio {
              color: var(--ajut-CheckBoxCheckGlyphForegroundChecked);
              background-color: var(--ajut-CheckBoxCheckBackgroundFillUnchecked);
              background-image: none;
              border-color: var(--ajut-AJut_Brush_UnderstatedText);
              box-shadow: none;
            }
            check:hover, radio:hover {
              background-color: var(--ajut-CheckBoxCheckBackgroundFillUncheckedPointerOver);
              background-image: none;
            }
            check:active, radio:active {
              background-color: var(--ajut-CheckBoxCheckBackgroundFillUncheckedPressed);
              background-image: none;
              box-shadow: none;
            }
            check:checked, check:indeterminate, radio:checked, radio:indeterminate {
              background-color: var(--ajut-CheckBoxCheckBackgroundFillChecked);
              background-image: none;
              border-color: var(--ajut-CheckBoxCheckBackgroundStrokeChecked);
              box-shadow: none;
            }
            check:checked:hover, check:indeterminate:hover, radio:checked:hover, radio:indeterminate:hover {
              color: var(--ajut-CheckBoxCheckGlyphForegroundCheckedPointerOver);
              background-color: var(--ajut-CheckBoxCheckBackgroundFillCheckedPointerOver);
              border-color: var(--ajut-CheckBoxCheckBackgroundStrokeCheckedPointerOver);
            }
            check:disabled, radio:disabled {
              color: var(--ajut-CheckBoxCheckGlyphForegroundCheckedDisabled);
              background-color: var(--ajut-CheckBoxCheckBackgroundFillUncheckedDisabled);
              border-color: var(--ajut-CheckBoxCheckBackgroundStrokeUncheckedDisabled);
            }

            /* Switches */
            switch {
              background-color: var(--ajut-ToggleSwitchFillOff);
              border-color: var(--ajut-ToggleSwitchStrokeOff);
            }
            switch:checked {
              background-color: var(--ajut-ToggleSwitchFillOn);
              border-color: var(--ajut-ToggleSwitchStrokeOn);
            }
            switch:disabled {
              background-color: var(--ajut-ToggleSwitchFillOffDisabled);
              border-color: var(--ajut-ToggleSwitchStrokeOffDisabled);
            }
            switch > slider {
              background-color: var(--ajut-ToggleSwitchKnobFillOff);
              background-image: none;
              border-color: var(--ajut-ToggleSwitchStrokeOff);
              box-shadow: none;
            }
            switch:checked > slider {
              background-color: var(--ajut-ToggleSwitchKnobFillOn);
              border-color: var(--ajut-ToggleSwitchStrokeOn);
            }
            switch:disabled > slider {
              background-color: var(--ajut-ToggleSwitchKnobFillOffDisabled);
              border-color: var(--ajut-ToggleSwitchStrokeOffDisabled);
            }

            /* Sliders */
            scale > trough {
              background-color: var(--ajut-AJut_Brush_TrackBackground);
              border-color: var(--ajut-AJut_Brush_BorderCommon);
            }
            scale > trough > highlight {
              background-color: var(--ajut-SystemAccentColor);
              border-color: var(--ajut-SystemAccentColor);
            }
            scale > trough > slider {
              background-color: var(--ajut-SliderOuterThumbBackground);
              background-image: none;
              border-color: var(--ajut-SliderThumbBorderBrush);
              box-shadow: none;
            }
            scale > trough > slider:hover, scale > trough > slider:active { border-color: var(--ajut-AJut_Brush_PrimaryHighlightBright); }

            /* Lists. One marked navigation-sidebar, GTK's own name for a list that picks what a window shows, lies on whatever is
               behind it. */
            list, listview {
              color: var(--ajut-AJut_Brush_NormalText);
              background-color: var(--ajut-AJut_Brush_ListBackground);
            }
            row.activatable:hover, listview > row:hover { background-color: var(--ajut-AJut_Brush_ListItemHover); }
            row:selected, row.activatable:selected:hover, listview > row:selected { background-color: var(--ajut-AJut_Brush_ListSelection); }
            .navigation-sidebar { background-color: transparent; }
            .navigation-sidebar > row:selected, .navigation-sidebar > row.activatable:selected:hover {
              background-color: var(--ajut-NavigationViewItemBackgroundSelected);
            }

            /* Popovers, menus, and the open list of a drop-down */
            popover.background > contents, popover.background > arrow {
              color: var(--ajut-AJut_Brush_NormalText);
              background-color: var(--ajut-FlyoutPresenterBackground);
              border-color: var(--ajut-FlyoutBorderThemeBrush);
            }
            popover listview, popover listbox, popover list { color: inherit; background-color: transparent; }
            popover listview > row:hover, popover modelbutton:hover {
              color: var(--ajut-MenuFlyoutItemForegroundPointerOver);
              background-color: var(--ajut-MenuFlyoutItemBackgroundPointerOver);
            }
            popover listview > row:selected {
              color: var(--ajut-ComboBoxItemForegroundSelected);
              background-color: var(--ajut-ComboBoxItemBackgroundSelected);
            }
            /* A calendar */
            calendar { color: inherit; border-color: var(--ajut-FlyoutBorderThemeBrush); }
            calendar > header { border-color: var(--ajut-FlyoutBorderThemeBrush); }
            calendar > header > button { color: inherit; background-color: transparent; }
            calendar > header > button:hover {
              color: var(--ajut-ButtonForegroundPointerOver);
              background-color: var(--ajut-ButtonBackgroundPointerOver);
            }
            calendar > grid > label.today { box-shadow: inset 0 -2px var(--ajut-AJut_Brush_PrimaryHighlight); }
            calendar > grid > label.day-number:selected {
              color: var(--ajut-AJut_Brush_HighlightText);
              background-color: var(--ajut-AJut_Brush_PrimaryHighlight);
            }

            /* The entries of a menu. The arrow keys select an entry, and the check of one has no box around it, as in GTK's own theme. */
            popover.menu modelbutton:selected {
              color: var(--ajut-MenuFlyoutItemForegroundPointerOver);
              background-color: var(--ajut-MenuFlyoutItemBackgroundPointerOver);
            }
            popover.menu modelbutton:disabled { color: var(--ajut-MenuFlyoutItemForegroundDisabled); }
            popover.menu.background modelbutton > box > check {
              color: inherit;
              background-color: transparent;
              border-color: transparent;
            }
            tooltip.background {
              color: var(--ajut-ToolTipForegroundBrush);
              background-color: var(--ajut-ToolTipBackgroundBrush);
              border-color: var(--ajut-ToolTipBorderBrush);
            }

            /* Scroll bars */
            scrollbar:not(.overlay-indicator), scrollbar.overlay-indicator.dragging, scrollbar.overlay-indicator.hovering {
              background-color: var(--ajut-ScrollBarTrackFill);
              border-color: transparent;
            }
            scrollbar > range > trough > slider { background-color: var(--ajut-ScrollBarThumbBackground); }
            scrollbar > range > trough > slider:hover, scrollbar > range > trough > slider:active {
              background-color: var(--ajut-AJut_Brush_PrimaryHighlight);
            }

            """;
    }
}
