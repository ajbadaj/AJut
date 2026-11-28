namespace AJut.UX.Theming
{
    using UIKit;

    // ===========[ ThemedColorKeys ]============================================
    // Every color key AJut's UIKit controls paint with, and its unthemed default: the UIKit counterpart to WinUI3's
    // AJutCustomControlStylingDefaults.xaml. The keys are the WinUI3 ones, so a key means the same thing on every
    // stack, and the themed value for each comes from AJut.UX's palette and key map through ThemedColors.
    //
    // Unthemed defaults are UIKit system colors wherever one fits, so an unthemed AJut control sits among stock UIKit
    // controls without standing out, in light and dark alike. A null default means "the view's TintColor", for the
    // accent colored keys, the way UIKit's own controls take their accent.

    public static class ThemedColorKeys
    {
        // ===========[ Stock button keys (BrushButton, GeometryButton) ]======================
        public const string ButtonBackground = "ButtonBackground";
        public const string ButtonBackgroundPointerOver = "ButtonBackgroundPointerOver";
        public const string ButtonBackgroundPressed = "ButtonBackgroundPressed";
        public const string ButtonBackgroundDisabled = "ButtonBackgroundDisabled";
        public const string ButtonForeground = "ButtonForeground";
        public const string ButtonForegroundPointerOver = "ButtonForegroundPointerOver";
        public const string ButtonForegroundPressed = "ButtonForegroundPressed";
        public const string ButtonForegroundDisabled = "ButtonForegroundDisabled";
        public const string ButtonBorderBrush = "ButtonBorderBrush";
        public const string ButtonBorderBrushPointerOver = "ButtonBorderBrushPointerOver";
        public const string ButtonBorderBrushPressed = "ButtonBorderBrushPressed";
        public const string ButtonBorderBrushDisabled = "ButtonBorderBrushDisabled";

        /// <summary>The accent AutoBrushButton derives from when none is set</summary>
        public const string SystemAccentColor = "SystemAccentColor";

        // ===========[ Stock toggle button keys (ToggleStrip, EnumToggleStrip) ]==============
        // The strip's base and text. Its state overlays (pointer over, pressed and the checked gradients) are the
        // AJut_ToggleStripButton_* keys, which ToggleStrip resolves as ThemedGradients.
        public const string ToggleButtonBackground = "ToggleButtonBackground";
        public const string ToggleButtonForeground = "ToggleButtonForeground";
        public const string ToggleButtonForegroundDisabled = "ToggleButtonForegroundDisabled";

        // The rest of the stock toggle keys: AJutToggleButton's slots, and PopupMenuButton's (MobileLook.PopupMenuButton)
        public const string ToggleButtonBackgroundPointerOver = "ToggleButtonBackgroundPointerOver";
        public const string ToggleButtonBackgroundPressed = "ToggleButtonBackgroundPressed";
        public const string ToggleButtonBackgroundDisabled = "ToggleButtonBackgroundDisabled";
        public const string ToggleButtonForegroundPointerOver = "ToggleButtonForegroundPointerOver";
        public const string ToggleButtonForegroundPressed = "ToggleButtonForegroundPressed";
        public const string ToggleButtonBorderBrush = "ToggleButtonBorderBrush";
        public const string ToggleButtonBorderBrushPointerOver = "ToggleButtonBorderBrushPointerOver";
        public const string ToggleButtonBorderBrushPressed = "ToggleButtonBorderBrushPressed";
        public const string ToggleButtonBorderBrushDisabled = "ToggleButtonBorderBrushDisabled";
        public const string ToggleButtonBackgroundChecked = "ToggleButtonBackgroundChecked";
        public const string ToggleButtonBackgroundCheckedPointerOver = "ToggleButtonBackgroundCheckedPointerOver";
        public const string ToggleButtonBackgroundCheckedPressed = "ToggleButtonBackgroundCheckedPressed";
        public const string ToggleButtonBackgroundCheckedDisabled = "ToggleButtonBackgroundCheckedDisabled";
        public const string ToggleButtonForegroundChecked = "ToggleButtonForegroundChecked";
        public const string ToggleButtonForegroundCheckedPointerOver = "ToggleButtonForegroundCheckedPointerOver";
        public const string ToggleButtonForegroundCheckedPressed = "ToggleButtonForegroundCheckedPressed";
        public const string ToggleButtonForegroundCheckedDisabled = "ToggleButtonForegroundCheckedDisabled";
        public const string ToggleButtonBorderBrushChecked = "ToggleButtonBorderBrushChecked";
        public const string ToggleButtonBorderBrushCheckedPointerOver = "ToggleButtonBorderBrushCheckedPointerOver";
        public const string ToggleButtonBorderBrushCheckedPressed = "ToggleButtonBorderBrushCheckedPressed";
        public const string ToggleButtonBorderBrushCheckedDisabled = "ToggleButtonBorderBrushCheckedDisabled";

        /// <summary>
        /// A ToggleStrip item's text over its pressed and pointer-over fills, which with the AJut theme are the primary
        /// highlight's solid colors: the light text that reads on them, as on WinUI3, AppKit and Android. Unthemed the
        /// fills are faint washes, so it is the normal toggle text.
        /// </summary>
        public const string ToggleStripButton_HighlightForeground = "AJut_ToggleStripButton_HighlightForeground";

        /// <summary>
        /// The common border, which ToggleStrip draws its outline and separators with. Not ToggleButtonBorderBrush, which
        /// is a button's own border: the touch palettes take that off, while a strip keeps its outline and separators.
        /// </summary>
        public const string Brush_BorderCommon = "AJut_Brush_BorderCommon";

        // ===========[ Stock combo box keys (EnumComboBox) ]==================================
        public const string ComboBoxBackground = "ComboBoxBackground";
        public const string ComboBoxForeground = "ComboBoxForeground";

        // ===========[ Stock text keys (NumericEditor) ]=====================================
        public const string TextControlForeground = "TextControlForeground";
        public const string TextControlForegroundDisabled = "TextControlForegroundDisabled";

        /// <summary>The text box color, which NumericEditor's number sits in a well of, as WinUI3's TextBoxBackground does.</summary>
        public const string Brush_TextBoxBackground = "AJut_Brush_TextBoxBackground";

        // ===========[ AJut control keys ]===================================================
        public const string NumericEditor_NormalBorderBrush = "AJut_NumericEditor_NormalBorderBrush";
        public const string NumericEditor_FocusBorderBrush = "AJut_NumericEditor_FocusBorderBrush";
        public const string NumericEditor_ErrorBrush = "AJut_NumericEditor_ErrorBrush";

        public const string ColorEditIngressControl_NormalBorderBrush = "AJut_ColorEditIngressControl_NormalBorderBrush";
        public const string ColorEditIngressControl_HighlightBorderBrush = "AJut_ColorEditIngressControl_HighlightBorderBrush";

        /// <summary>
        /// GeometryButton's traced outline, at rest. The trace keys take the common borders rather than the button border
        /// keys, so a shape's outline (and a shape drawn as an outline alone) stays on touch, where the touch palettes
        /// take button borders off. Unthemed they match the stock button border keys.
        /// </summary>
        public const string GeometryButton_Trace = "AJut_GeometryButton_Trace";
        public const string GeometryButton_TracePointerOver = "AJut_GeometryButton_TracePointerOver";
        public const string GeometryButton_TracePressed = "AJut_GeometryButton_TracePressed";
        public const string GeometryButton_TraceDisabled = "AJut_GeometryButton_TraceDisabled";

        /// <summary>
        /// An AJutButton with IsSymbolColored: the look of WPF's symbol buttons. Only the content shows at rest; pointed at
        /// and pressed it fills with the primary highlight, and checked with the dark highlight. No border.
        /// </summary>
        public const string SymbolButton_Background = AJutThemeKeys.SymbolButton_Background;
        public const string SymbolButton_BackgroundPointerOver = AJutThemeKeys.SymbolButton_BackgroundPointerOver;
        public const string SymbolButton_BackgroundPressed = AJutThemeKeys.SymbolButton_BackgroundPressed;
        public const string SymbolButton_BackgroundDisabled = AJutThemeKeys.SymbolButton_BackgroundDisabled;
        public const string SymbolButton_Foreground = AJutThemeKeys.SymbolButton_Foreground;
        public const string SymbolButton_ForegroundPointerOver = AJutThemeKeys.SymbolButton_ForegroundPointerOver;
        public const string SymbolButton_ForegroundPressed = AJutThemeKeys.SymbolButton_ForegroundPressed;
        public const string SymbolButton_ForegroundDisabled = AJutThemeKeys.SymbolButton_ForegroundDisabled;
        public const string SymbolButton_BorderBrush = AJutThemeKeys.SymbolButton_BorderBrush;
        public const string SymbolButton_BackgroundChecked = AJutThemeKeys.SymbolButton_BackgroundChecked;
        public const string SymbolButton_BackgroundCheckedPointerOver = AJutThemeKeys.SymbolButton_BackgroundCheckedPointerOver;
        public const string SymbolButton_BackgroundCheckedPressed = AJutThemeKeys.SymbolButton_BackgroundCheckedPressed;
        public const string SymbolButton_BackgroundCheckedDisabled = AJutThemeKeys.SymbolButton_BackgroundCheckedDisabled;
        public const string SymbolButton_ForegroundChecked = AJutThemeKeys.SymbolButton_ForegroundChecked;
        public const string SymbolButton_ForegroundCheckedPointerOver = AJutThemeKeys.SymbolButton_ForegroundCheckedPointerOver;
        public const string SymbolButton_ForegroundCheckedPressed = AJutThemeKeys.SymbolButton_ForegroundCheckedPressed;
        public const string SymbolButton_ForegroundCheckedDisabled = AJutThemeKeys.SymbolButton_ForegroundCheckedDisabled;

        // ===========[ PageStack keys ]======================================================
        // UIKit only, as on AppKit, each aliased to its MobileLook.PageStack palette key while the theme is loaded. They
        // are keys of their own rather than the palette keys themselves because those are shared: the primary highlight
        // the current dot takes is also what EditableTextBlock's field tints with, and that has no unthemed default (it
        // follows the view's tint), which the current dot's would replace.

        /// <summary>A page button's fill, opaque, since the neighbor pages peek in under it</summary>
        public const string PageStack_ButtonBackground = "AJut_PageStack_ButtonBackground";

        /// <summary>A page button's chevron</summary>
        public const string PageStack_ButtonForeground = "AJut_PageStack_ButtonForeground";

        /// <summary>A page button's outline, which sets it apart from the page peeking in under it</summary>
        public const string PageStack_ButtonBorder = "AJut_PageStack_ButtonBorder";

        /// <summary>Every dot in the strip but the current page's, and the page count's text</summary>
        public const string PageStack_Dot = "AJut_PageStack_Dot";

        /// <summary>The current page's dot</summary>
        public const string PageStack_CurrentDot = "AJut_PageStack_CurrentDot";

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Registers every key above with its unthemed default. Runs once, from ThemedColors' static constructor;
        /// calling it again puts back any default a consumer has replaced.
        /// </summary>
        public static void RegisterAll ()
        {
            // 1. Buttons: a bordered system button
            ThemedColors.SetUnthemedDefault(ButtonBackground, UIColor.SecondarySystemFill);
            ThemedColors.SetUnthemedDefault(ButtonBackgroundPointerOver, UIColor.SystemFill);
            ThemedColors.SetUnthemedDefault(ButtonBackgroundPressed, UIColor.TertiarySystemFill);
            ThemedColors.SetUnthemedDefault(ButtonBackgroundDisabled, UIColor.QuaternarySystemFill);
            ThemedColors.SetUnthemedDefault(ButtonForeground, UIColor.Label);
            ThemedColors.SetUnthemedDefault(ButtonForegroundPointerOver, UIColor.Label);
            ThemedColors.SetUnthemedDefault(ButtonForegroundPressed, UIColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(ButtonForegroundDisabled, UIColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(ButtonBorderBrush, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ButtonBorderBrushPointerOver, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ButtonBorderBrushPressed, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ButtonBorderBrushDisabled, UIColor.QuaternarySystemFill);
            ThemedColors.SetUnthemedDefault(SystemAccentColor, null);

            // 2. Toggles: opaque, because a ToggleStrip's separators are its row showing through the gaps
            ThemedColors.SetUnthemedDefault(ToggleButtonBackground, UIColor.SecondarySystemBackground);
            ThemedColors.SetUnthemedDefault(ToggleButtonForeground, UIColor.Label);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundDisabled, UIColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(ToggleStripButton_HighlightForeground, UIColor.Label);
            ThemedColors.SetUnthemedDefault(Brush_BorderCommon, UIColor.Separator);

            // 3. Combo box
            ThemedColors.SetUnthemedDefault(ComboBoxBackground, UIColor.SecondarySystemFill);
            ThemedColors.SetUnthemedDefault(ComboBoxForeground, UIColor.Label);

            // 4. Text
            ThemedColors.SetUnthemedDefault(TextControlForeground, UIColor.Label);
            ThemedColors.SetUnthemedDefault(TextControlForegroundDisabled, UIColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(Brush_TextBoxBackground, UIColor.SystemBackground);

            // 5. NumericEditor and ColorEditIngressControl
            ThemedColors.SetUnthemedDefault(NumericEditor_NormalBorderBrush, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(NumericEditor_FocusBorderBrush, null);
            ThemedColors.SetUnthemedDefault(NumericEditor_ErrorBrush, UIColor.SystemRed);
            ThemedColors.SetUnthemedDefault(ColorEditIngressControl_NormalBorderBrush, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ColorEditIngressControl_HighlightBorderBrush, null);

            // 6. The MobileLook keys no other UIKit key above already covers: what NumericEditor's label, step glyphs,
            //  frame under a pointer and pressed step buttons (whose key the step hover shares), a Scroll ToggleStrip's end
            //  dots, a disabled ToggleStrip's outline and item text, and a pressed GeometryButton's outline fall back to
            //  with no theme loaded. The frame under a pointer is a lighter take on the focused border's tint, so the two
            //  read apart, as WinUI3's unthemed borders do.
            const float kUnthemedFramePointerOverAlpha = 0.6f;
            ThemedColors.SetUnthemedDefault(MobileLook.NumericEditor.Label, UIColor.Label);
            ThemedColors.SetUnthemedDefault(MobileLook.NumericEditor.StepGlyph, UIColor.Label);
            ThemedColors.SetUnthemedDefault(MobileLook.NumericEditor.FrameBorderPointerOver, UIColor.SystemBlue.ColorWithAlpha(kUnthemedFramePointerOverAlpha));
            ThemedColors.SetUnthemedDefault(MobileLook.NumericEditor.StepPressedFill, UIColor.SystemBlue);
            ThemedColors.SetUnthemedDefault(MobileLook.ToggleStrip.ScrollIndicator, UIColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(MobileLook.ToggleStrip.StripDisabledBorder, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(MobileLook.ToggleStrip.ItemDisabledText, UIColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(MobileLook.GeometryButton.PressedTrace, UIColor.SystemBlue);

            // 7. DateTimeEditIngressControl's own keys, unthemed in system colors as NumericEditor's are: the focused border
            //  and the pressed picker button take the tint (a null default), and the read only border falls back in code
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.FrameBorder, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.FrameBorderFocused, null);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.FrameBorderInvalid, UIColor.SystemRed);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.WellSurface, UIColor.SystemBackground);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.PlaceholderText, UIColor.PlaceholderText);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.WarningGlyph, UIColor.SystemRed);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.ButtonGlyph, UIColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.ButtonPointerOverFill, UIColor.SystemFill);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.ButtonPressedFill, null);
            ThemedColors.SetUnthemedDefault(MobileLook.DateTimeEditIngressControl.ButtonHighlightGlyph, UIColor.White);

            // 8. GeometryButton's trace, unthemed the same as the stock button borders above
            ThemedColors.SetUnthemedDefault(GeometryButton_Trace, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(GeometryButton_TracePointerOver, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(GeometryButton_TracePressed, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(GeometryButton_TraceDisabled, UIColor.QuaternarySystemFill);

            // 9. The rest of the stock toggle keys, which AJutToggleButton and PopupMenuButton draw: the bordered system
            //  button's colors for each state, and checked in the view's tint (null) with white text over it
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundPointerOver, UIColor.SystemFill);
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundPressed, UIColor.TertiarySystemFill);
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundDisabled, UIColor.QuaternarySystemFill);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundPointerOver, UIColor.Label);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundPressed, UIColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrush, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushPointerOver, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushPressed, UIColor.Separator);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushDisabled, UIColor.QuaternarySystemFill);
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundChecked, null);
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundCheckedPointerOver, null);
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundCheckedPressed, null);
            ThemedColors.SetUnthemedDefault(ToggleButtonBackgroundCheckedDisabled, UIColor.SystemFill);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundChecked, UIColor.White);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundCheckedPointerOver, UIColor.White);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundCheckedPressed, UIColor.White);
            ThemedColors.SetUnthemedDefault(ToggleButtonForegroundCheckedDisabled, UIColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushChecked, null);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushCheckedPointerOver, null);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushCheckedPressed, null);
            ThemedColors.SetUnthemedDefault(ToggleButtonBorderBrushCheckedDisabled, UIColor.QuaternarySystemFill);

            // 10. Symbol colored buttons. Only the content shows at rest; the system blue fills it pointed at and pressed,
            //  and a lighter take on it while checked, with white text over it. Disabled, it fades.
            const float kSymbolPressedAlpha = 0.85f;
            const float kSymbolCheckedAlpha = 0.7f;
            const float kSymbolCheckedDisabledAlpha = 0.25f;
            UIColor symbolChecked = UIColor.SystemBlue.ColorWithAlpha(kSymbolCheckedAlpha);
            ThemedColors.SetUnthemedDefault(SymbolButton_Background, UIColor.Clear);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundPointerOver, UIColor.SystemBlue);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundPressed, UIColor.SystemBlue.ColorWithAlpha(kSymbolPressedAlpha));
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundDisabled, UIColor.Clear);
            ThemedColors.SetUnthemedDefault(SymbolButton_Foreground, UIColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundPointerOver, UIColor.White);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundPressed, UIColor.White);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundDisabled, UIColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(SymbolButton_BorderBrush, UIColor.Clear);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundChecked, symbolChecked);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundCheckedPointerOver, symbolChecked);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundCheckedPressed, symbolChecked);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundCheckedDisabled, UIColor.SystemBlue.ColorWithAlpha(kSymbolCheckedDisabledAlpha));
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundChecked, UIColor.White);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundCheckedPointerOver, UIColor.White);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundCheckedPressed, UIColor.White);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundCheckedDisabled, UIColor.TertiaryLabel);

            // 11. PageStack: unthemed, AppKit's choices, the page buttons on the page's own background with a secondary
            //  chevron, the dots a secondary label with the current one a full label
            RegisterAliased(PageStack_ButtonBackground, UIColor.SystemBackground, MobileLook.PageStack.ButtonBackground);
            RegisterAliased(PageStack_ButtonForeground, UIColor.SecondaryLabel, MobileLook.PageStack.ButtonForeground);
            RegisterAliased(PageStack_ButtonBorder, UIColor.Separator, MobileLook.PageStack.ButtonBorder);
            RegisterAliased(PageStack_Dot, UIColor.SecondaryLabel, MobileLook.PageStack.Dot);
            RegisterAliased(PageStack_CurrentDot, UIColor.Label, MobileLook.PageStack.CurrentDot);
        }

        // A UIKit only key: its unthemed default, and the palette key it takes while the theme is loaded
        private static void RegisterAliased (string key, UIColor unthemedDefault, string paletteKey)
        {
            ThemedColors.SetUnthemedDefault(key, unthemedDefault);
            ThemedColors.SetThemedAlias(key, paletteKey);
        }
    }
}
