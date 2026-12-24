namespace AJut.UX.Theming
{
    using AJut.UX.Helpers;

    /// <summary>
    /// What each themed color key AJut's GTK controls draw with shows when no AJut theme is loaded. The keys themselves are
    /// AJut.UX's (<see cref="AJutButtonKeys"/>, <see cref="AJutThemeKeys"/>, the stock WinUI3 names, and MobileLook's), so a
    /// key means the same on every stack.
    /// </summary>
    /// <remarks>
    /// The values are GTK's own built in theme's, light and dark, read from its Default-light.css and Default-dark.css (GTK
    /// 4.22; <c>gresource extract libgtk-4.so.1 /org/gtk/libgtk/theme/Default/Default-light.css</c>). They are written in
    /// rather than read from the running theme, so a control looks the same whatever theme the desktop has. Where GTK draws a
    /// slight gradient, the value is the color most of it is.
    /// </remarks>
    internal static class ThemedColorKeys
    {
        /// <summary>The divider between split panes. WinUI3 has it as the GridSplitter's background.</summary>
        public const string Splitter_Divider = "AJut_ThemedSplitView_DividerBrush";

        /// <summary>The border around an AutoGrid given a BorderThickness: the common border color, as WPF's other borders take</summary>
        public const string AutoGrid_Border = "AJut_AutoGrid_BorderBrush";

        // BusyWait. WinUI3 has none, so these are named as AppKit's are.
        /// <summary>The spinner and the text, inline</summary>
        public const string BusyWait_Foreground = "AJut_BusyWait_Foreground";

        /// <summary>An overlay's fill over everything under it, while it spins</summary>
        public const string BusyWait_OverlayBackground = "AJut_BusyWait_OverlayBackground";

        /// <summary>An overlay's spinner and text</summary>
        public const string BusyWait_OverlayForeground = "AJut_BusyWait_OverlayForeground";

        // EditableTextBlock's well, also named as AppKit's is. Its text is GTK's own, and colored by StockWidgetTheme.
        /// <summary>The well the text sits in while it is edited</summary>
        public const string EditableTextBlock_FieldBackground = "AJut_EditableTextBlock_FieldBackground";

        /// <summary>The well's outline</summary>
        public const string EditableTextBlock_FieldBorder = "AJut_EditableTextBlock_FieldBorder";

        // AJutToolbar, named as AppKit's are
        /// <summary>The bar's fill, themed only</summary>
        public const string AJutToolbar_Surface = "AJut_AJutToolbar_Surface";

        /// <summary>The bar's outline, themed only</summary>
        public const string AJutToolbar_Border = "AJut_AJutToolbar_Border";

        /// <summary>The line a separator draws across the bar</summary>
        public const string AJutToolbar_Separator = "AJut_AJutToolbar_Separator";

        // BumpStack, named as AppKit's are. WinUI3 sets these by style.
        /// <summary>A bump button's fill, opaque, since content scrolls under it</summary>
        public const string BumpStack_ButtonBackground = "AJut_BumpStack_ButtonBackground";

        /// <summary>A bump button's chevron</summary>
        public const string BumpStack_ButtonForeground = "AJut_BumpStack_ButtonForeground";

        /// <summary>A bump button's outline, which sets it apart from what scrolls under it</summary>
        public const string BumpStack_ButtonBorder = "AJut_BumpStack_ButtonBorder";

        // PageStack, named as AppKit's are. WinUI3 sets these by style. Its progression buttons have AJutButton's keys.
        /// <summary>Every dot but the current page's, and the page count</summary>
        public const string PageStack_Dot = "AJut_PageStack_Dot";

        /// <summary>The current page's dot</summary>
        public const string PageStack_CurrentDot = "AJut_PageStack_CurrentDot";

        // The parts of a docked panel WinUI3 colors by style rather than by a key of their own
        public const string DockZone_PanelBackground = "AJut_DockZone_PanelBackground";
        public const string DockZone_PanelBorder = "AJut_DockZone_PanelBorderBrush";
        public const string DockZone_HeaderBackground = "AJut_DockZone_HeaderBackground";
        public const string DockZone_HeaderForeground = "AJut_DockZone_HeaderForeground";
        public const string DockZone_HeaderFocusedBackground = "AJut_DockZone_HeaderFocusedBackground";
        public const string DockZone_HeaderFocusedForeground = "AJut_DockZone_HeaderFocusedForeground";
        public const string DockZone_TabBackground = "AJut_DockZone_TabBackground";
        public const string DockZone_SelectedTabBackground = "AJut_DockZone_SelectedTabBackground";
        public const string DockZone_TabPointerOverBackground = "AJut_DockZone_TabPointerOverBackground";
        public const string DockTabScrollButton_Glyph = "AJut_DockTabScrollButton_Glyph";

        // Palette colors a control draws with that have no name of the control's own
        public const string kListBackground = "AJut_Brush_ListBackground";
        public const string kListBorder = "AJut_Brush_ListBorder";
        public const string kSymbolForeground = "AJut_Brush_SymbolForeground";

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Registers every key's unthemed default with <see cref="ThemedColors"/>. Runs once, from ThemedColors' static constructor.</summary>
        public static void RegisterAll ()
        {
            // 1. Buttons, and toggles while unchecked: GTK draws the two the same
            foreach (string kind in new[] { "Button", "ToggleButton" })
            {
                Register(kind + "Background", 0xFFFBFAFA, 0xFF3A3A3A);
                Register(kind + "BackgroundPointerOver", 0xFFE8E6E3, 0xFF323232);
                Register(kind + "BackgroundPressed", 0xFFDAD6D2, 0xFF232323);
                Register(kind + "BackgroundDisabled", 0xFFFAF9F8, 0xFF323232);
                Register(kind + "Foreground", 0xFF2E3436, 0xFFEEEEEC);
                Register(kind + "ForegroundPointerOver", 0xFF2E3436, 0xFFEEEEEC);
                Register(kind + "ForegroundPressed", 0xFF2E3436, 0xFFEEEEEC);
                Register(kind + "ForegroundDisabled", 0xFF929595, 0xFF919190);
                Register(kind + "BorderBrush", 0xFFCDC7C2, 0xFF1B1B1B);
                Register(kind + "BorderBrushPointerOver", 0xFFCDC7C2, 0xFF1B1B1B);
                Register(kind + "BorderBrushPressed", 0xFFCDC7C2, 0xFF1B1B1B);
                Register(kind + "BorderBrushDisabled", 0xFFD5D0CC, 0xFF202020);
            }

            // 2. Toggles while checked
            Register("ToggleButtonBackgroundChecked", 0xFFDAD6D2, 0xFF232323);
            Register("ToggleButtonBackgroundCheckedPointerOver", 0xFFD1CCC7, 0xFF1B1B1B);
            Register("ToggleButtonBackgroundCheckedPressed", 0xFFC8C2BC, 0xFF161616);
            Register("ToggleButtonBackgroundCheckedDisabled", 0xFFE9E9E3, 0xFF2E2E2E);
            Register("ToggleButtonForegroundChecked", 0xFF2E3436, 0xFFEEEEEC);
            Register("ToggleButtonForegroundCheckedPointerOver", 0xFF2E3436, 0xFFEEEEEC);
            Register("ToggleButtonForegroundCheckedPressed", 0xFF2E3436, 0xFFEEEEEC);
            Register("ToggleButtonForegroundCheckedDisabled", 0xFF929595, 0xFF919190);
            Register("ToggleButtonBorderBrushChecked", 0xFFCDC7C2, 0xFF1B1B1B);
            Register("ToggleButtonBorderBrushCheckedPointerOver", 0xFFCDC7C2, 0xFF1B1B1B);
            Register("ToggleButtonBorderBrushCheckedPressed", 0xFFCDC7C2, 0xFF1B1B1B);
            Register("ToggleButtonBorderBrushCheckedDisabled", 0xFFD5D0CC, 0xFF202020);

            // 3. The outline of a button with a custom shape: the border of a stock one
            Register(AJutThemeKeys.GeometryButton_Trace, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.GeometryButton_TracePointerOver, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.GeometryButton_TracePressed, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.GeometryButton_TraceDisabled, 0xFFD5D0CC, 0xFF202020);

            // 4. The symbol look: GTK's flat button, which has no surface until it is pointed at, pressed or checked
            Register(AJutThemeKeys.SymbolButton_Background, 0x00FFFFFF, 0x00FFFFFF);
            Register(AJutThemeKeys.SymbolButton_BackgroundPointerOver, 0xFFE8E6E3, 0xFF323232);
            Register(AJutThemeKeys.SymbolButton_BackgroundPressed, 0xFFDAD6D2, 0xFF232323);
            Register(AJutThemeKeys.SymbolButton_BackgroundDisabled, 0x00FFFFFF, 0x00FFFFFF);
            Register(AJutThemeKeys.SymbolButton_Foreground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.SymbolButton_ForegroundPointerOver, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.SymbolButton_ForegroundPressed, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.SymbolButton_ForegroundDisabled, 0xFF929595, 0xFF919190);
            Register(AJutThemeKeys.SymbolButton_BorderBrush, 0x00FFFFFF, 0x00FFFFFF);
            Register(AJutThemeKeys.SymbolButton_BackgroundChecked, 0xFFDAD6D2, 0xFF232323);
            Register(AJutThemeKeys.SymbolButton_BackgroundCheckedPointerOver, 0xFFD1CCC7, 0xFF1B1B1B);
            Register(AJutThemeKeys.SymbolButton_BackgroundCheckedPressed, 0xFFC8C2BC, 0xFF161616);
            Register(AJutThemeKeys.SymbolButton_BackgroundCheckedDisabled, 0xFFE9E9E3, 0xFF2E2E2E);
            Register(AJutThemeKeys.SymbolButton_ForegroundChecked, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.SymbolButton_ForegroundCheckedPointerOver, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.SymbolButton_ForegroundCheckedPressed, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.SymbolButton_ForegroundCheckedDisabled, 0xFF929595, 0xFF919190);

            // 5. The accent, and the keyboard focus rectangle
            Register("SystemAccentColor", 0xFF3584E4, 0xFF3584E4);
            Register(MobileLook.FocusVisual.Stroke, 0xFF3584E4, 0xFF3584E4);

            // 6. Split panes: the separator of GTK's own split view
            RegisterWithAlias(Splitter_Divider, 0xFFCDC7C2, 0xFF1B1B1B, "AJut_Brush_BorderCommon");

            // 7. Docking: GTK's window color for a panel, its header bar color for the parts around it, and its selection for the one in use
            Register(AJutThemeKeys.DockZone_EmptyBackground, 0xFFEDEBE9, 0xFF303030);
            Register(AJutThemeKeys.DockZone_EmptyBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockZone_EmptyForeground, 0xFF2E3436, 0xFFEEEEEC);
            RegisterWithAlias(DockZone_PanelBackground, 0xFFF6F5F4, 0xFF353535, "AJut_Brush_PanelBackground");
            RegisterWithAlias(DockZone_PanelBorder, 0xFFCDC7C2, 0xFF1B1B1B, "AJut_Brush_PanelBorder");
            RegisterWithAlias(DockZone_HeaderBackground, 0xFFE1DEDB, 0xFF2B2B2B, "AJut_Brush_NavigationPanelBackground");
            RegisterWithAlias(DockZone_HeaderForeground, 0xFF2E3436, 0xFFEEEEEC, "AJut_Brush_NormalText");
            RegisterWithAlias(DockZone_HeaderFocusedBackground, 0xFF3584E4, 0xFF15539E, "AJut_Brush_PrimaryHighlightDark");
            RegisterWithAlias(DockZone_HeaderFocusedForeground, 0xFFFFFFFF, 0xFFFFFFFF, "AJut_Brush_HighContrastText");
            RegisterWithAlias(DockZone_TabBackground, 0xFFE1DEDB, 0xFF2B2B2B, "AJut_Brush_NavigationPanelBackground");
            RegisterWithAlias(DockZone_SelectedTabBackground, 0xFFF6F5F4, 0xFF353535, "AJut_Brush_PanelBackground");
            RegisterWithAlias(DockZone_TabPointerOverBackground, 0x403584E4, 0x403584E4, "AJut_Brush_PrimaryHighlightDesat");
            Register(AJutThemeKeys.DockZone_DragInsertLineBrush, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.DockZone_DragGhostBackground, 0xFFF6F5F4, 0xFF353535);
            Register(AJutThemeKeys.DockZone_DragGhostBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            RegisterWithAlias(DockTabScrollButton_Glyph, 0xFF2E3436, 0xFFEEEEEC, "AJut_Brush_NormalText");
            Register(AJutThemeKeys.DockTabScrollButton_HoverBackground, 0x1A000000, 0x1AFFFFFF);
            Register(AJutThemeKeys.DockTabScrollButton_PressedBackground, 0x33000000, 0x33FFFFFF);
            Register(AJutThemeKeys.DockCloseButton_HoverBackground, 0x1A000000, 0x1AFFFFFF);
            Register(AJutThemeKeys.DockCloseButton_PressedBackground, 0x33000000, 0x33FFFFFF);
            Register(AJutThemeKeys.DockDropInsertionDriverWidget_BorderIdleBrush, 0xFF929595, 0xFF919190);
            Register(AJutThemeKeys.DockDropInsertionDriverWidget_BackgroundIdleBrush, 0xFFFFFFFF, 0xFF2D2D2D);
            Register(AJutThemeKeys.DockDropInsertionDriverWidget_GlyphIdleBrush, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockDropInsertionDriverWidget_BorderEngagedBrush, 0xFF1B6ACB, 0xFF3584E4);
            Register(AJutThemeKeys.DockDropInsertionDriverWidget_BackgroundEngagedBrush, 0xFF3584E4, 0xFF15539E);
            Register(AJutThemeKeys.DockDropInsertionDriverWidget_GlyphEngagedBrush, 0xFFFFFFFF, 0xFFFFFFFF);

            // 8. The docking toolbar: GTK's window color behind stock buttons and toggles
            Register(AJutThemeKeys.DockPanelToolbar_NormalBackground, 0xFFF6F5F4, 0xFF353535);
            Register(AJutThemeKeys.DockPanelToolbar_NormalBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelAddButton_NormalBackground, 0xFFFBFAFA, 0xFF3A3A3A);
            Register(AJutThemeKeys.DockPanelAddButton_NormalBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelAddButton_NormalForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockPanelAddButton_PointerOverBackground, 0xFFE8E6E3, 0xFF323232);
            Register(AJutThemeKeys.DockPanelAddButton_PressedBackground, 0xFFDAD6D2, 0xFF232323);
            Register(AJutThemeKeys.DockPanelAddButton_PressedForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockPanelAddButton_PlusOverlayForeground, 0xFF1B6ACB, 0xFF3584E4);
            Register(AJutThemeKeys.DockPanelToggleButton_NormalBackground, 0xFFFBFAFA, 0xFF3A3A3A);
            Register(AJutThemeKeys.DockPanelToggleButton_NormalBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelToggleButton_NormalForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockPanelToggleButton_PointerOverBackground, 0xFFE8E6E3, 0xFF323232);
            Register(AJutThemeKeys.DockPanelToggleButton_PressedBackground, 0xFFDAD6D2, 0xFF232323);
            Register(AJutThemeKeys.DockPanelToggleButton_PressedForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedBackground, 0xFFDAD6D2, 0xFF232323);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedPointerOverBackground, 0xFFD1CCC7, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedPointerOverBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedPointerOverForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedPressedBackground, 0xFFC8C2BC, 0xFF161616);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedPressedBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DockPanelToggleButton_CheckedPressedForeground, 0xFF2E3436, 0xFFEEEEEC);

            // 9. ToggleStrip: GTK's linked toggle buttons. The surface, outline and text keys are the palette's common ones.
            Register(MobileLook.ToggleStrip.StripSurface, 0xFFFBFAFA, 0xFF3A3A3A);
            Register(MobileLook.ToggleStrip.StripBorder, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(MobileLook.ToggleStrip.StripDisabledSurface, 0xFFFAF9F8, 0xFF323232);
            Register(MobileLook.ToggleStrip.ItemText, 0xFF2E3436, 0xFFEEEEEC);
            Register(MobileLook.ToggleStrip.ItemHighlightText, 0xFF2E3436, 0xFFEEEEEC);
            Register(MobileLook.ToggleStrip.ItemDisabledText, 0xFF929595, 0xFF919190);
            Register(MobileLook.ToggleStrip.ItemPointerOverFill, 0xFFE8E6E3, 0xFF323232);
            Register(MobileLook.ToggleStrip.ItemPressedFill, 0xFFDAD6D2, 0xFF232323);
            Register(MobileLook.ToggleStrip.ItemSelectedFill, 0xFFDAD6D2, 0xFF232323);
            Register(MobileLook.ToggleStrip.ItemSelectedPointerOverFill, 0xFFD1CCC7, 0xFF1B1B1B);
            Register(MobileLook.ToggleStrip.ItemSelectedPressedFill, 0xFFC8C2BC, 0xFF161616);
            Register(MobileLook.ToggleStrip.ItemSelectedDisabledFill, 0xFFE9E9E3, 0xFF2E2E2E);

            // 10. FlatTreeListView. GTK fills a selected row with the accent and turns its text white, which a row holding any widget
            //  can't do for it, so here the fill is a tint of the accent that text of either color can be read on.
            Register(kListBackground, 0xFFFFFFFF, 0xFF2D2D2D);
            Register(kListBorder, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(kSymbolForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(MobileLook.FlatTreeList.ExpanderGlyphDisabled, 0xFF929595, 0xFF919190);
            Register(AJutThemeKeys.FlatTreeItemRow_ExpanderGlyphPointerOverForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.FlatTreeItemRow_ExpanderPointerOverBackground, 0xFFE8E6E3, 0xFF323232);
            Register(AJutThemeKeys.FlatTreeItemRow_ExpanderPressedBackground, 0xFFDAD6D2, 0xFF232323);
            Register(AJutThemeKeys.FlatTree_SelectionBrush, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.FlatTree_SelectionBrushUnfocused, 0xFF929595, 0xFF919190);
            Register(AJutThemeKeys.FlatTree_SelectionPointerOverBrush, 0xFF1B6ACB, 0xFF62A0EA);
            Register(AJutThemeKeys.FlatTree_SelectionBackground, 0x333584E4, 0x4D3584E4);
            Register(AJutThemeKeys.FlatTree_HoverBackground, 0x0F2E3436, 0x0FEEEEEC);
            Register(AJutThemeKeys.FlatTree_HoverBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.FlatTree_DragInsertionLine, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.FlatTree_DragParentConnector, 0x803584E4, 0x803584E4);
            Register(AJutThemeKeys.FlatTree_DragTargetHighlight, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.FlatTree_DragGhostBackground, 0xFFFBFAFA, 0xFF3A3A3A);
            Register(AJutThemeKeys.FlatTree_DragGhostBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.FlatTree_DragGhostForeground, 0xFF2E3436, 0xFFEEEEEC);

            // 11. NumericEditor: GTK's entry, in the frame of a button. The surfaces and the # have ToggleStrip's keys.
            Register(MobileLook.NumericEditor.WellSurface, 0xFFFFFFFF, 0xFF2D2D2D);
            Register(MobileLook.NumericEditor.FrameBorder, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(MobileLook.NumericEditor.FrameBorderFocused, 0xFF3584E4, 0xFF3584E4);
            Register(MobileLook.NumericEditor.FrameBorderPointerOver, 0xFF99C1F1, 0xFF62A0EA);
            Register(MobileLook.NumericEditor.FrameBorderError, 0xFFCC0000, 0xFFCC0000);
            Register(MobileLook.NumericEditor.FrameBorderDisabled, 0xFFD5D0CC, 0xFF202020);
            Register(MobileLook.NumericEditor.Label, 0xFF2E3436, 0xFFEEEEEC);
            Register(MobileLook.NumericEditor.ReadOnlyText, 0xFF929595, 0xFF919190);
            Register(AJutThemeKeys.NumericEditor_IncreasePointerOverBackground, 0x993584E4, 0x993584E4);
            Register(AJutThemeKeys.NumericEditor_DecreasePointerOverBackground, 0x993584E4, 0x993584E4);

            // 12. PropertyGrid. The shade over a nullable with no value is GTK's window color, for the text on it to be read on.
            Register(AJutThemeKeys.PropertyGridItemRow_SelectionBorderBrush, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.PropertyGrid_LabelSplitterBrush, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.NullableEditor_OverlayBackground, 0xCCF6F5F4, 0xCC353535);

            // 13. PopupMenuButton's chevron. The button itself is a toggle.
            Register(AJutThemeKeys.PopupMenuButton_ChevronForeground, 0xFF2E3436, 0xFFEEEEEC);

            // 14. ColorEditIngressControl: the border of a button, and the accent while its dialog is open
            Register(AJutThemeKeys.ColorEditIngressControl_NormalBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.ColorEditIngressControl_HighlightBorderBrush, 0xFF3584E4, 0xFF3584E4);

            // 15. PathSelectionControl: NumericEditor's frame and well, whose surface, error, and disabled keys it takes. A lit button is the
            //  accent, and pressed the shade GTK's own accent button goes to, with the text that reads on both.
            Register(AJutThemeKeys.PathSelectionControl_NormalBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.PathSelectionControl_FocusedBorderBrush, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.PathSelectionControl_FocusedTextBoxBackgroundBrush, 0xFFFFFFFF, 0xFF2D2D2D);
            Register(AJutThemeKeys.PathSelectionControl_WarningIconForeground, 0xFFCC0000, 0xFFCC0000);
            Register(AJutThemeKeys.PathSelectionControl_ButtonIconForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.PathSelectionControl_ButtonPointerOverBackground, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.PathSelectionControl_ButtonPressedBackground, 0xFF1961B9, 0xFF1961B9);
            Register(AJutThemeKeys.PathSelectionControl_ButtonHighlightForeground, 0xFFFFFFFF, 0xFFFFFFFF);

            // 16. AutoGrid. Its resizers have the split panes' divider key.
            RegisterWithAlias(AutoGrid_Border, 0xFFCDC7C2, 0xFF1B1B1B, "AJut_Brush_BorderCommon");

            // 17. DateTimeEditIngressControl: as PathSelectionControl, whose frame it shares
            Register(AJutThemeKeys.DateTimeEditIngressControl_NormalBorderBrush, 0xFFCDC7C2, 0xFF1B1B1B);
            Register(AJutThemeKeys.DateTimeEditIngressControl_FocusedBorderBrush, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.DateTimeEditIngressControl_InvalidBorderBrush, 0xFFCC0000, 0xFFCC0000);
            Register(AJutThemeKeys.DateTimeEditIngressControl_FocusedTextBoxBackgroundBrush, 0xFFFFFFFF, 0xFF2D2D2D);
            Register(AJutThemeKeys.DateTimeEditIngressControl_WarningIconForeground, 0xFFCC0000, 0xFFCC0000);
            Register(AJutThemeKeys.DateTimeEditIngressControl_ButtonIconForeground, 0xFF2E3436, 0xFFEEEEEC);
            Register(AJutThemeKeys.DateTimeEditIngressControl_ButtonPointerOverBackground, 0xFF3584E4, 0xFF3584E4);
            Register(AJutThemeKeys.DateTimeEditIngressControl_ButtonPressedBackground, 0xFF1961B9, 0xFF1961B9);
            Register(AJutThemeKeys.DateTimeEditIngressControl_ButtonHighlightForeground, 0xFFFFFFFF, 0xFFFFFFFF);

            // 18. BusyWait. The overlay is WPF's unthemed one, a dark fill under light text, light or dark. GTK has no color for one.
            RegisterWithAlias(BusyWait_Foreground, 0xFF2E3436, 0xFFEEEEEC, MobileLook.BusyWait.Foreground);
            RegisterWithAlias(BusyWait_OverlayBackground, 0xBF000000, 0xBF000000, MobileLook.BusyWait.OverlayBackground);
            RegisterWithAlias(BusyWait_OverlayForeground, 0xFFDDDDDD, 0xFFDDDDDD, MobileLook.BusyWait.OverlayForeground);

            // 19. EditableTextBlock's well: GTK's text entry with the keyboard in it
            RegisterWithAlias(EditableTextBlock_FieldBackground, 0xFFFFFFFF, 0xFF2D2D2D, MobileLook.EditableTextBlock.FieldBackground);
            RegisterWithAlias(EditableTextBlock_FieldBorder, 0xFF3584E4, 0xFF3584E4, "TextControlBorderBrushFocused");

            // 20. AJutToolbar, which draws nothing of its own unthemed, and the line between its groups. Its items have the symbol button's keys.
            RegisterWithAlias(AJutToolbar_Surface, 0x00FFFFFF, 0x00FFFFFF, MobileLook.AJutToolbar.Surface);
            RegisterWithAlias(AJutToolbar_Border, 0x00FFFFFF, 0x00FFFFFF, MobileLook.AJutToolbar.Border);
            RegisterWithAlias(AJutToolbar_Separator, 0xFFCDC7C2, 0xFF1B1B1B, MobileLook.AJutToolbar.Separator);

            // 21. BumpStack's buttons: GTK's window color, with a stock button's border
            RegisterWithAlias(BumpStack_ButtonBackground, 0xFFF6F5F4, 0xFF353535, "AJut_Brush_ControlBackground");
            RegisterWithAlias(BumpStack_ButtonForeground, 0xFF2E3436, 0xFFEEEEEC, "AJut_Brush_SymbolForeground");
            RegisterWithAlias(BumpStack_ButtonBorder, 0xFFCDC7C2, 0xFF1B1B1B, "AJut_Brush_ButtonBorder");

            // 22. PageStack: GTK's faded text, and the accent for the current page's dot
            RegisterWithAlias(PageStack_Dot, 0xFF929595, 0xFF919190, MobileLook.PageStack.Dot);
            RegisterWithAlias(PageStack_CurrentDot, 0xFF3584E4, 0xFF3584E4, MobileLook.PageStack.CurrentDot);
        }

        // ===========[ Helper Methods ]===================================
        private static void Register (string key, uint light, uint dark) => ThemedColors.RegisterUnthemedDefault(key, _Unpack(light), _Unpack(dark));

        // For a key the palettes don't hold: themed, it shows what another key does
        private static void RegisterWithAlias (string key, uint light, uint dark, string paletteKey)
        {
            Register(key, light, dark);
            ThemedColors.SetThemedAlias(key, paletteKey);
        }

        private static ColorArgb _Unpack (uint argb) => new ColorArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
    }
}
