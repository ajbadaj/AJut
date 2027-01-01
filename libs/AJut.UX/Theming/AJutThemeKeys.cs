namespace AJut.UX.Theming
{
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using static AJut.UX.Theming.AJutThemeEntry;

    /// <summary>
    /// The themed color keys AJut's controls paint with, named the WinUI3 way (AJut_&lt;Control&gt;_&lt;Concept&gt;) so a
    /// key means the same thing on every stack, and what each one aliases in the AJut theme. A toolkit package
    /// registers its own unthemed default per key; with the AJut theme loaded, <see cref="AJutPalette"/> resolves the
    /// key through the alias here to the theme's value.
    /// </summary>
    /// <remarks>
    /// The aliases mirror three files in AJut.UX.WinUI3's Resources folder, which stay the source of truth and which the
    /// palette test checks this against: AJutThemeMapAliasing.xaml (the control keys), AJut.UX_Overrides.xaml (the
    /// ThemedWindowRootControl brushes, keyed here as AJut_ThemedWindowRootControl_&lt;Property&gt; from the style setter
    /// each one comes from), and SystemColorAliasing.xaml (the stock control keys the AJut theme overrides, such as
    /// ButtonBackground, which have no constants here since they are not AJut's names).
    /// </remarks>
    public static class AJutThemeKeys
    {
        public const string DockDropInsertionDriverWidget_BorderIdleBrush = "AJut_DockDropInsertionDriverWidget_BorderIdleBrush";
        public const string DockDropInsertionDriverWidget_BackgroundIdleBrush = "AJut_DockDropInsertionDriverWidget_BackgroundIdleBrush";
        public const string DockDropInsertionDriverWidget_GlyphIdleBrush = "AJut_DockDropInsertionDriverWidget_GlyphIdleBrush";
        public const string DockDropInsertionDriverWidget_BorderEngagedBrush = "AJut_DockDropInsertionDriverWidget_BorderEngagedBrush";
        public const string DockDropInsertionDriverWidget_BackgroundEngagedBrush = "AJut_DockDropInsertionDriverWidget_BackgroundEngagedBrush";
        public const string DockDropInsertionDriverWidget_GlyphEngagedBrush = "AJut_DockDropInsertionDriverWidget_GlyphEngagedBrush";

        public const string DockTearoffContainerPanel_TitleBarBackground = "AJut_DockTearoffContainerPanel_TitleBarBackground";
        public const string DockTearoffContainerPanel_TitleBarForeground = "AJut_DockTearoffContainerPanel_TitleBarForeground";
        public const string DockTearoffContainerPanel_CloseButtonHoverBackground = "AJut_DockTearoffContainerPanel_CloseButtonHoverBackground";
        public const string DockTearoffContainerPanel_CloseButtonPressedBackground = "AJut_DockTearoffContainerPanel_CloseButtonPressedBackground";

        public const string PropertyGridItemRow_LabelForeground = "AJut_PropertyGridItemRow_LabelForeground";
        public const string PropertyGridItemRow_SelectionBorderBrush = "AJut_PropertyGridItemRow_SelectionBorderBrush";
        public const string PropertyGridItemRow_HoverBackground = "AJut_PropertyGridItemRow_HoverBackground";
        public const string PropertyGridItemRow_HoverBorderBrush = "AJut_PropertyGridItemRow_HoverBorderBrush";
        public const string PropertyGrid_LabelSplitterBrush = "AJut_PropertyGrid_LabelSplitterBrush";

        public const string PopupMenuButton_ChevronForeground = "AJut_PopupMenuButton_ChevronForeground";

        public const string PathSelectionControl_NormalBorderBrush = "AJut_PathSelectionControl_NormalBorderBrush";
        public const string PathSelectionControl_FocusedBorderBrush = "AJut_PathSelectionControl_FocusedBorderBrush";
        public const string PathSelectionControl_WarningIconForeground = "AJut_PathSelectionControl_WarningIconForeground";
        public const string PathSelectionControl_ButtonBorderBrush = "AJut_PathSelectionControl_ButtonBorderBrush";
        public const string PathSelectionControl_ButtonIconForeground = "AJut_PathSelectionControl_ButtonIconForeground";
        public const string PathSelectionControl_ButtonPointerOverBackground = "AJut_PathSelectionControl_ButtonPointerOverBackground";
        public const string PathSelectionControl_ButtonPressedBackground = "AJut_PathSelectionControl_ButtonPressedBackground";
        public const string PathSelectionControl_ButtonHighlightForeground = "AJut_PathSelectionControl_ButtonHighlightForeground";
        public const string PathSelectionControl_FocusedTextBoxBackgroundBrush = "AJut_PathSelectionControl_FocusedTextBoxBackgroundBrush";

        public const string DateTimeEditIngressControl_NormalBorderBrush = "AJut_DateTimeEditIngressControl_NormalBorderBrush";
        public const string DateTimeEditIngressControl_FocusedBorderBrush = "AJut_DateTimeEditIngressControl_FocusedBorderBrush";
        public const string DateTimeEditIngressControl_InvalidBorderBrush = "AJut_DateTimeEditIngressControl_InvalidBorderBrush";
        public const string DateTimeEditIngressControl_WarningIconForeground = "AJut_DateTimeEditIngressControl_WarningIconForeground";
        public const string DateTimeEditIngressControl_ButtonIconForeground = "AJut_DateTimeEditIngressControl_ButtonIconForeground";
        public const string DateTimeEditIngressControl_ButtonPointerOverBackground = "AJut_DateTimeEditIngressControl_ButtonPointerOverBackground";
        public const string DateTimeEditIngressControl_ButtonPressedBackground = "AJut_DateTimeEditIngressControl_ButtonPressedBackground";
        public const string DateTimeEditIngressControl_ButtonHighlightForeground = "AJut_DateTimeEditIngressControl_ButtonHighlightForeground";
        public const string DateTimeEditIngressControl_FocusedTextBoxBackgroundBrush = "AJut_DateTimeEditIngressControl_FocusedTextBoxBackgroundBrush";

        public const string FlatTreeItemRow_ExpanderPointerOverBackground = "AJut_FlatTreeItemRow_ExpanderPointerOverBackground";
        public const string FlatTreeItemRow_ExpanderPressedBackground = "AJut_FlatTreeItemRow_ExpanderPressedBackground";

        /// <summary>The expand and collapse chevron under the pointer and pressed: lighter than at rest, over its box's fill</summary>
        public const string FlatTreeItemRow_ExpanderGlyphPointerOverForeground = "AJut_FlatTreeItemRow_ExpanderGlyphPointerOverForeground";

        public const string FlatTree_DragInsertionLine = "AJut_FlatTree_DragInsertionLine";
        public const string FlatTree_DragParentConnector = "AJut_FlatTree_DragParentConnector";
        public const string FlatTree_DragTargetHighlight = "AJut_FlatTree_DragTargetHighlight";
        public const string FlatTree_DragGhostBackground = "AJut_FlatTree_DragGhostBackground";
        public const string FlatTree_DragGhostBorderBrush = "AJut_FlatTree_DragGhostBorderBrush";
        public const string FlatTree_DragGhostForeground = "AJut_FlatTree_DragGhostForeground";
        public const string FlatTree_SelectionBrush = "AJut_FlatTree_SelectionBrush";
        public const string FlatTree_SelectionBackground = "AJut_FlatTree_SelectionBackground";
        public const string FlatTree_SelectionBrushUnfocused = "AJut_FlatTree_SelectionBrushUnfocused";

        /// <summary>
        /// A selected row's strip and outline while the pointer is over it. Only those change: the selection's fill stays.
        /// </summary>
        public const string FlatTree_SelectionPointerOverBrush = "AJut_FlatTree_SelectionPointerOverBrush";
        public const string FlatTree_HoverBackground = "AJut_FlatTree_HoverBackground";
        public const string FlatTree_HoverBorderBrush = "AJut_FlatTree_HoverBorderBrush";

        public const string ColorEditIngressControl_HighlightBorderBrush = "AJut_ColorEditIngressControl_HighlightBorderBrush";
        public const string ColorEditIngressControl_NormalBorderBrush = "AJut_ColorEditIngressControl_NormalBorderBrush";

        public const string ScreenColorPickMagnifier_Background = "AJut_ScreenColorPickMagnifier_Background";
        public const string ScreenColorPickMagnifier_BorderBrush = "AJut_ScreenColorPickMagnifier_BorderBrush";
        public const string ScreenColorPickMagnifier_Foreground = "AJut_ScreenColorPickMagnifier_Foreground";
        public const string ScreenColorPickMagnifier_TitleBarBackground = "AJut_ScreenColorPickMagnifier_TitleBarBackground";
        public const string ScreenColorPickMagnifier_TitleBarForeground = "AJut_ScreenColorPickMagnifier_TitleBarForeground";

        public const string DockCloseButton_HoverBackground = "AJut_DockCloseButton_HoverBackground";
        public const string DockCloseButton_PressedBackground = "AJut_DockCloseButton_PressedBackground";

        public const string DockTabScrollButton_HoverBackground = "AJut_DockTabScrollButton_HoverBackground";
        public const string DockTabScrollButton_PressedBackground = "AJut_DockTabScrollButton_PressedBackground";

        public const string NullableEditor_NotSetForeground = "AJut_NullableEditor_NotSetForeground";
        public const string NullableEditor_OverlayBackground = "AJut_NullableEditor_OverlayBackground";

        public const string NumericEditor_IncreasePointerOverBackground = "AJut_NumericEditor_IncreasePointerOverBackground";
        public const string NumericEditor_DecreasePointerOverBackground = "AJut_NumericEditor_DecreasePointerOverBackground";
        public const string NumericEditor_FocusBorderBrush = "AJut_NumericEditor_FocusBorderBrush";
        public const string NumericEditor_PointerOverBorderBrush = "AJut_NumericEditor_PointerOverBorderBrush";
        public const string NumericEditor_NormalBorderBrush = "AJut_NumericEditor_NormalBorderBrush";
        public const string NumericEditor_ErrorBrush = "AJut_NumericEditor_ErrorBrush";

        public const string DockPanelToggleButton_NormalBackground = "AJut_DockPanelToggleButton_NormalBackground";
        public const string DockPanelToggleButton_NormalBorderBrush = "AJut_DockPanelToggleButton_NormalBorderBrush";
        public const string DockPanelToggleButton_NormalForeground = "AJut_DockPanelToggleButton_NormalForeground";
        public const string DockPanelToggleButton_PointerOverBackground = "AJut_DockPanelToggleButton_PointerOverBackground";
        public const string DockPanelToggleButton_PressedBackground = "AJut_DockPanelToggleButton_PressedBackground";
        public const string DockPanelToggleButton_PressedForeground = "AJut_DockPanelToggleButton_PressedForeground";
        public const string DockPanelToggleButton_CheckedBackground = "AJut_DockPanelToggleButton_CheckedBackground";
        public const string DockPanelToggleButton_CheckedBorderBrush = "AJut_DockPanelToggleButton_CheckedBorderBrush";
        public const string DockPanelToggleButton_CheckedForeground = "AJut_DockPanelToggleButton_CheckedForeground";
        public const string DockPanelToggleButton_CheckedPointerOverBackground = "AJut_DockPanelToggleButton_CheckedPointerOverBackground";
        public const string DockPanelToggleButton_CheckedPointerOverBorderBrush = "AJut_DockPanelToggleButton_CheckedPointerOverBorderBrush";
        public const string DockPanelToggleButton_CheckedPointerOverForeground = "AJut_DockPanelToggleButton_CheckedPointerOverForeground";
        public const string DockPanelToggleButton_CheckedPressedBackground = "AJut_DockPanelToggleButton_CheckedPressedBackground";
        public const string DockPanelToggleButton_CheckedPressedBorderBrush = "AJut_DockPanelToggleButton_CheckedPressedBorderBrush";
        public const string DockPanelToggleButton_CheckedPressedForeground = "AJut_DockPanelToggleButton_CheckedPressedForeground";

        public const string DockPanelAddButton_NormalBackground = "AJut_DockPanelAddButton_NormalBackground";
        public const string DockPanelAddButton_NormalBorderBrush = "AJut_DockPanelAddButton_NormalBorderBrush";
        public const string DockPanelAddButton_NormalForeground = "AJut_DockPanelAddButton_NormalForeground";
        public const string DockPanelAddButton_PointerOverBackground = "AJut_DockPanelAddButton_PointerOverBackground";
        public const string DockPanelAddButton_PressedBackground = "AJut_DockPanelAddButton_PressedBackground";
        public const string DockPanelAddButton_PressedForeground = "AJut_DockPanelAddButton_PressedForeground";
        public const string DockPanelAddButton_PlusOverlayForeground = "AJut_DockPanelAddButton_PlusOverlayForeground";

        public const string DockPanelToolbar_NormalBackground = "AJut_DockPanelToolbar_NormalBackground";
        public const string DockPanelToolbar_NormalBorderBrush = "AJut_DockPanelToolbar_NormalBorderBrush";

        public const string DockZone_Background = "AJut_DockZone_Background";
        public const string DockZone_PanelBackground = "AJut_DockZone_PanelBackground";
        public const string DockZone_PanelBorderBrush = "AJut_DockZone_PanelBorderBrush";
        public const string DockZone_HeaderBackground = "AJut_DockZone_HeaderBackground";
        public const string DockZone_HeaderForeground = "AJut_DockZone_HeaderForeground";
        public const string DockZone_HeaderFocusedBackground = "AJut_DockZone_HeaderFocusedBackground";
        public const string DockZone_HeaderFocusedForeground = "AJut_DockZone_HeaderFocusedForeground";
        public const string DockZone_TabBackground = "AJut_DockZone_TabBackground";
        public const string DockZone_SelectedTabBackground = "AJut_DockZone_SelectedTabBackground";
        public const string DockZone_TabPointerOverBackground = "AJut_DockZone_TabPointerOverBackground";
        public const string DockZone_EmptyBackground = "AJut_DockZone_EmptyBackground";
        public const string DockZone_EmptyBorderBrush = "AJut_DockZone_EmptyBorderBrush";
        public const string DockZone_EmptyForeground = "AJut_DockZone_EmptyForeground";
        public const string DockZone_DragInsertLineBrush = "AJut_DockZone_DragInsertLineBrush";
        public const string DockZone_DragGhostBackground = "AJut_DockZone_DragGhostBackground";
        public const string DockZone_DragGhostBorderBrush = "AJut_DockZone_DragGhostBorderBrush";

        public const string GeometryButton_Trace = "AJut_GeometryButton_Trace";
        public const string GeometryButton_TracePointerOver = "AJut_GeometryButton_TracePointerOver";
        public const string GeometryButton_TracePressed = "AJut_GeometryButton_TracePressed";
        public const string GeometryButton_TraceDisabled = "AJut_GeometryButton_TraceDisabled";

        // A symbol colored AJut button (IsSymbolColored): the look of the WPF symbol buttons. Only its content shows at rest;
        // under the pointer and pressed it fills with the primary highlight, and checked with the dark highlight. No border.
        public const string SymbolButton_Background = "AJut_SymbolButton_Background";
        public const string SymbolButton_BackgroundPointerOver = "AJut_SymbolButton_BackgroundPointerOver";
        public const string SymbolButton_BackgroundPressed = "AJut_SymbolButton_BackgroundPressed";
        public const string SymbolButton_BackgroundDisabled = "AJut_SymbolButton_BackgroundDisabled";
        public const string SymbolButton_Foreground = "AJut_SymbolButton_Foreground";
        public const string SymbolButton_ForegroundPointerOver = "AJut_SymbolButton_ForegroundPointerOver";
        public const string SymbolButton_ForegroundPressed = "AJut_SymbolButton_ForegroundPressed";
        public const string SymbolButton_ForegroundDisabled = "AJut_SymbolButton_ForegroundDisabled";
        public const string SymbolButton_BorderBrush = "AJut_SymbolButton_BorderBrush";
        public const string SymbolButton_BackgroundChecked = "AJut_SymbolButton_BackgroundChecked";
        public const string SymbolButton_BackgroundCheckedPointerOver = "AJut_SymbolButton_BackgroundCheckedPointerOver";
        public const string SymbolButton_BackgroundCheckedPressed = "AJut_SymbolButton_BackgroundCheckedPressed";
        public const string SymbolButton_BackgroundCheckedDisabled = "AJut_SymbolButton_BackgroundCheckedDisabled";
        public const string SymbolButton_ForegroundChecked = "AJut_SymbolButton_ForegroundChecked";
        public const string SymbolButton_ForegroundCheckedPointerOver = "AJut_SymbolButton_ForegroundCheckedPointerOver";
        public const string SymbolButton_ForegroundCheckedPressed = "AJut_SymbolButton_ForegroundCheckedPressed";
        public const string SymbolButton_ForegroundCheckedDisabled = "AJut_SymbolButton_ForegroundCheckedDisabled";

        public const string ToggleStripButton_PointerOverBackground = "AJut_ToggleStripButton_PointerOverBackground";
        public const string ToggleStripButton_PressedBackground = "AJut_ToggleStripButton_PressedBackground";
        public const string ToggleStripButton_CheckedBackground = "AJut_ToggleStripButton_CheckedBackground";
        public const string ToggleStripButton_CheckedPointerOverBackground = "AJut_ToggleStripButton_CheckedPointerOverBackground";
        public const string ToggleStripButton_CheckedPressedBackground = "AJut_ToggleStripButton_CheckedPressedBackground";
        /// <summary>The selected item's fill while its strip is disabled: muted, so the selection still shows without reading as live.</summary>
        public const string ToggleStripButton_CheckedDisabledBackground = "AJut_ToggleStripButton_CheckedDisabledBackground";
        /// <summary>An item's text over the solid highlight fills: pointer over and pressed, selected or not.</summary>
        public const string ToggleStripButton_HighlightForeground = "AJut_ToggleStripButton_HighlightForeground";
        /// <summary>A disabled strip's text: the understated text, faded further, so it reads as disabled in Light as well as Dark.</summary>
        public const string ToggleStrip_DisabledForeground = "AJut_ToggleStrip_DisabledForeground";

        /// <summary>A caption button's glyph while its window is not the active one</summary>
        public const string TitleBarCaptionButton_InactiveForeground = "AJut_TitleBarCaptionButton_InactiveForeground";

        public const string ThemedWindowRootControl_ActiveTitleBarBackground = "AJut_ThemedWindowRootControl_ActiveTitleBarBackground";
        public const string ThemedWindowRootControl_InactiveTitlebarBackground = "AJut_ThemedWindowRootControl_InactiveTitlebarBackground";
        public const string ThemedWindowRootControl_InactiveBorderBrush = "AJut_ThemedWindowRootControl_InactiveBorderBrush";
        public const string ThemedWindowRootControl_CloseHoverBorderBrush = "AJut_ThemedWindowRootControl_CloseHoverBorderBrush";
        public const string ThemedWindowRootControl_CaptionButtonHoverBackground = "AJut_ThemedWindowRootControl_CaptionButtonHoverBackground";
        public const string ThemedWindowRootControl_CaptionButtonPressedBackground = "AJut_ThemedWindowRootControl_CaptionButtonPressedBackground";
        public const string ThemedWindowRootControl_CloseButtonHoverBackground = "AJut_ThemedWindowRootControl_CloseButtonHoverBackground";
        public const string ThemedWindowRootControl_CloseButtonPressedBackground = "AJut_ThemedWindowRootControl_CloseButtonPressedBackground";

        private static readonly Dictionary<string, AJutThemeEntry> g_entries = BuildEntries();

        // ===========[ Properties ]===================================
        /// <summary>Every key with an alias or value here: the AJut control keys and the stock control keys the AJut theme overrides.</summary>
        public static IEnumerable<string> All => g_entries.Keys;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// The key that <paramref name="key"/> points at in the AJut theme, a palette key (AJut_Color_*, AJut_Brush_*) in
        /// almost every case. Returns false for a key that is not here, or that the theme gives a value directly rather
        /// than an alias (the ToggleStripButton checked gradients, for one); resolve those with AJutPalette.
        /// </summary>
        public static bool TryGetAlias (string key, [NotNullWhen(true)] out string? paletteKey) => TryGetAlias(key, out paletteKey, out _);

        /// <summary>
        /// The key that <paramref name="key"/> points at, as <see cref="TryGetAlias(string, out string?)"/>, and the opacity
        /// the alias lays over it: 1 for a plain alias, less for one such as a faded disabled foreground.
        /// </summary>
        public static bool TryGetAlias (string key, [NotNullWhen(true)] out string? paletteKey, out double opacity)
        {
            if (g_entries.TryGetValue(key, out AJutThemeEntry? entry) && entry.AliasKey != null)
            {
                paletteKey = entry.AliasKey;
                opacity = entry.Opacity;
                return true;
            }

            paletteKey = null;
            opacity = 1.0;
            return false;
        }

        internal static bool TryGetEntry (string key, [NotNullWhen(true)] out AJutThemeEntry? entry) => g_entries.TryGetValue(key, out entry);

        // ===========[ Helper Methods ]===================================
        // Change the XAML first; the palette test names every entry here that no longer matches it.
        private static Dictionary<string, AJutThemeEntry> BuildEntries ()
        {
            return new Dictionary<string, AJutThemeEntry>
            {
                // ------ AJutThemeMapAliasing.xaml
                { "AJut_DockDropInsertionDriverWidget_BorderIdleBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_DockDropInsertionDriverWidget_BackgroundIdleBrush", Alias("AJut_Color_PanelBackground") },
                { "AJut_DockDropInsertionDriverWidget_GlyphIdleBrush", Alias("AJut_Color_SymbolForeground") },
                { "AJut_DockDropInsertionDriverWidget_BorderEngagedBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_DockDropInsertionDriverWidget_BackgroundEngagedBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_DockDropInsertionDriverWidget_GlyphEngagedBrush", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_DockTearoffContainerPanel_TitleBarBackground", Alias("AJut_Color_TitleBarBackground") },
                { "AJut_DockTearoffContainerPanel_TitleBarForeground", Alias("AJut_Color_TitleBarForeground") },
                { "AJut_DockTearoffContainerPanel_CloseButtonHoverBackground", Alias("AJut_Color_ChromeCloseButtonHoverBackground") },
                { "AJut_DockTearoffContainerPanel_CloseButtonPressedBackground", Alias("AJut_Color_ChromeCloseButtonPressedBackground") },
                { "AJut_PropertyGridItemRow_LabelForeground", Alias("AJut_Color_NormalText") },
                { "AJut_PropertyGridItemRow_SelectionBorderBrush", Alias("AJut_Color_ListSelection") },
                { "AJut_PropertyGridItemRow_HoverBackground", Alias("AJut_Color_ListSelectionBackground") },
                { "AJut_PropertyGridItemRow_HoverBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_PropertyGrid_LabelSplitterBrush", Alias("AJut_Color_ListSelection") },
                { "AJut_PopupMenuButton_ChevronForeground", Alias("AJut_Color_SymbolForeground") },
                { "AJut_PathSelectionControl_NormalBorderBrush", Alias("AJut_Color_TextBoxBorder") },
                { "AJut_PathSelectionControl_FocusedBorderBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_PathSelectionControl_WarningIconForeground", Alias("AJut_Color_NormalText") },
                { "AJut_PathSelectionControl_ButtonBorderBrush", Alias("AJut_Color_ButtonBorder") },
                { "AJut_PathSelectionControl_ButtonIconForeground", Alias("AJut_Color_SymbolForeground") },
                { "AJut_PathSelectionControl_ButtonPointerOverBackground", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_PathSelectionControl_ButtonPressedBackground", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_PathSelectionControl_ButtonHighlightForeground", Alias("AJut_Color_HighlightText") },
                { "AJut_PathSelectionControl_FocusedTextBoxBackgroundBrush", Alias("AJut_Color_TextBoxBackground") },
                { "AJut_DateTimeEditIngressControl_NormalBorderBrush", Alias("AJut_Color_TextBoxBorder") },
                { "AJut_DateTimeEditIngressControl_FocusedBorderBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_DateTimeEditIngressControl_InvalidBorderBrush", Alias("AJut_Color_BadStuff") },
                { "AJut_DateTimeEditIngressControl_WarningIconForeground", Alias("AJut_Color_NormalText") },
                { "AJut_DateTimeEditIngressControl_ButtonIconForeground", Alias("AJut_Color_SymbolForeground") },
                { "AJut_DateTimeEditIngressControl_ButtonPointerOverBackground", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_DateTimeEditIngressControl_ButtonPressedBackground", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_DateTimeEditIngressControl_ButtonHighlightForeground", Alias("AJut_Color_HighlightText") },
                { "AJut_DateTimeEditIngressControl_FocusedTextBoxBackgroundBrush", Alias("AJut_Color_TextBoxBackground") },
                { "AJut_FlatTreeItemRow_ExpanderPointerOverBackground", Alias("AJut_Color_MouseInteractionHighlight") },
                { "AJut_FlatTreeItemRow_ExpanderPressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_FlatTreeItemRow_ExpanderGlyphPointerOverForeground", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_FlatTree_DragInsertionLine", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_FlatTree_DragParentConnector", Alias("AJut_Color_PrimaryHighlightDesat") },
                { "AJut_FlatTree_DragTargetHighlight", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_FlatTree_DragGhostBackground", Alias("AJut_Brush_PopupBackground") },
                { "AJut_FlatTree_DragGhostBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_FlatTree_DragGhostForeground", Alias("AJut_Color_NormalText") },
                { "AJut_FlatTree_SelectionBrush", Alias("AJut_Color_ListSelection") },
                { "AJut_FlatTree_SelectionBackground", Alias("AJut_Color_ListSelectionBackground") },
                { "AJut_FlatTree_SelectionBrushUnfocused", Alias("AJut_Color_PrimaryHighlightDesat") },
                { "AJut_FlatTree_SelectionPointerOverBrush", Alias("AJut_Color_ListItemHover") },
                { "AJut_FlatTree_HoverBackground", Alias("AJut_Color_ListSelectionBackground") },
                { "AJut_FlatTree_HoverBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_ColorEditIngressControl_HighlightBorderBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_ColorEditIngressControl_NormalBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_ScreenColorPickMagnifier_Background", Alias("AJut_Color_InnerPanelBackground") },
                { "AJut_ScreenColorPickMagnifier_BorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_ScreenColorPickMagnifier_Foreground", Alias("AJut_Color_NormalText") },
                { "AJut_ScreenColorPickMagnifier_TitleBarBackground", Alias("AJut_Color_TitleBarBackground") },
                { "AJut_ScreenColorPickMagnifier_TitleBarForeground", Alias("AJut_Color_TitleBarForeground") },
                { "AJut_DockCloseButton_HoverBackground", Alias("AJut_Color_MouseInteractionHighlight") },
                { "AJut_DockCloseButton_PressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockTabScrollButton_HoverBackground", Alias("AJut_Color_MouseInteractionHighlight") },
                { "AJut_DockTabScrollButton_PressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_NullableEditor_NotSetForeground", Alias("AJut_Color_NormalText") },
                { "AJut_NullableEditor_OverlayBackground", Solid(0x88000000) },
                { "AJut_NumericEditor_IncreasePointerOverBackground", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_NumericEditor_DecreasePointerOverBackground", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_NumericEditor_FocusBorderBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_NumericEditor_PointerOverBorderBrush", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_NumericEditor_NormalBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_NumericEditor_ErrorBrush", Alias("AJut_Color_BadStuff") },
                { "AJut_DockPanelToggleButton_NormalBackground", Alias("AJut_Color_InnerPanelBackground") },
                { "AJut_DockPanelToggleButton_NormalBorderBrush", Alias("AJut_Color_ButtonBorder") },
                { "AJut_DockPanelToggleButton_NormalForeground", Alias("AJut_Color_NormalText") },
                { "AJut_DockPanelToggleButton_PointerOverBackground", Alias("AJut_Color_MouseInteractionHighlight") },
                { "AJut_DockPanelToggleButton_PressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockPanelToggleButton_PressedForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_DockPanelToggleButton_CheckedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockPanelToggleButton_CheckedBorderBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_DockPanelToggleButton_CheckedForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_DockPanelToggleButton_CheckedPointerOverBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockPanelToggleButton_CheckedPointerOverBorderBrush", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_DockPanelToggleButton_CheckedPointerOverForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_DockPanelToggleButton_CheckedPressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockPanelToggleButton_CheckedPressedBorderBrush", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockPanelToggleButton_CheckedPressedForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_DockPanelAddButton_NormalBackground", Alias("AJut_Color_InnerPanelBackground") },
                { "AJut_DockPanelAddButton_NormalBorderBrush", Alias("AJut_Color_ButtonBorder") },
                { "AJut_DockPanelAddButton_NormalForeground", Alias("AJut_Color_NormalText") },
                { "AJut_DockPanelAddButton_PointerOverBackground", Alias("AJut_Color_MouseInteractionHighlight") },
                { "AJut_DockPanelAddButton_PressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockPanelAddButton_PressedForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_DockPanelAddButton_PlusOverlayForeground", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_DockPanelToolbar_NormalBackground", Alias("AJut_Color_PanelBackground") },
                { "AJut_DockPanelToolbar_NormalBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_DockZone_Background", Solid(0x00FFFFFF) },
                { "AJut_DockZone_PanelBackground", Alias("AJut_Color_PanelBackground") },
                { "AJut_DockZone_PanelBorderBrush", Alias("AJut_Color_PanelBorder") },
                { "AJut_DockZone_HeaderBackground", Alias("AJut_Color_NavigationPanelBackground") },
                { "AJut_DockZone_HeaderForeground", Alias("AJut_Color_NormalText") },
                { "AJut_DockZone_HeaderFocusedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_DockZone_HeaderFocusedForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_DockZone_TabBackground", Alias("AJut_Color_NavigationPanelBackground") },
                { "AJut_DockZone_SelectedTabBackground", Alias("AJut_Color_PanelBackground") },
                { "AJut_DockZone_TabPointerOverBackground", Alias("AJut_Color_PrimaryHighlightDesat") },
                { "AJut_DockZone_EmptyBackground", Alias("AJut_Color_PanelBackground") },
                { "AJut_DockZone_EmptyBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_DockZone_EmptyForeground", Alias("AJut_Color_NormalText") },
                { "AJut_DockZone_DragInsertLineBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_DockZone_DragGhostBackground", Alias("AJut_Color_InnerPanelBackgroundHover") },
                { "AJut_DockZone_DragGhostBorderBrush", Alias("AJut_Color_BorderCommon") },
                { "AJut_GeometryButton_Trace", Alias("AJut_Color_BorderCommon") },
                { "AJut_GeometryButton_TracePointerOver", Alias("AJut_Color_BorderCommonHover") },
                { "AJut_GeometryButton_TracePressed", Alias("AJut_Color_BorderCommon") },
                { "AJut_GeometryButton_TraceDisabled", Alias("AJut_Color_BorderCommon") },
                { "AJut_SymbolButton_Background", Solid(0x00FFFFFF) },
                { "AJut_SymbolButton_BackgroundPointerOver", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_SymbolButton_BackgroundPressed", Alias("AJut_Color_PrimaryHighlightBright") },
                { "AJut_SymbolButton_BackgroundDisabled", Solid(0x00FFFFFF) },
                { "AJut_SymbolButton_Foreground", Alias("AJut_Color_SymbolForeground") },
                { "AJut_SymbolButton_ForegroundPointerOver", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_SymbolButton_ForegroundPressed", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_SymbolButton_ForegroundDisabled", Alias("AJut_Color_SymbolForeground", 0.3) },
                { "AJut_SymbolButton_BorderBrush", Solid(0x00FFFFFF) },
                { "AJut_SymbolButton_BackgroundChecked", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_SymbolButton_BackgroundCheckedPointerOver", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_SymbolButton_BackgroundCheckedPressed", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_SymbolButton_BackgroundCheckedDisabled", Alias("AJut_Color_PrimaryHighlightDark", 0.3) },
                { "AJut_SymbolButton_ForegroundChecked", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_SymbolButton_ForegroundCheckedPointerOver", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_SymbolButton_ForegroundCheckedPressed", Alias("AJut_Color_SymbolForegroundHighlight") },
                { "AJut_SymbolButton_ForegroundCheckedDisabled", Alias("AJut_Color_SymbolForegroundHighlight", 0.3) },
                { "AJut_ToggleStripButton_PointerOverBackground", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_ToggleStripButton_PressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_ToggleStripButton_CheckedBackground", Gradient(Stop(0.0, 0xCC000000), Stop(0.2, "AJut_Color_PrimaryHighlightTint"), Stop(1.0, "AJut_Color_PrimaryHighlightTint")) },
                { "AJut_ToggleStripButton_CheckedPointerOverBackground", Alias("AJut_Color_PrimaryHighlight") },
                { "AJut_ToggleStripButton_CheckedPressedBackground", Alias("AJut_Color_PrimaryHighlightDark") },
                { "AJut_ToggleStripButton_CheckedDisabledBackground", Alias("AJut_Color_PrimaryHighlightDesat", 0.55) },
                { "AJut_ToggleStripButton_HighlightForeground", Alias("AJut_Color_HighContrastText") },
                { "AJut_ToggleStrip_DisabledForeground", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "AJut_TitleBarCaptionButton_InactiveForeground", Alias("AJut_Color_ChromeButtonInactiveForeground") },

                // ------ AJut.UX_Overrides.xaml
                { "AJut_ThemedWindowRootControl_ActiveTitleBarBackground", Alias("AJut_Brush_TitleBarBackground") },
                { "AJut_ThemedWindowRootControl_InactiveTitlebarBackground", Alias("AJut_Brush_TitleBarBackgroundInactive") },
                { "AJut_ThemedWindowRootControl_InactiveBorderBrush", Alias("AJut_Brush_WindowGlowBorderInactive") },
                { "AJut_ThemedWindowRootControl_CloseHoverBorderBrush", Alias("AJut_Brush_ChromeCloseButtonComplement") },
                { "AJut_ThemedWindowRootControl_CaptionButtonHoverBackground", Alias("AJut_Brush_ChromeButtonHoverBackground") },
                { "AJut_ThemedWindowRootControl_CaptionButtonPressedBackground", Alias("AJut_Brush_ChromeButtonPressedBackground") },
                { "AJut_ThemedWindowRootControl_CloseButtonHoverBackground", Alias("AJut_Brush_ChromeCloseButtonHoverBackground") },
                { "AJut_ThemedWindowRootControl_CloseButtonPressedBackground", Alias("AJut_Brush_ChromeCloseButtonPressedBackground") },

                // ------ SystemColorAliasing.xaml
                { "SystemAccentColor", Alias("AJut_Color_PrimaryHighlight") },
                { "SystemAccentColorDark1", Alias("AJut_Color_PrimaryHighlightDark") },
                { "SystemAccentColorLight1", Alias("AJut_Color_PrimaryHighlightBright") },
                { "SystemAccentColorLight2", Alias("AJut_Color_PrimaryHighlightDesat") },
                { "AccentFillColorDefaultBrush", Alias("AJut_Color_PrimaryHighlight") },
                { "SystemAccentColor2", Alias("AJut_Color_SecondaryHighlight") },
                { "SystemAccentColor2Dark1", Alias("AJut_Color_SecondaryHighlightDark") },
                { "SystemAccentColor2Light1", Alias("AJut_Color_SecondaryHighlightBright") },
                { "SystemAccentColor2Light2", Alias("AJut_Color_SecondaryHighlightDesat") },
                { "TextFillColorPrimaryBrush", Alias("AJut_Color_NormalText") },
                { "TextBoxForegroundThemeBrush", Alias("AJut_Color_NormalText") },
                { "TextFillColorSecondaryBrush", Alias("AJut_Color_InteractiveText") },
                { "SubtleFillColorSecondaryBrush", Alias("AJut_Color_HighlightText") },
                { "DefaultTextForegroundThemeBrush", Alias("AJut_Color_NormalText") },
                { "ControlStrokeColorDefaultBrush", Alias("AJut_Color_NormalText") },
                { "SystemControlFocusVisualPrimaryBrush", Alias("AJut_Brush_PrimaryHighlightBright") },
                { "SystemControlFocusVisualSecondaryBrush", Solid(0x00FFFFFF) },
                { "SystemListAccentLowColor", Alias("AJut_Color_PrimaryHighlightDesat") },
                { "SystemListAccentMediumColor", Alias("AJut_Color_PrimaryHighlight") },
                { "SystemListAccentHighColor", Alias("AJut_Color_PrimaryHighlightBright") },
                { "SystemListLowBrush", Alias("AJut_Brush_ListBackground") },
                { "SystemListMediumBrush", Alias("AJut_Brush_ListBorder") },
                { "SystemListAccentMediumBrush", Alias("AJut_Brush_ListSelection") },
                { "SystemChromeBlackHighBrush", Alias("AJut_Brush_ChromeButtonHoverBackground") },
                { "TitleBarCaptionButtonHoverForegroundColor", Alias("AJut_Color_ChromeButtonHoverForeground") },
                { "TitleBarCaptionButtonPressedForegroundColor", Alias("AJut_Color_ChromeButtonPressedForeground") },
                { "TitleBarCaptionButtonInactiveForegroundColor", Alias("AJut_Color_ChromeButtonInactiveForeground") },
                { "TitleBarCaptionButtonForegroundColor", Alias("AJut_Brush_TitleBarForeground") },
                { "TitleBarForegroundBrush", Alias("AJut_Brush_TitleBarForeground") },
                { "TitleBarDeactivatedForegroundBrush", Alias("AJut_Brush_TitleBarForegroundDesat") },
                { "NavigationViewItemBackgroundSelected", Alias("AJut_Brush_NavigationSelection") },
                { "NavigationViewItemBackgroundSelectedPointerOver", Alias("AJut_Brush_NavigationSelection") },
                { "NavigationViewItemBackgroundSelectedPressed", Alias("AJut_Brush_NavigationSelection") },
                { "TabViewBackground", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderBackground", Alias("AJut_Color_NavigationPanelBackground") },
                { "TabViewItemHeaderBackgroundPointerOver", Alias("AJut_Color_InnerPanelBackgroundHover") },
                { "TabViewItemHeaderBackgroundSelected", Alias("AJut_Color_PanelBackground") },
                { "TabViewItemHeaderDragBackground", Alias("AJut_Brush_PopupBackground") },
                { "TabViewItemHeaderBackgroundPressed", Alias("AJut_Brush_PopupBackground") },
                { "TabViewItemHeaderBackgroundDisabled", Solid(0x00FFFFFF) },
                { "TabViewBorderBrush", Alias("AJut_Brush_PanelBorder") },
                { "TabViewItemSeparator", Alias("AJut_Brush_PanelBorder") },
                { "TabViewSelectedItemBorderBrush", Alias("AJut_Brush_PanelBorder") },
                { "TabViewItemBorderBrush", Alias("AJut_Brush_PanelBorder") },
                { "TabViewItemHeaderForeground", Alias("AJut_Brush_InteractiveText") },
                { "TabViewItemHeaderForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "TabViewItemHeaderForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "TabViewItemHeaderForegroundSelected", Alias("AJut_Brush_NormalText") },
                { "TabViewItemHeaderForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "TabViewItemIconForeground", Alias("AJut_Brush_InteractiveText") },
                { "TabViewItemIconForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "TabViewItemIconForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "TabViewItemIconForegroundSelected", Alias("AJut_Brush_NormalText") },
                { "TabViewButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TabViewButtonBorderBrush", Solid(0x00FFFFFF) },
                { "TabViewButtonBackgroundPointerOver", Alias("AJut_Brush_MouseInteractionHighlight") },
                { "TabViewButtonForegroundPointerOver", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "TabViewButtonBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "TabViewButtonBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "TabViewButtonForegroundPressed", Alias("AJut_Brush_SymbolForegroundPressed") },
                { "TabViewButtonBorderBrushPressed", Solid(0x00FFFFFF) },
                { "TabViewButtonBackgroundDisabled", Solid(0x00FFFFFF) },
                { "TabViewButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "TabViewButtonBorderBrushDisabled", Solid(0x00FFFFFF) },
                { "TabViewScrollButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewScrollButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TabViewScrollButtonBorderBrush", Solid(0x00FFFFFF) },
                { "TabViewScrollButtonBackgroundPointerOver", Alias("AJut_Brush_MouseInteractionHighlight") },
                { "TabViewScrollButtonForegroundPointerOver", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "TabViewScrollButtonBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "TabViewScrollButtonBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "TabViewScrollButtonForegroundPressed", Alias("AJut_Brush_SymbolForegroundPressed") },
                { "TabViewScrollButtonBorderBrushPressed", Solid(0x00FFFFFF) },
                { "TabViewScrollButtonBackgroundDisabled", Solid(0x00FFFFFF) },
                { "TabViewScrollButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "TabViewScrollButtonBorderBrushDisabled", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderCloseButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderCloseButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TabViewItemHeaderCloseButtonBorderBrush", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderCloseButtonBackgroundPointerOver", Alias("AJut_Brush_MouseInteractionHighlight") },
                { "TabViewItemHeaderCloseButtonForegroundPointerOver", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "TabViewItemHeaderCloseButtonBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderCloseButtonBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "TabViewItemHeaderCloseButtonForegroundPressed", Alias("AJut_Brush_SymbolForegroundPressed") },
                { "TabViewItemHeaderCloseButtonBorderBrushPressed", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderCloseButtonBorderBrushDisabled", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderPointerOverCloseButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderPointerOverCloseButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TabViewItemHeaderPressedCloseButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderPressedCloseButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TabViewItemHeaderSelectedCloseButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderSelectedCloseButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TabViewItemHeaderDisabledCloseButtonBackground", Solid(0x00FFFFFF) },
                { "TabViewItemHeaderDisabledCloseButtonForeground", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "WindowCaptionBackground", Alias("AJut_Color_ChromeButtonBackground") },
                { "WindowCaptionBackgroundDisabled", Solid(0x00FFFFFF) },
                { "WindowCaptionForeground", Alias("AJut_Color_ChromeButtonForeground") },
                { "WindowCaptionForegroundDisabled", Alias("AJut_Color_ChromeButtonInactiveForeground") },
                { "WindowCaptionButtonBackgroundPointerOver", Alias("AJut_Color_ChromeButtonHoverBackground") },
                { "WindowCaptionButtonBackgroundPressed", Alias("AJut_Color_ChromeButtonPressedBackground") },
                { "WindowCaptionButtonStroke", Alias("AJut_Color_ChromeButtonForeground") },
                { "WindowCaptionButtonStrokePointerOver", Alias("AJut_Color_ChromeButtonHoverForeground") },
                { "WindowCaptionButtonStrokePressed", Alias("AJut_Color_ChromeButtonPressedForeground") },
                { "WindowCaptionButtonBackground", Solid(0x00FFFFFF) },
                { "CloseButtonBackgroundPointerOver", Alias("AJut_Color_ChromeCloseButtonHighlight") },
                { "CloseButtonStrokePointerOver", Alias("AJut_Color_ChromeButtonHoverForeground") },
                { "CloseButtonBackgroundPressed", Alias("AJut_Color_ChromeCloseButtonComplement") },
                { "CloseButtonStrokePressed", Alias("AJut_Color_ChromeCloseButtonHoverForeground") },
                { "ControlFillColorDefaultBrush", Alias("AJut_Brush_ControlBackground") },
                { "ControlFillColorSecondaryBrush", Alias("AJut_Brush_ControlBackgroundHover") },
                { "ControlFillColorInputActiveBrush", Alias("AJut_Brush_ControlBackground") },
                { "TextControlForeground", Alias("AJut_Color_NormalText") },
                { "TextControlForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "TextControlForegroundFocused", Alias("AJut_Color_InteractiveText") },
                { "TextControlForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "TextControlBackground", Alias("AJut_Brush_TextBoxBackground") },
                { "TextControlBackgroundPointerOver", Alias("AJut_Brush_TextBoxBackground") },
                { "TextControlBackgroundFocused", Alias("AJut_Brush_TextBoxBackground") },
                { "TextControlBorderBrush", Alias("AJut_Brush_TextBoxBorder") },
                { "TextControlBorderBrushPointerOver", Alias("AJut_Color_PrimaryHighlightBright") },
                { "TextControlBorderBrushFocused", Alias("AJut_Brush_PrimaryHighlight") },
                { "TextControlPlaceholderForeground", Alias("AJut_Brush_UnderstatedText") },
                { "TextControlPlaceholderForegroundPointerOver", Alias("AJut_Brush_InteractiveTextUnfocused") },
                { "TextControlPlaceholderForegroundFocused", Alias("AJut_Brush_UnderstatedText") },
                { "TextControlBackgroundDisabled", Alias("AJut_Brush_TextBoxBackground") },
                { "TextControlBorderBrushDisabled", Alias("AJut_Brush_TextBoxBorder") },
                { "TextControlHeaderForeground", Alias("AJut_Color_NormalText") },
                { "TextControlSelectionHighlightColor", Alias("AJut_Brush_PrimaryHighlight") },
                { "TextControlButtonBackground", Solid(0x00FFFFFF) },
                { "TextControlButtonBackgroundPointerOver", Alias("AJut_Brush_MouseInteractionHighlight") },
                { "TextControlButtonBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "TextControlButtonForeground", Alias("AJut_Brush_SymbolForeground") },
                { "TextControlButtonForegroundPointerOver", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "TextControlButtonForegroundPressed", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "TextControlButtonBorderBrush", Solid(0x00FFFFFF) },
                { "TextControlButtonBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "TextControlButtonBorderBrushPressed", Solid(0x00FFFFFF) },
                { "ButtonForeground", Alias("AJut_Brush_NormalText") },
                { "ButtonForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "ButtonForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "ButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ButtonBackground", Alias("AJut_Brush_ControlBackground") },
                { "ButtonBackgroundPointerOver", Alias("AJut_Brush_ControlBackgroundHover") },
                { "ButtonBackgroundPressed", Alias("AJut_Brush_ButtonBackgroundPressed") },
                { "ButtonBorderBrush", Alias("AJut_Brush_ButtonBorder") },
                { "ButtonBorderBrushPointerOver", Alias("AJut_Brush_ButtonBorderHover") },
                { "ButtonBorderBrushPressed", Alias("AJut_Brush_ButtonBorder") },
                { "ButtonBorderBrushDisabled", Alias("AJut_Brush_ButtonBorder") },
                { "ButtonBackgroundDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "AccentButtonBackground", Alias("AJut_Brush_PrimaryHighlight") },
                { "AccentButtonBackgroundPointerOver", Alias("AJut_Brush_PrimaryHighlightBright") },
                { "AccentButtonBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "AccentButtonBackgroundDisabled", Alias("AJut_Brush_PrimaryHighlightDesat") },
                { "AccentButtonForeground", Alias("AJut_Color_HighContrastText") },
                { "AccentButtonForegroundPointerOver", Alias("AJut_Color_HighContrastText") },
                { "AccentButtonForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "AccentButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "AccentButtonBorderBrush", Alias("AJut_Brush_ButtonBorderPressed") },
                { "AccentButtonBorderBrushPointerOver", Alias("AJut_Brush_ButtonBorderPressed") },
                { "AccentButtonBorderBrushPressed", Alias("AJut_Brush_ButtonBorderPressed") },
                { "AccentButtonBorderBrushDisabled", Alias("AJut_Brush_ButtonBorderPressed") },
                { "ToggleButtonBackground", Alias("AJut_Brush_ControlBackground") },
                { "ToggleButtonBackgroundPointerOver", Alias("AJut_Brush_ControlBackgroundHover") },
                { "ToggleButtonBackgroundPressed", Alias("AJut_Brush_ButtonBackgroundPressed") },
                { "ToggleButtonBackgroundChecked", Alias("AJut_Brush_PrimaryHighlight") },
                { "ToggleButtonBackgroundCheckedPointerOver", Alias("AJut_Brush_PrimaryHighlightBright") },
                { "ToggleButtonBackgroundCheckedPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ToggleButtonForeground", Alias("AJut_Brush_NormalText") },
                { "ToggleButtonForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "ToggleButtonForegroundChecked", Alias("AJut_Color_HighContrastText") },
                { "ToggleButtonForegroundCheckedPointerOver", Alias("AJut_Color_ImportantText") },
                { "ToggleButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ToggleButtonBorderBrush", Alias("AJut_Brush_ButtonBorder") },
                { "ToggleButtonBorderBrushPointerOver", Alias("AJut_Brush_ButtonBorderHover") },
                { "ToggleButtonBorderBrushChecked", Alias("AJut_Brush_ButtonBorderPressed") },
                { "ToggleButtonBorderBrushCheckedPointerOver", Alias("AJut_Brush_ButtonBorderPressed") },
                { "ToggleButtonBorderBrushPressed", Alias("AJut_Brush_ButtonBorder") },
                { "ToggleButtonForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "ToggleButtonForegroundCheckedPressed", Alias("AJut_Color_ImportantText") },
                { "ToggleButtonBorderBrushCheckedPressed", Alias("AJut_Brush_ButtonBorderPressed") },
                { "ToggleButtonBackgroundDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "ToggleButtonBorderBrushDisabled", Alias("AJut_Brush_ButtonBorder") },
                { "ToggleButtonBackgroundCheckedDisabled", Alias("AJut_Brush_PrimaryHighlightDesat") },
                { "ToggleButtonForegroundCheckedDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ToggleButtonBorderBrushCheckedDisabled", Alias("AJut_Brush_ButtonBorderPressed") },
                { "RepeatButtonBackground", Alias("AJut_Brush_ControlBackground") },
                { "RepeatButtonBackgroundPointerOver", Alias("AJut_Brush_ControlBackgroundHover") },
                { "RepeatButtonBackgroundPressed", Alias("AJut_Brush_ButtonBackgroundPressed") },
                { "RepeatButtonBackgroundDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "RepeatButtonForeground", Alias("AJut_Brush_NormalText") },
                { "RepeatButtonForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "RepeatButtonForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "RepeatButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "RepeatButtonBorderBrush", Alias("AJut_Brush_ButtonBorder") },
                { "RepeatButtonBorderBrushPointerOver", Alias("AJut_Brush_ButtonBorderHover") },
                { "RepeatButtonBorderBrushPressed", Alias("AJut_Brush_ButtonBorder") },
                { "RepeatButtonBorderBrushDisabled", Alias("AJut_Brush_ButtonBorder") },
                { "HyperlinkButtonForeground", Alias("AJut_Brush_HyperLinkNormal") },
                { "HyperlinkButtonForegroundPointerOver", Alias("AJut_Brush_HyperLinkHover") },
                { "HyperlinkButtonForegroundPressed", Alias("AJut_Brush_HyperLinkHover") },
                { "HyperlinkButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "HyperlinkButtonBackground", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBackgroundPointerOver", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBackgroundPressed", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBackgroundDisabled", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBorderBrush", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBorderBrushPressed", Solid(0x00FFFFFF) },
                { "HyperlinkButtonBorderBrushDisabled", Solid(0x00FFFFFF) },
                { "ComboBoxBackground", Alias("AJut_Brush_PopOutControlBackground") },
                { "ComboBoxBackgroundPointerOver", Alias("AJut_Brush_ControlBackgroundHover") },
                { "ComboBoxBackgroundPressed", Alias("AJut_Brush_ButtonBackgroundPressed") },
                { "ComboBoxForeground", Alias("AJut_Brush_InteractiveTextUnfocused") },
                { "ComboBoxForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "ComboBoxForegroundFocused", Alias("AJut_Color_InteractiveText") },
                { "ComboBoxForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ComboBoxBorderBrush", Alias("AJut_Brush_TextBoxBorder") },
                { "ComboBoxBorderBrushPointerOver", Alias("AJut_Color_PrimaryHighlightBright") },
                { "ComboBoxDropDownBackground", Alias("AJut_Brush_InnerPanelBackground") },
                { "ComboBoxDropDownBorderBrush", Alias("AJut_Brush_ListSelection") },
                { "ComboBoxItemForeground", Alias("AJut_Brush_NormalText") },
                { "ComboBoxItemForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "ComboBoxItemBackgroundPointerOver", Alias("AJut_Brush_ListSelectionBackground") },
                { "ComboBoxItemBackgroundSelected", Alias("AJut_Brush_ListSelection") },
                { "ComboBoxItemForegroundSelected", Alias("AJut_Color_ImportantText") },
                { "ComboBoxBackgroundDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "ComboBoxBackgroundFocused", Alias("AJut_Brush_PopOutControlBackground") },
                { "ComboBoxBackgroundBorderBrushFocused", Alias("AJut_Brush_PrimaryHighlight") },
                { "ComboBoxForegroundPressed", Alias("AJut_Color_InteractiveText") },
                { "ComboBoxForegroundFocusedPressed", Alias("AJut_Color_InteractiveText") },
                { "ComboBoxBorderBrushPressed", Alias("AJut_Brush_PrimaryHighlight") },
                { "ComboBoxBorderBrushDisabled", Alias("AJut_Brush_BorderCommon") },
                { "ComboBoxDropDownGlyphForeground", Alias("AJut_Brush_SymbolForeground") },
                { "ComboBoxDropDownGlyphForegroundFocused", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "ComboBoxDropDownGlyphForegroundFocusedPressed", Alias("AJut_Brush_SymbolForegroundPressed") },
                { "ComboBoxDropDownGlyphForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ComboBoxDropDownForeground", Alias("AJut_Brush_NormalText") },
                { "ComboBoxItemBackground", Solid(0x00FFFFFF) },
                { "ComboBoxItemBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ComboBoxItemBackgroundSelectedUnfocused", Alias("AJut_Brush_ListSelection") },
                { "ComboBoxItemBackgroundSelectedPointerOver", Alias("AJut_Brush_ListItemHover") },
                { "ComboBoxItemBackgroundSelectedPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ComboBoxItemForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "ComboBoxItemForegroundSelectedUnfocused", Alias("AJut_Color_ImportantText") },
                { "ComboBoxItemForegroundSelectedPointerOver", Alias("AJut_Color_ImportantText") },
                { "ComboBoxItemForegroundSelectedPressed", Alias("AJut_Color_HighContrastText") },
                { "ComboBoxItemBorderBrushPointerOver", Alias("AJut_Brush_ListItemHover") },
                { "ComboBoxItemBorderBrushPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ComboBoxItemBorderBrushSelected", Alias("AJut_Brush_ListSelection") },
                { "ComboBoxItemBorderBrushSelectedUnfocused", Alias("AJut_Brush_ListSelection") },
                { "ComboBoxItemBorderBrushSelectedPointerOver", Alias("AJut_Brush_ListItemHover") },
                { "ComboBoxItemBorderBrushSelectedPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "FlyoutPresenterBackground", Alias("AJut_Brush_InnerPanelBackground") },
                { "FlyoutBorderThemeBrush", Alias("AJut_Brush_ListSelection") },
                { "ColorPickerSliderThumbBackground", Alias("AJut_Brush_NormalText") },
                { "ColorPickerSliderThumbBackgroundPointerOver", Alias("AJut_Color_ImportantText") },
                { "ColorPickerSliderThumbBackgroundPressed", Alias("AJut_Brush_PrimaryHighlight") },
                { "SliderOuterThumbBackground", Alias("AJut_Brush_ControlBackground") },
                { "SliderThumbBorderBrush", Alias("AJut_Brush_ButtonBorder") },
                { "TextControlHeaderForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "TextControlPlaceholderForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "SystemControlDescriptionTextForegroundBrush", Alias("AJut_Brush_UnderstatedText") },
                { "NumberBoxPopupBackground", Alias("AJut_Brush_InnerPanelBackground") },
                { "NumberBoxPopupBorderBrush", Alias("AJut_Brush_ListSelection") },
                { "NumberBoxPopupIndicatorForeground", Alias("AJut_Brush_SymbolForeground") },
                { "ToggleSwitchFillOn", Alias("AJut_Brush_PrimaryHighlight") },
                { "ToggleSwitchFillOnPointerOver", Alias("AJut_Brush_PrimaryHighlightBright") },
                { "ToggleSwitchFillOnPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ToggleSwitchKnobFillOn", Solid(0xFFFFFFFF) },
                { "ToggleSwitchKnobFillOnPointerOver", Solid(0xFFFFFFFF) },
                { "ToggleSwitchKnobFillOnPressed", Solid(0xFFEEEEEE) },
                { "ToggleSwitchFillOff", Alias("AJut_Brush_InnerPanelBackground") },
                { "ToggleSwitchFillOffPointerOver", Alias("AJut_Color_InnerPanelBackgroundHover") },
                { "ToggleSwitchFillOffPressed", Alias("AJut_Color_InnerPanelBackground") },
                { "ToggleSwitchStrokeOff", Alias("AJut_Brush_BorderCommon") },
                { "ToggleSwitchStrokeOffPointerOver", Alias("AJut_Color_BorderCommonHover") },
                { "ToggleSwitchStrokeOn", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ToggleSwitchKnobFillOff", Alias("AJut_Color_SymbolForeground") },
                { "ToggleSwitchHeaderForeground", Alias("AJut_Color_NormalText") },
                { "ToggleSwitchContentForeground", Alias("AJut_Brush_NormalText") },
                { "ToggleSwitchHeaderForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ToggleSwitchContentForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ToggleSwitchContainerBackground", Solid(0x00FFFFFF) },
                { "ToggleSwitchContainerBackgroundPointerOver", Solid(0x00FFFFFF) },
                { "ToggleSwitchContainerBackgroundPressed", Solid(0x00FFFFFF) },
                { "ToggleSwitchContainerBackgroundDisabled", Solid(0x00FFFFFF) },
                { "ToggleSwitchStrokeOffPressed", Alias("AJut_Color_BorderCommon") },
                { "ToggleSwitchStrokeOffDisabled", Solid(0x40808080) },
                { "ToggleSwitchFillOffDisabled", Alias("AJut_Color_InnerPanelBackground") },
                { "ToggleSwitchKnobFillOffPointerOver", Alias("AJut_Brush_ImportantText") },
                { "ToggleSwitchKnobFillOffPressed", Alias("AJut_Brush_HighlightText") },
                { "ToggleSwitchKnobFillOffDisabled", Alias("AJut_Color_SymbolForeground", 0.45) },
                { "ToggleSwitchStrokeOnPointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "ToggleSwitchStrokeOnPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ToggleSwitchStrokeOnDisabled", Alias("AJut_Color_PrimaryHighlight", 0.45) },
                { "ToggleSwitchFillOnDisabled", Alias("AJut_Color_PrimaryHighlight", 0.45) },
                { "ToggleSwitchKnobFillOnDisabled", Solid(0xFFFFFFFF, 0.6) },
                { "ToggleSwitchKnobStrokeOn", Solid(0x00FFFFFF) },
                { "ExpanderBorderBrush", Alias("AJut_Brush_BorderCommon") },
                { "ExpanderHeaderBackground", Alias("AJut_Brush_BannerBackground") },
                { "ExpanderHeaderForeground", Alias("AJut_Brush_NormalText") },
                { "ExpanderHeaderForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "ExpanderHeaderBorderBrush", Alias("AJut_Brush_BorderCommon") },
                { "ExpanderContentBackground", Alias("AJut_Brush_PanelBackground") },
                { "ExpanderContentBorderBrush", Alias("AJut_Brush_BorderCommon") },
                { "ExpanderChevronBackground", Solid(0x00FFFFFF) },
                { "ExpanderChevronForeground", Alias("AJut_Brush_SymbolForeground") },
                { "ExpanderHeaderForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "ExpanderHeaderDisabledForeground", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ExpanderHeaderBorderPointerOverBrush", Alias("AJut_Brush_BorderCommonHover") },
                { "ExpanderHeaderBorderPressedBrush", Alias("AJut_Brush_BorderCommonPress") },
                { "ExpanderHeaderDisabledBorderBrush", Alias("AJut_Brush_BorderCommon") },
                { "ExpanderChevronBorderBrush", Solid(0x00FFFFFF) },
                { "ExpanderChevronBorderPointerOverBrush", Solid(0x00FFFFFF) },
                { "ExpanderChevronBorderPressedBrush", Solid(0x00FFFFFF) },
                { "ExpanderChevronPointerOverBackground", Alias("AJut_Brush_MouseInteractionHighlight") },
                { "ExpanderChevronPressedBackground", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "ExpanderChevronPointerOverForeground", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "ExpanderChevronPressedForeground", Alias("AJut_Brush_SymbolForegroundPressed") },
                { "MenuFlyoutPresenterBackground", Alias("AJut_Brush_InnerPanelBackground") },
                { "MenuFlyoutPresenterBorderBrush", Alias("AJut_Brush_BorderCommon") },
                { "MenuFlyoutItemBackground", Solid(0x00FFFFFF) },
                { "MenuFlyoutItemBackgroundPointerOver", Alias("AJut_Brush_ListSelection") },
                { "MenuFlyoutItemBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "MenuFlyoutItemForeground", Alias("AJut_Brush_NormalText") },
                { "MenuFlyoutItemForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "MenuFlyoutSubItemChevron", Alias("AJut_Color_SymbolForeground", 0.6) },
                { "MenuFlyoutSeparatorBackground", Alias("AJut_Brush_BorderCommon") },
                { "MenuFlyoutItemBackgroundBrush", Solid(0x00FFFFFF) },
                { "MenuFlyoutItemBackgroundDisabled", Solid(0x00FFFFFF) },
                { "MenuFlyoutItemForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "MenuFlyoutItemForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "MenuFlyoutItemKeyboardAcceleratorTextForeground", Alias("AJut_Brush_UnderstatedText") },
                { "MenuFlyoutItemKeyboardAcceleratorTextForegroundPointerOver", Alias("AJut_Color_NormalText") },
                { "MenuFlyoutItemKeyboardAcceleratorTextForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "MenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "MenuFlyoutSubItemBackground", Solid(0x00FFFFFF) },
                { "MenuFlyoutSubItemBackgroundBrush", Solid(0x00FFFFFF) },
                { "MenuFlyoutSubItemBackgroundPointerOver", Alias("AJut_Brush_ListSelection") },
                { "MenuFlyoutSubItemBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "MenuFlyoutSubItemBackgroundSubMenuOpened", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "MenuFlyoutSubItemBackgroundDisabled", Solid(0x00FFFFFF) },
                { "MenuFlyoutSubItemForeground", Alias("AJut_Brush_NormalText") },
                { "MenuFlyoutSubItemForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "MenuFlyoutSubItemForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "MenuFlyoutSubItemForegroundSubMenuOpened", Alias("AJut_Color_HighContrastText") },
                { "MenuFlyoutSubItemForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "MenuFlyoutSubItemChevronPointerOver", Alias("AJut_Color_HighlightText", 0.6) },
                { "MenuFlyoutSubItemChevronPressed", Alias("AJut_Brush_HighContrastText") },
                { "MenuFlyoutSubItemChevronSubMenuOpened", Alias("AJut_Brush_HighContrastText") },
                { "MenuFlyoutSubItemChevronDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ToggleMenuFlyoutItemKeyboardAcceleratorTextForeground", Alias("AJut_Brush_UnderstatedText") },
                { "ToggleMenuFlyoutItemKeyboardAcceleratorTextForegroundPointerOver", Alias("AJut_Color_NormalText") },
                { "ToggleMenuFlyoutItemKeyboardAcceleratorTextForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "ToggleMenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ToggleMenuFlyoutItemCheckGlyphForeground", Alias("AJut_Brush_NormalText") },
                { "ToggleMenuFlyoutItemCheckGlyphForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "ToggleMenuFlyoutItemCheckGlyphForegroundPressed", Alias("AJut_Color_HighContrastText") },
                { "ToggleMenuFlyoutItemCheckGlyphForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "MenuBarBackground", Alias("AJut_Brush_BannerBackground") },
                { "MenuBarItemBackground", Solid(0x00FFFFFF) },
                { "MenuBarItemBackgroundPointerOver", Alias("AJut_Brush_ListSelection") },
                { "MenuBarItemBackgroundSelected", Alias("AJut_Brush_ListSelection") },
                { "MenuBarItemBackgroundPressed", Alias("AJut_Brush_PrimaryHighlightDark") },
                { "MenuBarItemForeground", Alias("AJut_Brush_NormalText") },
                { "MenuBarItemBorderBrush", Solid(0x00FFFFFF) },
                { "MenuBarItemBorderBrushPointerOver", Alias("AJut_Brush_BorderCommonHover") },
                { "MenuBarItemBorderBrushPressed", Alias("AJut_Brush_BorderCommonPress") },
                { "MenuBarItemBorderBrushSelected", Alias("AJut_Brush_PrimaryHighlight") },
                { "DropDownButtonForegroundSecondary", Alias("AJut_Brush_SymbolForeground") },
                { "DropDownButtonForegroundSecondaryPointerOver", Alias("AJut_Color_HighlightText") },
                { "DropDownButtonForegroundSecondaryPressed", Alias("AJut_Color_ImportantText") },
                { "CheckBoxCheckBackgroundFillChecked", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckBackgroundFillCheckedPointerOver", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckBackgroundFillCheckedPressed", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckBackgroundStrokeUnchecked", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxCheckBackgroundStrokeUncheckedPointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "CheckBoxCheckGlyphForegroundChecked", Alias("AJut_Brush_NormalText") },
                { "CheckBoxForegroundUnchecked", Alias("AJut_Brush_NormalText") },
                { "CheckBoxBackgroundUnchecked", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushUnchecked", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundFillUnchecked", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckGlyphForegroundUnchecked", Alias("AJut_Brush_ImportantText") },
                { "CheckBoxForegroundUncheckedPointerOver", Alias("AJut_Color_HighlightText") },
                { "CheckBoxBackgroundUncheckedPointerOver", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushUncheckedPointerOver", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundFillUncheckedPointerOver", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckGlyphForegroundUncheckedPointerOver", Alias("AJut_Brush_ImportantText") },
                { "CheckBoxForegroundUncheckedPressed", Alias("AJut_Color_ImportantText") },
                { "CheckBoxBackgroundUncheckedPressed", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushUncheckedPressed", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeUncheckedPressed", Alias("AJut_Brush_BorderCommonPress") },
                { "CheckBoxCheckBackgroundFillUncheckedPressed", Alias("AJut_Brush_ButtonBackgroundPressed") },
                { "CheckBoxCheckGlyphForegroundUncheckedPressed", Alias("AJut_Brush_ImportantText") },
                { "CheckBoxForegroundUncheckedDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "CheckBoxBackgroundUncheckedDisabled", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushUncheckedDisabled", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeUncheckedDisabled", Alias("AJut_Brush_BorderCommon") },
                { "CheckBoxCheckBackgroundFillUncheckedDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "CheckBoxCheckGlyphForegroundUncheckedDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "CheckBoxForegroundChecked", Alias("AJut_Brush_NormalText") },
                { "CheckBoxBackgroundChecked", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushChecked", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeChecked", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxForegroundCheckedPointerOver", Alias("AJut_Color_HighlightText") },
                { "CheckBoxBackgroundCheckedPointerOver", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushCheckedPointerOver", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeCheckedPointerOver", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxCheckGlyphForegroundCheckedPointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "CheckBoxForegroundCheckedPressed", Alias("AJut_Color_ImportantText") },
                { "CheckBoxBackgroundCheckedPressed", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushCheckedPressed", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeCheckedPressed", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxCheckGlyphForegroundCheckedPressed", Alias("AJut_Brush_PrimaryHighlight") },
                { "CheckBoxForegroundCheckedDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "CheckBoxBackgroundCheckedDisabled", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushCheckedDisabled", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeCheckedDisabled", Alias("AJut_Brush_BorderCommon") },
                { "CheckBoxCheckBackgroundFillCheckedDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "CheckBoxCheckGlyphForegroundCheckedDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "CheckBoxForegroundIndeterminate", Alias("AJut_Brush_NormalText") },
                { "CheckBoxBackgroundIndeterminate", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushIndeterminate", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeIndeterminate", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxCheckBackgroundFillIndeterminate", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckGlyphForegroundIndeterminate", Alias("AJut_Brush_NormalText") },
                { "CheckBoxForegroundIndeterminatePointerOver", Alias("AJut_Color_HighlightText") },
                { "CheckBoxBackgroundIndeterminatePointerOver", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushIndeterminatePointerOver", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeIndeterminatePointerOver", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxCheckBackgroundFillIndeterminatePointerOver", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckGlyphForegroundIndeterminatePointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "CheckBoxForegroundIndeterminatePressed", Alias("AJut_Color_ImportantText") },
                { "CheckBoxBackgroundIndeterminatePressed", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushIndeterminatePressed", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeIndeterminatePressed", Alias("AJut_Brush_TextBoxBorder") },
                { "CheckBoxCheckBackgroundFillIndeterminatePressed", Alias("AJut_Brush_TextBoxBackground") },
                { "CheckBoxCheckGlyphForegroundIndeterminatePressed", Alias("AJut_Brush_PrimaryHighlight") },
                { "CheckBoxForegroundIndeterminateDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "CheckBoxBackgroundIndeterminateDisabled", Solid(0x00FFFFFF) },
                { "CheckBoxBorderBrushIndeterminateDisabled", Solid(0x00FFFFFF) },
                { "CheckBoxCheckBackgroundStrokeIndeterminateDisabled", Alias("AJut_Brush_BorderCommon") },
                { "CheckBoxCheckBackgroundFillIndeterminateDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "CheckBoxCheckGlyphForegroundIndeterminateDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "RadioButtonForeground", Alias("AJut_Brush_NormalText") },
                { "RadioButtonOuterEllipseStroke", Alias("AJut_Brush_TextBoxBorder") },
                { "RadioButtonOuterEllipseStrokePointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "RadioButtonOuterEllipseCheckedStroke", Alias("AJut_Brush_TextBoxBorder") },
                { "RadioButtonOuterEllipseCheckedFill", Alias("AJut_Brush_TextBoxBackground") },
                { "RadioButtonCheckGlyphFill", Alias("AJut_Brush_NormalText") },
                { "RadioButtonBackground", Solid(0x00FFFFFF) },
                { "RadioButtonBorderBrush", Solid(0x00FFFFFF) },
                { "RadioButtonOuterEllipseFill", Alias("AJut_Brush_TextBoxBackground") },
                { "RadioButtonCheckGlyphStroke", Alias("AJut_Brush_NormalText") },
                { "RadioButtonCheckGlyphStrokeChecked", Alias("AJut_Brush_NormalText") },
                { "RadioButtonForegroundPointerOver", Alias("AJut_Color_HighlightText") },
                { "RadioButtonBackgroundPointerOver", Solid(0x00FFFFFF) },
                { "RadioButtonBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "RadioButtonOuterEllipseFillPointerOver", Alias("AJut_Brush_TextBoxBackground") },
                { "RadioButtonOuterEllipseCheckedStrokePointerOver", Alias("AJut_Brush_TextBoxBorder") },
                { "RadioButtonOuterEllipseCheckedFillPointerOver", Alias("AJut_Brush_TextBoxBackground") },
                { "RadioButtonCheckGlyphFillPointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "RadioButtonCheckGlyphStrokePointerOver", Alias("AJut_Brush_PrimaryHighlight") },
                { "RadioButtonForegroundPressed", Alias("AJut_Color_ImportantText") },
                { "RadioButtonBackgroundPressed", Solid(0x00FFFFFF) },
                { "RadioButtonBorderBrushPressed", Solid(0x00FFFFFF) },
                { "RadioButtonOuterEllipseStrokePressed", Alias("AJut_Brush_BorderCommonPress") },
                { "RadioButtonOuterEllipseFillPressed", Alias("AJut_Brush_ButtonBackgroundPressed") },
                { "RadioButtonOuterEllipseCheckedStrokePressed", Alias("AJut_Brush_TextBoxBorder") },
                { "RadioButtonOuterEllipseCheckedFillPressed", Alias("AJut_Brush_TextBoxBackground") },
                { "RadioButtonCheckGlyphFillPressed", Alias("AJut_Brush_PrimaryHighlight") },
                { "RadioButtonCheckGlyphStrokePressed", Alias("AJut_Brush_PrimaryHighlight") },
                { "RadioButtonForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "RadioButtonBackgroundDisabled", Solid(0x00FFFFFF) },
                { "RadioButtonBorderBrushDisabled", Solid(0x00FFFFFF) },
                { "RadioButtonOuterEllipseStrokeDisabled", Alias("AJut_Brush_BorderCommon") },
                { "RadioButtonOuterEllipseFillDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "RadioButtonOuterEllipseCheckedStrokeDisabled", Alias("AJut_Brush_BorderCommon") },
                { "RadioButtonOuterEllipseCheckedFillDisabled", Alias("AJut_Brush_ControlBackgroundDisabled") },
                { "RadioButtonCheckGlyphFillDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "RadioButtonCheckGlyphStrokeDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ScrollViewerScrollBarSeparatorBackground", Solid(0x00FFFFFF) },
                { "ScrollBarBackground", Solid(0x00FFFFFF) },
                { "ScrollBarBackgroundPointerOver", Solid(0x00FFFFFF) },
                { "ScrollBarBackgroundDisabled", Solid(0x00FFFFFF) },
                { "ScrollBarForeground", Solid(0x00FFFFFF) },
                { "ScrollBarBorderBrush", Solid(0x00FFFFFF) },
                { "ScrollBarBorderBrushPointerOver", Solid(0x00FFFFFF) },
                { "ScrollBarBorderBrushDisabled", Solid(0x00FFFFFF) },
                { "ScrollBarButtonBackground", Solid(0x00FFFFFF) },
                { "ScrollBarButtonBorderBrush", Solid(0x00FFFFFF) },
                { "ScrollBarButtonArrowForeground", Alias("AJut_Brush_SymbolForeground") },
                { "ScrollBarButtonArrowForegroundPointerOver", Alias("AJut_Brush_SymbolForegroundHighlight") },
                { "ScrollBarButtonArrowForegroundPressed", Alias("AJut_Brush_SymbolForegroundPressed") },
                { "ScrollBarButtonArrowForegroundDisabled", Alias("AJut_Color_UnderstatedText", 0.45) },
                { "ScrollBarTrackFill", Alias("AJut_Brush_TrackBackground") },
                { "ScrollBarTrackFillPointerOver", Alias("AJut_Brush_TrackBackground") },
                { "ScrollBarTrackFillDisabled", Alias("AJut_Brush_TrackBackground") },
                { "ScrollBarTrackStroke", Alias("AJut_Brush_BorderCommon") },
                { "ScrollBarTrackStrokePointerOver", Alias("AJut_Brush_BorderCommon") },
                { "ScrollBarTrackStrokeDisabled", Alias("AJut_Brush_BorderCommon") },
                { "ScrollBarThumbBackground", Alias("AJut_Brush_BorderCommonHover") },
                { "ScrollBarPanningThumbBackground", Alias("AJut_Brush_BorderCommonHover") },
                { "ScrollBarThumbBorderBrush", Solid(0x00FFFFFF) },
                { "ScrollBarThumbFillDisabled", Alias("AJut_Brush_BorderCommon") },
                { "ScrollBarPanningThumbBackgroundDisabled", Alias("AJut_Brush_BorderCommon") },
                { "ToolTipBackgroundBrush", Alias("AJut_Brush_ToolTipBackground") },
                { "ToolTipForegroundBrush", Alias("AJut_Brush_NormalText") },
                { "ToolTipBorderBrush", Alias("AJut_Brush_BorderCommon") },
            };
        }
    }
}
