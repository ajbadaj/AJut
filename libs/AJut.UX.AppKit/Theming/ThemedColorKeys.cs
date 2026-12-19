namespace AJut.UX.Theming
{
    using System;
    using AJut.UX.Helpers;
    using AppKit;

    // ===========[ ThemedColorKeys ]============================================
    // Every color key AJut's AppKit controls draw with, and the color each one shows when no theme
    // is loaded. This is the AppKit counterpart to WinUI3's AJutCustomControlStylingDefaults.xaml.
    //
    // The themed half is not here. Which palette entry a key resolves to when a theme is loaded
    // lives in AJut.UX (AJutThemeKeys and the palette tables), shared by every stack, so a key
    // means the same thing everywhere. The keys below use those shared names. The few that only
    // AppKit has (WinUI3 draws them from properties with no theme key) get an alias straight to a
    // palette key here, since no shared table knows them.
    //
    // Unthemed defaults are macOS system colors wherever one fits, so an unthemed AJut control
    // sits among stock AppKit controls without standing out. A literal is used only where WinUI3
    // also uses a literal and macOS has no matching system color (the close-hover red, for one).
    public static class ThemedColorKeys
    {
        // ===========[ ThemedWindow ]==========================================
        /// <summary>Window border while another window is key</summary>
        public const string ThemedWindow_InactiveBorder = "AJut_ThemedWindowRootControl_InactiveBorderBrush";

        /// <summary>Window border while the pointer is over the close button, the warning that a click closes the window</summary>
        public const string ThemedWindow_CloseHoverBorder = "AJut_ThemedWindowRootControl_CloseHoverBorderBrush";

        /// <summary>Title strip background while the window is key</summary>
        public const string ThemedWindow_ActiveTitleBarBackground = "AJut_ThemedWindowRootControl_ActiveTitleBarBackground";

        /// <summary>Title strip background while another window is key</summary>
        public const string ThemedWindow_InactiveTitleBarBackground = "AJut_ThemedWindowRootControl_InactiveTitlebarBackground";

        /// <summary>Window border while the window is key. AppKit only: WinUI3 takes this from the window's own BorderBrush.</summary>
        public const string ThemedWindow_ActiveBorder = "AJut_ThemedWindow_ActiveBorderBrush";

        /// <summary>Title text. AppKit only: WinUI3's title is whatever content the app puts in its title bar.</summary>
        public const string ThemedWindow_TitleForeground = "AJut_ThemedWindow_TitleForeground";

        /// <summary>The window's body background, under its contents. AppKit only: WinUI3 leaves it to the window's content.</summary>
        public const string ThemedWindow_Background = "AJut_ThemedWindow_Background";

        // ===========[ ThemedSplitView ]=======================================
        /// <summary>The divider between split panes. Its WinUI3 counterpart is GridSplitter's background.</summary>
        public const string Splitter_Divider = "AJut_ThemedSplitView_DividerBrush";

        // ===========[ AJutToolbar ]===========================================
        // AppKit only, each aliased to its MobileLook.AJutToolbar palette key. Unthemed, the bar draws
        // nothing of its own (only a border color set on it shows), and its separators take macOS's
        // separator color.

        /// <summary>The bar's fill</summary>
        public const string AJutToolbar_Surface = "AJut_AJutToolbar_Surface";

        /// <summary>The bar's border</summary>
        public const string AJutToolbar_Border = "AJut_AJutToolbar_Border";

        /// <summary>The line a separator draws across the bar</summary>
        public const string AJutToolbar_Separator = "AJut_AJutToolbar_Separator";

        // ===========[ AutoGrid ]==============================================
        /// <summary>The border around an AutoGrid given a BorderThickness: the common border color, as WPF's other borders take</summary>
        public const string AutoGrid_Border = "AJut_AutoGrid_BorderBrush";

        // ===========[ GeometryButton ]========================================
        // The fills are AppKit only, each aliased to the Button* key the WinUI3 GeometryButton uses
        // for that state. They are separate keys because unthemed, a Button* key means a button
        // face, and a shape filled with a button face color barely shows; unthemed, these are label
        // colors instead. The traces are shared keys, the WinUI3 GeometryButton's: the shape's
        // outline is part of the glyph, so they take the common borders, which the touch palettes
        // leave alone, rather than the button borders, which touch takes off.

        /// <summary>The shape's fill at rest</summary>
        public const string GeometryButton_Fill = "AJut_GeometryButton_Fill";

        /// <summary>The shape's fill with the pointer over it</summary>
        public const string GeometryButton_FillPointerOver = "AJut_GeometryButton_FillPointerOver";

        /// <summary>The shape's fill while pressed</summary>
        public const string GeometryButton_FillPressed = "AJut_GeometryButton_FillPressed";

        /// <summary>The shape's fill while disabled</summary>
        public const string GeometryButton_FillDisabled = "AJut_GeometryButton_FillDisabled";

        /// <summary>The traced outline at rest. Shared key.</summary>
        public const string GeometryButton_Trace = "AJut_GeometryButton_Trace";

        /// <summary>The traced outline with the pointer over it. Shared key.</summary>
        public const string GeometryButton_TracePointerOver = "AJut_GeometryButton_TracePointerOver";

        /// <summary>The traced outline while pressed. Shared key.</summary>
        public const string GeometryButton_TracePressed = "AJut_GeometryButton_TracePressed";

        /// <summary>The traced outline while disabled. Shared key.</summary>
        public const string GeometryButton_TraceDisabled = "AJut_GeometryButton_TraceDisabled";

        // The title drawn over the shape, AppKit only, each aliased to the ButtonForeground* key the WinUI3
        // GeometryButton's content takes for that state. Unthemed the shape is a label color, so the title is the
        // window background, which reads on a label gray in light and dark alike.

        /// <summary>The title at rest</summary>
        public const string GeometryButton_Foreground = "AJut_GeometryButton_Foreground";

        /// <summary>The title with the pointer over it</summary>
        public const string GeometryButton_ForegroundPointerOver = "AJut_GeometryButton_ForegroundPointerOver";

        /// <summary>The title while pressed</summary>
        public const string GeometryButton_ForegroundPressed = "AJut_GeometryButton_ForegroundPressed";

        /// <summary>The title while disabled</summary>
        public const string GeometryButton_ForegroundDisabled = "AJut_GeometryButton_ForegroundDisabled";

        // A toggling GeometryButton, checked: AppKit only, each aliased to the ToggleButton*Checked* key the WinUI3
        // GeometryButton's checked slots take. Unthemed, the fill is the control accent and the title the text that reads
        // on it. The checked trace keeps the unchecked state's trace keys, since the fill already says it is checked.

        /// <summary>The shape's fill while checked</summary>
        public const string GeometryButton_FillChecked = "AJut_GeometryButton_FillChecked";

        /// <summary>The shape's fill while checked, with the pointer over it</summary>
        public const string GeometryButton_FillCheckedPointerOver = "AJut_GeometryButton_FillCheckedPointerOver";

        /// <summary>The shape's fill while checked and pressed</summary>
        public const string GeometryButton_FillCheckedPressed = "AJut_GeometryButton_FillCheckedPressed";

        /// <summary>The shape's fill while checked and disabled</summary>
        public const string GeometryButton_FillCheckedDisabled = "AJut_GeometryButton_FillCheckedDisabled";

        /// <summary>The title while checked</summary>
        public const string GeometryButton_ForegroundChecked = "AJut_GeometryButton_ForegroundChecked";

        /// <summary>The title while checked, with the pointer over it</summary>
        public const string GeometryButton_ForegroundCheckedPointerOver = "AJut_GeometryButton_ForegroundCheckedPointerOver";

        /// <summary>The title while checked and pressed</summary>
        public const string GeometryButton_ForegroundCheckedPressed = "AJut_GeometryButton_ForegroundCheckedPressed";

        /// <summary>The title while checked and disabled</summary>
        public const string GeometryButton_ForegroundCheckedDisabled = "AJut_GeometryButton_ForegroundCheckedDisabled";

        // ===========[ BrushButton ]===========================================
        // AppKit only, each aliased to the Button* key the WinUI3 BrushButton's default style uses
        // for that part and state. Unthemed, they are macOS control colors, with translucent label
        // grays for hover and pressed since macOS has no hover or pressed face color of its own.

        public const string BrushButton_NormalBackground = "AJut_BrushButton_NormalBackground";
        public const string BrushButton_NormalForeground = "AJut_BrushButton_NormalForeground";
        public const string BrushButton_NormalBorder = "AJut_BrushButton_NormalBorder";
        public const string BrushButton_PointerOverBackground = "AJut_BrushButton_PointerOverBackground";
        public const string BrushButton_PointerOverForeground = "AJut_BrushButton_PointerOverForeground";
        public const string BrushButton_PointerOverBorder = "AJut_BrushButton_PointerOverBorder";
        public const string BrushButton_PressedBackground = "AJut_BrushButton_PressedBackground";
        public const string BrushButton_PressedForeground = "AJut_BrushButton_PressedForeground";
        public const string BrushButton_PressedBorder = "AJut_BrushButton_PressedBorder";
        public const string BrushButton_DisabledBackground = "AJut_BrushButton_DisabledBackground";
        public const string BrushButton_DisabledForeground = "AJut_BrushButton_DisabledForeground";
        public const string BrushButton_DisabledBorder = "AJut_BrushButton_DisabledBorder";

        // ===========[ AJutToggleButton ]======================================
        // AppKit only, each aliased to the ToggleButton*Checked* key WinUI3's stock ToggleButton takes for that part and
        // state: an AJutToggleButton's checked set, as a plain box. Its unchecked set is the BrushButton keys above.
        // Unthemed, checked is the control accent, outlined in it, with the text that reads on it.
        public const string ToggleButton_CheckedBackground = "AJut_ToggleButton_CheckedBackground";
        public const string ToggleButton_CheckedPointerOverBackground = "AJut_ToggleButton_CheckedPointerOverBackground";
        public const string ToggleButton_CheckedPressedBackground = "AJut_ToggleButton_CheckedPressedBackground";
        public const string ToggleButton_CheckedDisabledBackground = "AJut_ToggleButton_CheckedDisabledBackground";
        public const string ToggleButton_CheckedForeground = "AJut_ToggleButton_CheckedForeground";
        public const string ToggleButton_CheckedPointerOverForeground = "AJut_ToggleButton_CheckedPointerOverForeground";
        public const string ToggleButton_CheckedPressedForeground = "AJut_ToggleButton_CheckedPressedForeground";
        public const string ToggleButton_CheckedDisabledForeground = "AJut_ToggleButton_CheckedDisabledForeground";
        public const string ToggleButton_CheckedBorder = "AJut_ToggleButton_CheckedBorder";
        public const string ToggleButton_CheckedPointerOverBorder = "AJut_ToggleButton_CheckedPointerOverBorder";
        public const string ToggleButton_CheckedPressedBorder = "AJut_ToggleButton_CheckedPressedBorder";
        public const string ToggleButton_CheckedDisabledBorder = "AJut_ToggleButton_CheckedDisabledBorder";

        // ===========[ Symbol colored buttons ]================================
        // Shared keys, the WinUI3 ones: an AJutButton with IsSymbolColored, the look of WPF's symbol buttons. Only the
        // content shows at rest; pointed at and pressed it fills with the primary highlight, and checked with the dark
        // highlight. No border.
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

        // ===========[ AutoBrushButton ]=======================================
        /// <summary>
        /// The accent an AutoBrushButton derives its colors from when none is set. Shared key, the one WinUI3's
        /// AutoBrushButton takes: the AJut accent with the theme loaded, and the macOS accent the user picks without it.
        /// </summary>
        public const string AutoBrushButton_Accent = "SystemAccentColor";

        // ===========[ ToggleStrip ]===========================================
        // The button backgrounds are shared keys (WinUI3's AJutThemeMapAliasing has them, and the
        // resting checked one is a gradient), and so is the name's color over the pointer-over and
        // pressed fills. The strip's own background and border, and the other name colors, are AppKit
        // only: WinUI3 sets those through style setters rather than keys.

        public const string ToggleStripButton_PointerOverBackground = "AJut_ToggleStripButton_PointerOverBackground";
        public const string ToggleStripButton_PressedBackground = "AJut_ToggleStripButton_PressedBackground";
        public const string ToggleStripButton_CheckedBackground = "AJut_ToggleStripButton_CheckedBackground";
        public const string ToggleStripButton_CheckedPointerOverBackground = "AJut_ToggleStripButton_CheckedPointerOverBackground";
        public const string ToggleStripButton_CheckedPressedBackground = "AJut_ToggleStripButton_CheckedPressedBackground";

        /// <summary>A selected item's fill while the strip is disabled: the muted primary. Shared with WinUI3.</summary>
        public const string ToggleStripButton_CheckedDisabledBackground = "AJut_ToggleStripButton_CheckedDisabledBackground";

        /// <summary>An item's name over the pointer-over and pressed fills. Shared with WinUI3.</summary>
        public const string ToggleStripButton_HighlightForeground = "AJut_ToggleStripButton_HighlightForeground";

        /// <summary>Every item's name while the strip is disabled: the understated text, faded. Shared with WinUI3.</summary>
        public const string ToggleStrip_DisabledForeground = "AJut_ToggleStrip_DisabledForeground";

        /// <summary>An item's name while it is not selected. AppKit only.</summary>
        public const string ToggleStripButton_Foreground = "AJut_ToggleStripButton_Foreground";

        /// <summary>An item's name while it is selected. AppKit only: unthemed, it sits on the accent color, so it is white.</summary>
        public const string ToggleStripButton_CheckedForeground = "AJut_ToggleStripButton_CheckedForeground";

        /// <summary>The strip's background behind its items. AppKit only.</summary>
        public const string ToggleStrip_Background = "AJut_ToggleStrip_Background";

        /// <summary>The strip's outline and the separators between items. AppKit only.</summary>
        public const string ToggleStrip_Border = "AJut_ToggleStrip_Border";

        /// <summary>The strip's background while it is disabled: the flat fill a disabled ComboBox takes, as on every stack. AppKit only.</summary>
        public const string ToggleStrip_DisabledBackground = "AJut_ToggleStrip_DisabledBackground";

        /// <summary>The strip's outline and the separators between items while it is disabled: a disabled ComboBox's border. AppKit only.</summary>
        public const string ToggleStrip_DisabledBorder = "AJut_ToggleStrip_DisabledBorder";

        // ===========[ NumericEditor ]=========================================
        // WinUI3's NumericEditor look. The AppKit only keys alias the palette keys WinUI3's template and themed style read.

        /// <summary>The frame's border while the field has focus. Shared key.</summary>
        public const string NumericEditor_FocusBorder = "AJut_NumericEditor_FocusBorderBrush";

        /// <summary>The frame's border at rest. Shared key.</summary>
        public const string NumericEditor_NormalBorder = "AJut_NumericEditor_NormalBorderBrush";

        /// <summary>The frame's border while the mouse is over it, focused or not. Shared key.</summary>
        public const string NumericEditor_PointerOverBorder = AJutThemeKeys.NumericEditor_PointerOverBorderBrush;

        /// <summary>The frame's border, and the warning glyph beside the number, while the text is out of range. Shared key.</summary>
        public const string NumericEditor_ErrorBorder = "AJut_NumericEditor_ErrorBrush";

        /// <summary>The frame's surface, a gradient themed: WinUI3's themed Background, the pop-out surface. AppKit only.</summary>
        public const string NumericEditor_FrameBackground = "AJut_NumericEditor_FrameBackground";

        /// <summary>The frame's surface while the editor is read-only, its disabled look: a disabled control's background. AppKit only.</summary>
        public const string NumericEditor_ReadOnlyFrameBackground = "AJut_NumericEditor_ReadOnlyFrameBackground";

        /// <summary>The frame's border while the editor is read-only, with no hover or focus change: a text box's border. Shared key, the one MobileLook.NumericEditor.FrameBorderFor gives read-only.</summary>
        public const string NumericEditor_ReadOnlyBorder = MobileLook.NumericEditor.FrameBorderDisabled;

        /// <summary>The well the number sits in: WinUI3's themed TextBoxBackground. AppKit only.</summary>
        public const string NumericEditor_TextBoxBackground = "AJut_NumericEditor_TextBoxBackground";

        /// <summary>The typed text. AppKit only.</summary>
        public const string NumericEditor_Text = "AJut_NumericEditor_Text";

        /// <summary>The number, and the "#" mark, while the editor is read-only. AppKit only.</summary>
        public const string NumericEditor_ReadOnlyText = "AJut_NumericEditor_ReadOnlyText";

        /// <summary>The label in front of the frame, when one is given. AppKit only.</summary>
        public const string NumericEditor_Label = "AJut_NumericEditor_Label";

        /// <summary>The "#" mark under the step buttons, which WinUI3 draws in the editor's foreground. AppKit only.</summary>
        public const string NumericEditor_Mark = "AJut_NumericEditor_Mark";

        /// <summary>The increase button's fill under the mouse, drawn at the button's 0.7 opacity. Shared key.</summary>
        public const string NumericEditor_IncreasePointerOverFill = AJutThemeKeys.NumericEditor_IncreasePointerOverBackground;

        /// <summary>The decrease button's fill under the mouse, drawn at the button's 0.7 opacity. Shared key.</summary>
        public const string NumericEditor_DecreasePointerOverFill = AJutThemeKeys.NumericEditor_DecreasePointerOverBackground;

        // ===========[ FlatTreeListView ]======================================
        /// <summary>A selected row's leading strip and outline while its window is key. Shared key.</summary>
        public const string FlatTree_Selection = "AJut_FlatTree_SelectionBrush";

        /// <summary>A selected row's leading strip and outline while the list is not the focused control of the key window. Shared key.</summary>
        public const string FlatTree_SelectionUnfocused = "AJut_FlatTree_SelectionBrushUnfocused";

        /// <summary>A selected row's fill. Shared key.</summary>
        public const string FlatTree_SelectionBackground = "AJut_FlatTree_SelectionBackground";

        /// <summary>A selected row's leading strip and outline while the pointer is over it; its fill stays. Shared key.</summary>
        public const string FlatTree_SelectionPointerOver = "AJut_FlatTree_SelectionPointerOverBrush";

        /// <summary>The fill of the row under the pointer. Shared key.</summary>
        public const string FlatTree_HoverBackground = "AJut_FlatTree_HoverBackground";

        /// <summary>The outline of the row under the pointer. Shared key.</summary>
        public const string FlatTree_HoverBorder = "AJut_FlatTree_HoverBorderBrush";

        /// <summary>The line drawn where a dragged row will land. Shared key.</summary>
        public const string FlatTree_DragInsertionLine = "AJut_FlatTree_DragInsertionLine";

        /// <summary>The dashed line from the drop's parent row to the insertion line. Shared key.</summary>
        public const string FlatTree_DragParentConnector = "AJut_FlatTree_DragParentConnector";

        /// <summary>The drop's parent row's chevron while a drag is over it. Shared key.</summary>
        public const string FlatTree_DragTargetHighlight = "AJut_FlatTree_DragTargetHighlight";

        /// <summary>The expand/collapse chevron. Themed, it is the symbol foreground the WinUI3 tree's chevron uses. AppKit only.</summary>
        public const string FlatTree_ExpanderGlyph = "AJut_FlatTree_ExpanderGlyph";

        /// <summary>The chevron while the pointer is over it or it is pressed, lighter than at rest. Shared key.</summary>
        public const string FlatTree_ExpanderGlyphPointerOver = "AJut_FlatTreeItemRow_ExpanderGlyphPointerOverForeground";

        /// <summary>The fill behind the chevron while the pointer is over it. Shared key.</summary>
        public const string FlatTree_ExpanderPointerOverBackground = "AJut_FlatTreeItemRow_ExpanderPointerOverBackground";

        /// <summary>The fill behind the chevron while it is pressed. Shared key.</summary>
        public const string FlatTree_ExpanderPressedBackground = "AJut_FlatTreeItemRow_ExpanderPressedBackground";

        /// <summary>The list's fill. AppKit only: WinUI3's theme style sets FlatTreeListControl's Background, clear without a theme.</summary>
        public const string FlatTree_ListBackground = "AJut_FlatTree_ListBackground";

        /// <summary>The list's outline. AppKit only: WinUI3's theme style sets FlatTreeListControl's BorderBrush, none without a theme.</summary>
        public const string FlatTree_ListBorder = "AJut_FlatTree_ListBorder";

        /// <summary>The fill of the label that follows the pointer while rows are dragged. Shared key.</summary>
        public const string FlatTree_DragGhostBackground = "AJut_FlatTree_DragGhostBackground";

        /// <summary>The outline of the label that follows the pointer while rows are dragged. Shared key.</summary>
        public const string FlatTree_DragGhostBorder = "AJut_FlatTree_DragGhostBorderBrush";

        /// <summary>The text of the label that follows the pointer while rows are dragged. Shared key.</summary>
        public const string FlatTree_DragGhostForeground = "AJut_FlatTree_DragGhostForeground";

        // ===========[ PropertyGrid ]==========================================
        /// <summary>A property row's name, and, faded, its subtitle, a list element's header text and a list's element count. Shared key.</summary>
        public const string PropertyGridRow_LabelForeground = "AJut_PropertyGridItemRow_LabelForeground";

        /// <summary>The leading nub and outline around a selected row's label. Shared key.</summary>
        public const string PropertyGridRow_SelectionBorder = "AJut_PropertyGridItemRow_SelectionBorderBrush";

        /// <summary>The line the label splitter shows over the label and editor boundary. Shared key.</summary>
        public const string PropertyGrid_LabelSplitter = "AJut_PropertyGrid_LabelSplitterBrush";

        /// <summary>The "Not set" text of a null nullable value. Shared key.</summary>
        public const string NullableEditor_NotSetForeground = "AJut_NullableEditor_NotSetForeground";

        /// <summary>The shade over a null nullable value's dimmed editor. Shared key, the same dark shade in every theme.</summary>
        public const string NullableEditor_OverlayBackground = "AJut_NullableEditor_OverlayBackground";

        // ===========[ ColorEditIngressControl ]===============================
        /// <summary>The swatch border at rest. Shared key.</summary>
        public const string ColorEditIngress_NormalBorder = "AJut_ColorEditIngressControl_NormalBorderBrush";

        /// <summary>The swatch border while it has the color panel. Shared key.</summary>
        public const string ColorEditIngress_HighlightBorder = "AJut_ColorEditIngressControl_HighlightBorderBrush";

        // ===========[ DockZoneView ]==========================================
        /// <summary>An empty zone's fill. Shared key.</summary>
        public const string DockZone_EmptyBackground = "AJut_DockZone_EmptyBackground";

        /// <summary>An empty zone's outline. Shared key.</summary>
        public const string DockZone_EmptyBorder = "AJut_DockZone_EmptyBorderBrush";

        /// <summary>An empty zone's placeholder text. Shared key.</summary>
        public const string DockZone_EmptyForeground = "AJut_DockZone_EmptyForeground";

        /// <summary>A panel zone's fill. AppKit only: WinUI3 sets it on DockLeafLayout by style.</summary>
        public const string DockZone_PanelBackground = "AJut_DockZone_PanelBackground";

        /// <summary>A panel zone's outline, the line between its header and its content, and the tabs' edges. AppKit only: WinUI3 sets it on DockLeafLayout and DockTabItem by style.</summary>
        public const string DockZone_PanelBorder = "AJut_DockZone_PanelBorderBrush";

        /// <summary>The header bar above the shown panel, a level apart from the panel, as the unselected tabs are. AppKit only.</summary>
        public const string DockZone_HeaderBackground = "AJut_DockZone_HeaderBackground";

        /// <summary>Header and tab titles, and the close X beside them. AppKit only.</summary>
        public const string DockZone_HeaderForeground = "AJut_DockZone_HeaderForeground";

        /// <summary>The header bar while its panel is the one being typed into. AppKit only: WinUI3 sets it on DockLeafLayout by style.</summary>
        public const string DockZone_HeaderFocusedBackground = "AJut_DockZone_HeaderFocusedBackground";

        /// <summary>The header's title and close X while its panel is the one being typed into. AppKit only.</summary>
        public const string DockZone_HeaderFocusedForeground = "AJut_DockZone_HeaderFocusedForeground";

        /// <summary>
        /// The tab strip behind the tabs: clear themed or not, as WinUI3's TabStripBackground is, so the strip shows what
        /// is behind the zone. AppKit only; give it a default or an alias to fill the strip.
        /// </summary>
        public const string DockZone_TabStripBackground = "AJut_DockZone_TabStripBackground";

        /// <summary>An unselected tab, a level apart from the panel, as the header is. AppKit only.</summary>
        public const string DockZone_TabBackground = "AJut_DockZone_TabBackground";

        /// <summary>The selected tab, in the panel's own fill so the tab reads as part of the panel above it. AppKit only.</summary>
        public const string DockZone_SelectedTabBackground = "AJut_DockZone_SelectedTabBackground";

        /// <summary>
        /// The fill over a tab, selected or not, while the pointer is over it: the muted primary, which says the tab can
        /// be dragged off. AppKit only: WinUI3 sets it on DockTabItem by style.
        /// </summary>
        public const string DockZone_TabPointerOverBackground = "AJut_DockZone_TabPointerOverBackground";

        /// <summary>The line where a tab dragged along the strip will land. Shared key.</summary>
        public const string DockZone_DragInsertLine = "AJut_DockZone_DragInsertLineBrush";

        /// <summary>The copy of a tab that follows the pointer while it is dragged along the strip. Shared key.</summary>
        public const string DockZone_DragGhostBackground = "AJut_DockZone_DragGhostBackground";

        /// <summary>The outline of the copy of a tab that follows the pointer along the strip. Shared key.</summary>
        public const string DockZone_DragGhostBorder = "AJut_DockZone_DragGhostBorderBrush";

        // ===========[ DockDropOverlayView ]===================================
        // Shared keys, the WinUI3 DockDropInsertionDriverWidget's

        public const string DockDropWidget_BorderIdle = "AJut_DockDropInsertionDriverWidget_BorderIdleBrush";
        public const string DockDropWidget_BackgroundIdle = "AJut_DockDropInsertionDriverWidget_BackgroundIdleBrush";
        public const string DockDropWidget_GlyphIdle = "AJut_DockDropInsertionDriverWidget_GlyphIdleBrush";
        public const string DockDropWidget_BorderEngaged = "AJut_DockDropInsertionDriverWidget_BorderEngagedBrush";
        public const string DockDropWidget_BackgroundEngaged = "AJut_DockDropInsertionDriverWidget_BackgroundEngagedBrush";
        public const string DockDropWidget_GlyphEngaged = "AJut_DockDropInsertionDriverWidget_GlyphEngagedBrush";

        // ===========[ DockPanelToolbarView ]==================================
        // Shared keys, the WinUI3 toolbar's and buttons'

        public const string DockPanelToolbar_Background = "AJut_DockPanelToolbar_NormalBackground";
        public const string DockPanelToolbar_Border = "AJut_DockPanelToolbar_NormalBorderBrush";

        public const string DockPanelAddButton_NormalBackground = "AJut_DockPanelAddButton_NormalBackground";
        public const string DockPanelAddButton_NormalBorder = "AJut_DockPanelAddButton_NormalBorderBrush";
        public const string DockPanelAddButton_NormalForeground = "AJut_DockPanelAddButton_NormalForeground";
        public const string DockPanelAddButton_PointerOverBackground = "AJut_DockPanelAddButton_PointerOverBackground";
        public const string DockPanelAddButton_PressedBackground = "AJut_DockPanelAddButton_PressedBackground";
        public const string DockPanelAddButton_PressedForeground = "AJut_DockPanelAddButton_PressedForeground";

        /// <summary>The small plus marking an add button</summary>
        public const string DockPanelAddButton_PlusOverlayForeground = "AJut_DockPanelAddButton_PlusOverlayForeground";

        public const string DockPanelToggleButton_NormalBackground = "AJut_DockPanelToggleButton_NormalBackground";
        public const string DockPanelToggleButton_NormalBorder = "AJut_DockPanelToggleButton_NormalBorderBrush";
        public const string DockPanelToggleButton_NormalForeground = "AJut_DockPanelToggleButton_NormalForeground";
        public const string DockPanelToggleButton_PointerOverBackground = "AJut_DockPanelToggleButton_PointerOverBackground";
        public const string DockPanelToggleButton_PressedBackground = "AJut_DockPanelToggleButton_PressedBackground";
        public const string DockPanelToggleButton_PressedForeground = "AJut_DockPanelToggleButton_PressedForeground";
        public const string DockPanelToggleButton_CheckedBackground = "AJut_DockPanelToggleButton_CheckedBackground";
        public const string DockPanelToggleButton_CheckedBorder = "AJut_DockPanelToggleButton_CheckedBorderBrush";
        public const string DockPanelToggleButton_CheckedForeground = "AJut_DockPanelToggleButton_CheckedForeground";
        public const string DockPanelToggleButton_CheckedPointerOverBackground = "AJut_DockPanelToggleButton_CheckedPointerOverBackground";
        public const string DockPanelToggleButton_CheckedPointerOverBorder = "AJut_DockPanelToggleButton_CheckedPointerOverBorderBrush";
        public const string DockPanelToggleButton_CheckedPointerOverForeground = "AJut_DockPanelToggleButton_CheckedPointerOverForeground";
        public const string DockPanelToggleButton_CheckedPressedBackground = "AJut_DockPanelToggleButton_CheckedPressedBackground";
        public const string DockPanelToggleButton_CheckedPressedBorder = "AJut_DockPanelToggleButton_CheckedPressedBorderBrush";
        public const string DockPanelToggleButton_CheckedPressedForeground = "AJut_DockPanelToggleButton_CheckedPressedForeground";

        // ===========[ DockTabScrollButton ]===================================
        // The arrows at either end of a dock tab strip with more tabs than fit. The fills are shared keys, the WinUI3
        // DockTabScrollButton's; the arrow is AppKit only, since WinUI3's takes the dock's text color by inheritance.

        /// <summary>A tab strip scroll arrow. AppKit only: WinUI3's inherits the dock's normal text.</summary>
        public const string DockTabScrollButton_Glyph = "AJut_DockTabScrollButton_Glyph";

        /// <summary>A tab strip scroll arrow's fill with the pointer over it. Shared key.</summary>
        public const string DockTabScrollButton_HoverBackground = "AJut_DockTabScrollButton_HoverBackground";

        /// <summary>A tab strip scroll arrow's fill while pressed. Shared key.</summary>
        public const string DockTabScrollButton_PressedBackground = "AJut_DockTabScrollButton_PressedBackground";

        // ===========[ DockCloseButton ]=======================================
        // The X on a dock panel's header and on each closable tab. The fills are shared keys, the WinUI3 DockCloseButton's;
        // the X takes the header text, DockZone_HeaderForeground, as WinUI3's inherits the text beside it.

        /// <summary>A dock close X's fill with the pointer over it. Shared key.</summary>
        public const string DockCloseButton_HoverBackground = "AJut_DockCloseButton_HoverBackground";

        /// <summary>A dock close X's fill while pressed. Shared key.</summary>
        public const string DockCloseButton_PressedBackground = "AJut_DockCloseButton_PressedBackground";

        // ===========[ PopupMenuButton ]=======================================
        // AppKit only, each aliased to the ToggleButton* key WinUI3's PART_Button (a ToggleButton) takes for that part and
        // state, which the phones' PopupMenuButton draws too. While the menu is open the button shows checked, as WinUI3's
        // does. The menu opens on the press and takes the mouse from there, so there is no pressed look, and no pointer
        // over while open. Unthemed they are macOS control colors, a translucent label gray for hover, and the accent with
        // the text that reads on it while open. The chevron is a shared key.

        public const string PopupMenuButton_NormalBackground = "AJut_PopupMenuButton_NormalBackground";
        public const string PopupMenuButton_NormalForeground = "AJut_PopupMenuButton_NormalForeground";
        public const string PopupMenuButton_NormalBorder = "AJut_PopupMenuButton_NormalBorder";
        public const string PopupMenuButton_PointerOverBackground = "AJut_PopupMenuButton_PointerOverBackground";
        public const string PopupMenuButton_PointerOverForeground = "AJut_PopupMenuButton_PointerOverForeground";
        public const string PopupMenuButton_PointerOverBorder = "AJut_PopupMenuButton_PointerOverBorder";
        public const string PopupMenuButton_DisabledBackground = "AJut_PopupMenuButton_DisabledBackground";
        public const string PopupMenuButton_DisabledForeground = "AJut_PopupMenuButton_DisabledForeground";
        public const string PopupMenuButton_DisabledBorder = "AJut_PopupMenuButton_DisabledBorder";
        public const string PopupMenuButton_OpenBackground = "AJut_PopupMenuButton_OpenBackground";
        public const string PopupMenuButton_OpenForeground = "AJut_PopupMenuButton_OpenForeground";
        public const string PopupMenuButton_OpenBorder = "AJut_PopupMenuButton_OpenBorder";

        /// <summary>The chevron after the button's text, in every state. Shared key.</summary>
        public const string PopupMenuButton_Chevron = AJutThemeKeys.PopupMenuButton_ChevronForeground;

        // ===========[ BusyWait ]==============================================
        // AppKit only, each aliased to the key the phones' BusyWait takes, which are WPF's (WinUI3 has no BusyWait): the
        // normal text inline, and as an overlay the blockout fill with high contrast text over it, as WPF's stack navigation
        // busy overlay draws. The spinner is the system's and takes no color (see BusyWait).

        /// <summary>The text beside the spinner, inline</summary>
        public const string BusyWait_Foreground = "AJut_BusyWait_Foreground";

        /// <summary>An overlay's fill over everything under it, while it spins</summary>
        public const string BusyWait_OverlayBackground = "AJut_BusyWait_OverlayBackground";

        /// <summary>An overlay's text</summary>
        public const string BusyWait_OverlayForeground = "AJut_BusyWait_OverlayForeground";

        // ===========[ EditableTextBlock ]=====================================
        // AppKit only, each aliased to the key the phones' EditableTextBlock takes, which are WPF's (WinUI3 has none): the
        // normal text as a label, and while editing a text box well. The well's outline is the focused text box border,
        // which the phones' well has no use for. Unthemed they are the macOS label and text field colors.

        /// <summary>The text while it shows as a label</summary>
        public const string EditableTextBlock_LabelText = "AJut_EditableTextBlock_LabelText";

        /// <summary>The label's text while the control is disabled</summary>
        public const string EditableTextBlock_LabelTextDisabled = "AJut_EditableTextBlock_LabelTextDisabled";

        /// <summary>The well the text sits in while it is edited</summary>
        public const string EditableTextBlock_FieldBackground = "AJut_EditableTextBlock_FieldBackground";

        /// <summary>The well's outline while the text is edited</summary>
        public const string EditableTextBlock_FieldBorder = "AJut_EditableTextBlock_FieldBorder";

        /// <summary>The text while it is edited</summary>
        public const string EditableTextBlock_FieldText = "AJut_EditableTextBlock_FieldText";

        // ===========[ PathSelectionControl ]==================================
        // The borders, the warning glyph, the buttons and the focused well are shared keys, the ones WinUI3's template
        // reads. The fill, the text, and the invalid border are AppKit only, each aliased to what WinUI3 or WPF give that
        // part: WinUI3 sets the fill through its theme style, its text box takes the stock text keys, and its invalid
        // border is a literal where WPF's theme gives it the palette's bad-stuff color, which AppKit takes. The rim lights
        // around the focused well are WinUI3's literals, kept unthemed.

        /// <summary>The border at rest. Shared key.</summary>
        public const string PathSelection_NormalBorder = AJutThemeKeys.PathSelectionControl_NormalBorderBrush;

        /// <summary>The border while focus is inside the control. Shared key.</summary>
        public const string PathSelection_FocusedBorder = AJutThemeKeys.PathSelectionControl_FocusedBorderBrush;

        /// <summary>The warning glyph beside an invalid path. Shared key.</summary>
        public const string PathSelection_WarningIconForeground = AJutThemeKeys.PathSelectionControl_WarningIconForeground;

        /// <summary>A button's glyph at rest and disabled. Shared key.</summary>
        public const string PathSelection_ButtonIconForeground = AJutThemeKeys.PathSelectionControl_ButtonIconForeground;

        /// <summary>A button's fill with the pointer over it. Shared key.</summary>
        public const string PathSelection_ButtonPointerOverBackground = AJutThemeKeys.PathSelectionControl_ButtonPointerOverBackground;

        /// <summary>A button's fill while pressed. Shared key.</summary>
        public const string PathSelection_ButtonPressedBackground = AJutThemeKeys.PathSelectionControl_ButtonPressedBackground;

        /// <summary>A button's glyph over the pointer-over and pressed fills. Shared key.</summary>
        public const string PathSelection_ButtonHighlightForeground = AJutThemeKeys.PathSelectionControl_ButtonHighlightForeground;

        /// <summary>The well behind the text while it has focus. Shared key.</summary>
        public const string PathSelection_FocusedWellBackground = AJutThemeKeys.PathSelectionControl_FocusedTextBoxBackgroundBrush;

        /// <summary>The control's fill. AppKit only: WinUI3's theme style sets it.</summary>
        public const string PathSelection_Background = "AJut_PathSelectionControl_Background";

        /// <summary>The border while the path is invalid. AppKit only: WinUI3 paints a literal, WPF's theme the bad-stuff color.</summary>
        public const string PathSelection_InvalidBorder = "AJut_PathSelectionControl_InvalidBorderBrush";

        /// <summary>The path's text. AppKit only: WinUI3's text box takes the stock text box foreground.</summary>
        public const string PathSelection_Text = "AJut_PathSelectionControl_Text";

        /// <summary>The path's text while the control is disabled. AppKit only.</summary>
        public const string PathSelection_DisabledText = "AJut_PathSelectionControl_DisabledText";

        /// <summary>The prompt shown while no path is set. AppKit only: WinUI3's text box takes the stock placeholder color.</summary>
        public const string PathSelection_PlaceholderText = "AJut_PathSelectionControl_PlaceholderText";

        /// <summary>No longer drawn: the focused well is sunk by its dark edge alone, along its top and left, as on WinUI3.</summary>
        [Obsolete("The focused well is sunk by its dark edge alone now. PathSelection_FocusRimBright is no longer drawn and is removed in the next major version.")]
        public const string PathSelection_FocusRimBright = "AJut_PathSelectionControl_FocusRimBright";

        /// <summary>The dark edge along the top and left of the focused well. AppKit only, WinUI3's literal.</summary>
        public const string PathSelection_FocusRimDark = "AJut_PathSelectionControl_FocusRimDark";

        // ===========[ DateTimeEditIngressControl ]============================
        // Drawn as PathSelectionControl is, so its keys split the same way: the borders, the warning glyph, the picker
        // button and the focused well are the shared keys WinUI3's template reads, and the fill, the text and the rim
        // lights are AppKit only, aliased to what WinUI3 gives those parts.

        /// <summary>The border at rest. Shared key.</summary>
        public const string DateTimeEdit_NormalBorder = AJutThemeKeys.DateTimeEditIngressControl_NormalBorderBrush;

        /// <summary>The border while focus is inside the control. Shared key.</summary>
        public const string DateTimeEdit_FocusedBorder = AJutThemeKeys.DateTimeEditIngressControl_FocusedBorderBrush;

        /// <summary>The border while the text can't be read. Shared key.</summary>
        public const string DateTimeEdit_InvalidBorder = AJutThemeKeys.DateTimeEditIngressControl_InvalidBorderBrush;

        /// <summary>The warning glyph beside text that can't be read. Shared key.</summary>
        public const string DateTimeEdit_WarningIconForeground = AJutThemeKeys.DateTimeEditIngressControl_WarningIconForeground;

        /// <summary>The picker button's glyph at rest. Shared key.</summary>
        public const string DateTimeEdit_ButtonIconForeground = AJutThemeKeys.DateTimeEditIngressControl_ButtonIconForeground;

        /// <summary>The picker button's fill with the pointer over it. Shared key.</summary>
        public const string DateTimeEdit_ButtonPointerOverBackground = AJutThemeKeys.DateTimeEditIngressControl_ButtonPointerOverBackground;

        /// <summary>The picker button's fill while pressed, and while its popover is open. Shared key.</summary>
        public const string DateTimeEdit_ButtonPressedBackground = AJutThemeKeys.DateTimeEditIngressControl_ButtonPressedBackground;

        /// <summary>The picker button's glyph over the pointer-over and pressed fills. Shared key.</summary>
        public const string DateTimeEdit_ButtonHighlightForeground = AJutThemeKeys.DateTimeEditIngressControl_ButtonHighlightForeground;

        /// <summary>The well behind the text while it has focus. Shared key.</summary>
        public const string DateTimeEdit_FocusedWellBackground = AJutThemeKeys.DateTimeEditIngressControl_FocusedTextBoxBackgroundBrush;

        /// <summary>The control's fill. AppKit only: WinUI3's theme style sets it.</summary>
        public const string DateTimeEdit_Background = "AJut_DateTimeEditIngressControl_Background";

        /// <summary>The text. AppKit only: WinUI3's text box takes the stock text box foreground.</summary>
        public const string DateTimeEdit_Text = "AJut_DateTimeEditIngressControl_Text";

        /// <summary>The text, and the picker glyph, while read only. AppKit only.</summary>
        public const string DateTimeEdit_DisabledText = "AJut_DateTimeEditIngressControl_DisabledText";

        /// <summary>The prompt shown while there is no value and nothing typed. AppKit only: WinUI3's text box takes the stock placeholder color.</summary>
        public const string DateTimeEdit_PlaceholderText = "AJut_DateTimeEditIngressControl_PlaceholderText";

        /// <summary>No longer drawn: the focused well is sunk by its dark edge alone, along its top and left, as on WinUI3.</summary>
        [Obsolete("The focused well is sunk by its dark edge alone now. DateTimeEdit_FocusRimBright is no longer drawn and is removed in the next major version.")]
        public const string DateTimeEdit_FocusRimBright = "AJut_DateTimeEditIngressControl_FocusRimBright";

        /// <summary>The dark edge along the top and left of the focused well. AppKit only, WinUI3's literal.</summary>
        public const string DateTimeEdit_FocusRimDark = "AJut_DateTimeEditIngressControl_FocusRimDark";

        // ===========[ BumpStack ]=============================================
        // AppKit only, each aliased to what WinUI3's theme style gives the bump buttons (WinUI3 sets them through style
        // setters, not keys). Unthemed they are WinUI3's unthemed choices in macOS terms: the window's base fill, a
        // secondary label glyph, and a separator outline.

        /// <summary>A bump button's fill, opaque, since content scrolls under it</summary>
        public const string BumpStack_ButtonBackground = "AJut_BumpStack_ButtonBackground";

        /// <summary>A bump button's chevron</summary>
        public const string BumpStack_ButtonForeground = "AJut_BumpStack_ButtonForeground";

        /// <summary>A bump button's outline, which sets it apart from what scrolls under it</summary>
        public const string BumpStack_ButtonBorder = "AJut_BumpStack_ButtonBorder";

        // ===========[ PageStack ]=============================================
        // AppKit only, each aliased to what WinUI3's theme style gives the PageStack (WinUI3 sets them through style
        // setters, not keys). The page buttons take BumpStack's choices; unthemed the dots are a secondary label with
        // the current one a full label, themed the symbol color with the current one in the primary highlight.

        /// <summary>A page button's fill, opaque, since the neighbor pages peek in under it</summary>
        public const string PageStack_ButtonBackground = "AJut_PageStack_ButtonBackground";

        /// <summary>A page button's chevron</summary>
        public const string PageStack_ButtonForeground = "AJut_PageStack_ButtonForeground";

        /// <summary>A page button's outline, which sets it apart from the page peeking in under it</summary>
        public const string PageStack_ButtonBorder = "AJut_PageStack_ButtonBorder";

        /// <summary>Every dot in the strip but the current page's</summary>
        public const string PageStack_Dot = "AJut_PageStack_Dot";

        /// <summary>The current page's dot</summary>
        public const string PageStack_CurrentDot = "AJut_PageStack_CurrentDot";

        // ===========[ ThemedTextField ]=======================================
        // Shared keys, the stock keys WinUI3's TextBox reads

        public const string TextControl_Background = "TextControlBackground";
        public const string TextControl_BackgroundPointerOver = "TextControlBackgroundPointerOver";
        public const string TextControl_BackgroundFocused = "TextControlBackgroundFocused";
        public const string TextControl_BackgroundDisabled = "TextControlBackgroundDisabled";
        public const string TextControl_Border = "TextControlBorderBrush";
        public const string TextControl_BorderPointerOver = "TextControlBorderBrushPointerOver";
        public const string TextControl_BorderFocused = "TextControlBorderBrushFocused";
        public const string TextControl_BorderDisabled = "TextControlBorderBrushDisabled";
        public const string TextControl_Foreground = "TextControlForeground";
        public const string TextControl_ForegroundFocused = "TextControlForegroundFocused";
        public const string TextControl_ForegroundDisabled = "TextControlForegroundDisabled";
        public const string TextControl_PlaceholderForeground = "TextControlPlaceholderForeground";
        public const string TextControl_PlaceholderForegroundDisabled = "TextControlPlaceholderForegroundDisabled";

        /// <summary>Behind selected text while editing</summary>
        public const string TextControl_SelectionHighlight = "TextControlSelectionHighlightColor";

        // ===========[ ThemedPopUpButton ]=====================================
        // Shared keys, the stock keys WinUI3's ComboBox reads for its closed button

        public const string ComboBox_Background = "ComboBoxBackground";
        public const string ComboBox_BackgroundPointerOver = "ComboBoxBackgroundPointerOver";
        public const string ComboBox_BackgroundPressed = "ComboBoxBackgroundPressed";
        public const string ComboBox_BackgroundFocused = "ComboBoxBackgroundFocused";
        public const string ComboBox_BackgroundDisabled = "ComboBoxBackgroundDisabled";
        public const string ComboBox_Border = "ComboBoxBorderBrush";
        public const string ComboBox_BorderPointerOver = "ComboBoxBorderBrushPointerOver";
        public const string ComboBox_BorderPressed = "ComboBoxBorderBrushPressed";
        public const string ComboBox_BorderFocused = "ComboBoxBackgroundBorderBrushFocused";
        public const string ComboBox_BorderDisabled = "ComboBoxBorderBrushDisabled";
        public const string ComboBox_Foreground = "ComboBoxForeground";
        public const string ComboBox_ForegroundPointerOver = "ComboBoxForegroundPointerOver";
        public const string ComboBox_ForegroundPressed = "ComboBoxForegroundPressed";
        public const string ComboBox_ForegroundFocused = "ComboBoxForegroundFocused";
        public const string ComboBox_ForegroundDisabled = "ComboBoxForegroundDisabled";

        /// <summary>The chevron at the right of the closed button</summary>
        public const string ComboBox_Glyph = "ComboBoxDropDownGlyphForeground";
        public const string ComboBox_GlyphFocused = "ComboBoxDropDownGlyphForegroundFocused";
        public const string ComboBox_GlyphDisabled = "ComboBoxDropDownGlyphForegroundDisabled";

        // ===========[ ThemedCheckBox ]========================================
        // Shared keys, the stock keys WinUI3's CheckBox reads. Each is one of these parts, then Unchecked, Checked or
        // Indeterminate, then nothing at rest or PointerOver, Pressed or Disabled: CheckBoxCheckBackgroundFillCheckedPointerOver.
        // CheckBoxKey puts one together.

        /// <summary>The box's fill</summary>
        public const string CheckBox_BoxFillPart = "CheckBoxCheckBackgroundFill";

        /// <summary>The box's outline</summary>
        public const string CheckBox_BoxStrokePart = "CheckBoxCheckBackgroundStroke";

        /// <summary>The tick, or the bar for indeterminate</summary>
        public const string CheckBox_GlyphPart = "CheckBoxCheckGlyphForeground";

        /// <summary>The title beside the box</summary>
        public const string CheckBox_ForegroundPart = "CheckBoxForeground";

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Registers every key above with <see cref="ThemedColors"/>. Runs once, from ThemedColors' static
        /// constructor; calling it again puts back any default or alias a consumer has replaced.
        /// </summary>
        public static void RegisterAll ()
        {
            // 1. ThemedWindow, shared keys
            ThemedColors.SetUnthemedDefault(ThemedWindow_InactiveBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(ThemedWindow_CloseHoverBorder, Srgb(0xFF892630));
            ThemedColors.SetUnthemedDefault(ThemedWindow_ActiveTitleBarBackground, NSColor.WindowBackground);
            ThemedColors.SetUnthemedDefault(ThemedWindow_InactiveTitleBarBackground, NSColor.WindowBackground);

            // 2. ThemedWindow, AppKit only
            RegisterAppKitOnly(ThemedWindow_ActiveBorder, NSColor.Separator, "AJut_Brush_WindowGlowBorder");
            RegisterAppKitOnly(ThemedWindow_TitleForeground, NSColor.Label, "AJut_Brush_TitleBarForeground");
            RegisterAppKitOnly(ThemedWindow_Background, NSColor.WindowBackground, "AJut_Brush_RootPanelBackground");

            // 3. ThemedSplitView, AutoGrid and AJutToolbar, AppKit only
            RegisterAppKitOnly(Splitter_Divider, NSColor.Separator, "AJut_Brush_BorderCommon");
            RegisterAppKitOnly(AutoGrid_Border, NSColor.Separator, "AJut_Brush_BorderCommon");
            RegisterAppKitOnly(AJutToolbar_Surface, NSColor.Clear, MobileLook.AJutToolbar.Surface);
            RegisterAppKitOnly(AJutToolbar_Border, NSColor.Clear, MobileLook.AJutToolbar.Border);
            RegisterAppKitOnly(AJutToolbar_Separator, NSColor.Separator, MobileLook.AJutToolbar.Separator);

            // 4. GeometryButton, AppKit only fills and shared traces
            RegisterAppKitOnly(GeometryButton_Fill, NSColor.SecondaryLabel, "ButtonBackground");
            RegisterAppKitOnly(GeometryButton_FillPointerOver, NSColor.Label, "ButtonBackgroundPointerOver");
            RegisterAppKitOnly(GeometryButton_FillPressed, NSColor.ControlAccent, "ButtonBackgroundPressed");
            RegisterAppKitOnly(GeometryButton_FillDisabled, NSColor.TertiaryLabel, "ButtonBackgroundDisabled");
            RegisterAppKitOnly(GeometryButton_Foreground, NSColor.WindowBackground, "ButtonForeground");
            RegisterAppKitOnly(GeometryButton_ForegroundPointerOver, NSColor.WindowBackground, "ButtonForegroundPointerOver");
            RegisterAppKitOnly(GeometryButton_ForegroundPressed, NSColor.WindowBackground, "ButtonForegroundPressed");
            RegisterAppKitOnly(GeometryButton_ForegroundDisabled, NSColor.WindowBackground, "ButtonForegroundDisabled");
            ThemedColors.SetUnthemedDefault(GeometryButton_Trace, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(GeometryButton_TracePointerOver, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(GeometryButton_TracePressed, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(GeometryButton_TraceDisabled, NSColor.QuaternaryLabel);
            RegisterAppKitOnly(GeometryButton_FillChecked, NSColor.ControlAccent, "ToggleButtonBackgroundChecked");
            RegisterAppKitOnly(GeometryButton_FillCheckedPointerOver, NSColor.ControlAccent, "ToggleButtonBackgroundCheckedPointerOver");
            RegisterAppKitOnly(GeometryButton_FillCheckedPressed, NSColor.ControlAccent, "ToggleButtonBackgroundCheckedPressed");
            RegisterAppKitOnly(GeometryButton_FillCheckedDisabled, NSColor.TertiaryLabel, "ToggleButtonBackgroundCheckedDisabled");
            RegisterAppKitOnly(GeometryButton_ForegroundChecked, NSColor.AlternateSelectedControlText, "ToggleButtonForegroundChecked");
            RegisterAppKitOnly(GeometryButton_ForegroundCheckedPointerOver, NSColor.AlternateSelectedControlText, "ToggleButtonForegroundCheckedPointerOver");
            RegisterAppKitOnly(GeometryButton_ForegroundCheckedPressed, NSColor.AlternateSelectedControlText, "ToggleButtonForegroundCheckedPressed");
            RegisterAppKitOnly(GeometryButton_ForegroundCheckedDisabled, NSColor.WindowBackground, "ToggleButtonForegroundCheckedDisabled");

            // 5. BrushButton, AppKit only
            RegisterAppKitOnly(BrushButton_NormalBackground, NSColor.Control, "ButtonBackground");
            RegisterAppKitOnly(BrushButton_NormalForeground, NSColor.ControlText, "ButtonForeground");
            RegisterAppKitOnly(BrushButton_NormalBorder, NSColor.Separator, "ButtonBorderBrush");
            RegisterAppKitOnly(BrushButton_PointerOverBackground, NSColor.QuaternaryLabel, "ButtonBackgroundPointerOver");
            RegisterAppKitOnly(BrushButton_PointerOverForeground, NSColor.ControlText, "ButtonForegroundPointerOver");
            RegisterAppKitOnly(BrushButton_PointerOverBorder, NSColor.SecondaryLabel, "ButtonBorderBrushPointerOver");
            RegisterAppKitOnly(BrushButton_PressedBackground, NSColor.TertiaryLabel, "ButtonBackgroundPressed");
            RegisterAppKitOnly(BrushButton_PressedForeground, NSColor.ControlText, "ButtonForegroundPressed");
            RegisterAppKitOnly(BrushButton_PressedBorder, NSColor.SecondaryLabel, "ButtonBorderBrushPressed");
            RegisterAppKitOnly(BrushButton_DisabledBackground, NSColor.Control, "ButtonBackgroundDisabled");
            RegisterAppKitOnly(BrushButton_DisabledForeground, NSColor.DisabledControlText, "ButtonForegroundDisabled");
            RegisterAppKitOnly(BrushButton_DisabledBorder, NSColor.QuaternaryLabel, "ButtonBorderBrushDisabled");

            // 6. ToggleStrip, shared keys
            ThemedColors.SetUnthemedDefault(ToggleStripButton_PointerOverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(ToggleStripButton_PressedBackground, NSColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(ToggleStripButton_CheckedBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(ToggleStripButton_CheckedPointerOverBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(ToggleStripButton_CheckedPressedBackground, NSColor.ControlAccent);
            const double kDisabledSelectionOpacity = 0.4;
            ThemedColors.SetUnthemedDefault(ToggleStripButton_CheckedDisabledBackground, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kDisabledSelectionOpacity));
            ThemedColors.SetUnthemedDefault(ToggleStripButton_HighlightForeground, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(ToggleStrip_DisabledForeground, NSColor.DisabledControlText);

            // 7. ToggleStrip, AppKit only
            RegisterAppKitOnly(ToggleStripButton_Foreground, NSColor.ControlText, "AJut_Brush_NormalText");
            RegisterAppKitOnly(ToggleStripButton_CheckedForeground, NSColor.AlternateSelectedControlText, "AJut_Brush_NormalText");
            RegisterAppKitOnly(ToggleStrip_Background, NSColor.Control, "AJut_Brush_PopOutControlBackground");
            RegisterAppKitOnly(ToggleStrip_Border, NSColor.Separator, "AJut_Brush_BorderCommon");
            RegisterAppKitOnly(ToggleStrip_DisabledBackground, NSColor.Control, MobileLook.ToggleStrip.StripDisabledSurface);
            RegisterAppKitOnly(ToggleStrip_DisabledBorder, NSColor.Separator, MobileLook.ToggleStrip.StripDisabledBorder);

            // 8. NumericEditor, shared keys
            ThemedColors.SetUnthemedDefault(NumericEditor_FocusBorder, NSColor.KeyboardFocusIndicator);
            ThemedColors.SetUnthemedDefault(NumericEditor_NormalBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(NumericEditor_PointerOverBorder, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(NumericEditor_ErrorBorder, NSColor.SystemRed);
            // WinUI3's unthemed step hover is a pale blue gradient at 0.6; unthemed here it is the accent at the same strength
            const double kStepPointerOverOpacity = 0.6;
            ThemedColors.SetUnthemedDefault(NumericEditor_IncreasePointerOverFill, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kStepPointerOverOpacity));
            ThemedColors.SetUnthemedDefault(NumericEditor_DecreasePointerOverFill, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kStepPointerOverOpacity));

            // 9. FlatTreeListView, shared keys
            ThemedColors.SetUnthemedDefault(FlatTree_Selection, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(FlatTree_SelectionUnfocused, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(FlatTree_SelectionBackground, NSColor.UnemphasizedSelectedContentBackground);
            ThemedColors.SetUnthemedDefault(FlatTree_SelectionPointerOver, NSColor.SelectedContentBackground);
            ThemedColors.SetUnthemedDefault(FlatTree_HoverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(FlatTree_HoverBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(FlatTree_DragInsertionLine, NSColor.ControlAccent);
            const double kDragParentConnectorOpacity = 0.5; // the WinUI3 connector brush's opacity
            ThemedColors.SetUnthemedDefault(FlatTree_DragParentConnector, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kDragParentConnectorOpacity));
            ThemedColors.SetUnthemedDefault(FlatTree_DragTargetHighlight, NSColor.ControlAccent);
            RegisterAppKitOnly(FlatTree_ExpanderGlyph, NSColor.SecondaryLabel, "AJut_Brush_SymbolForeground");
            ThemedColors.SetUnthemedDefault(FlatTree_ExpanderGlyphPointerOver, NSColor.Label);
            ThemedColors.SetUnthemedDefault(FlatTree_ExpanderPointerOverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(FlatTree_ExpanderPressedBackground, NSColor.TertiaryLabel);

            //     The list's fill and outline are WinUI3's theme style's, and clear unthemed as WinUI3's default style leaves
            //     them. The drag ghost takes the flagships' themed ghost keys; unthemed, a control face with a label.
            RegisterAppKitOnly(FlatTree_ListBackground, NSColor.Clear, "AJut_Brush_ListBackground");
            RegisterAppKitOnly(FlatTree_ListBorder, NSColor.Clear, "AJut_Brush_ListBorder");
            ThemedColors.SetUnthemedDefault(FlatTree_DragGhostBackground, NSColor.ControlBackground);
            ThemedColors.SetUnthemedDefault(FlatTree_DragGhostBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(FlatTree_DragGhostForeground, NSColor.Label);

            // 10. PropertyGrid. Unthemed, the null shade is WinUI3's literal, which macOS has no system color for.
            ThemedColors.SetUnthemedDefault(PropertyGridRow_LabelForeground, NSColor.Label);
            ThemedColors.SetUnthemedDefault(PropertyGridRow_SelectionBorder, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(PropertyGrid_LabelSplitter, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(NullableEditor_NotSetForeground, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(NullableEditor_OverlayBackground, Srgb(0x88000000));

            // 11. ColorEditIngressControl, shared keys
            ThemedColors.SetUnthemedDefault(ColorEditIngress_NormalBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(ColorEditIngress_HighlightBorder, NSColor.ControlAccent);

            // 12. DockZoneView. The panel, header and tab keys take the palette keys WinUI3's DockLeafLayout and DockTabItem
            //     theme styles set. Unthemed, the focused header is the system's focused selection with the text that reads
            //     on it, as WinUI3's unthemed one is a blue with white text.
            ThemedColors.SetUnthemedDefault(DockZone_EmptyBackground, NSColor.UnderPageBackground);
            ThemedColors.SetUnthemedDefault(DockZone_EmptyBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(DockZone_EmptyForeground, NSColor.SecondaryLabel);
            RegisterAppKitOnly(DockZone_PanelBackground, NSColor.WindowBackground, "AJut_Brush_PanelBackground");
            RegisterAppKitOnly(DockZone_PanelBorder, NSColor.Separator, "AJut_Brush_PanelBorder");
            RegisterAppKitOnly(DockZone_HeaderBackground, NSColor.UnderPageBackground, "AJut_Brush_NavigationPanelBackground");
            RegisterAppKitOnly(DockZone_HeaderForeground, NSColor.Label, "AJut_Brush_NormalText");
            RegisterAppKitOnly(DockZone_HeaderFocusedBackground, NSColor.SelectedContentBackground, "AJut_Brush_PrimaryHighlightDark");
            RegisterAppKitOnly(DockZone_HeaderFocusedForeground, NSColor.AlternateSelectedControlText, "AJut_Brush_HighContrastText");
            RegisterAppKitOnly(DockZone_TabBackground, NSColor.UnderPageBackground, "AJut_Brush_NavigationPanelBackground");
            RegisterAppKitOnly(DockZone_SelectedTabBackground, NSColor.WindowBackground, "AJut_Brush_PanelBackground");
            const double kTabPointerOverOpacity = 0.8; // WPF's unthemed tab hover fill, #C16F, is the same strength
            RegisterAppKitOnly(DockZone_TabPointerOverBackground, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kTabPointerOverOpacity), "AJut_Brush_PrimaryHighlightDesat");
            ThemedColors.SetUnthemedDefault(DockZone_DragInsertLine, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockZone_DragGhostBackground, NSColor.WindowBackground);
            ThemedColors.SetUnthemedDefault(DockZone_DragGhostBorder, NSColor.Separator);

            //     The tab strip has no palette entry and no alias, so themed it falls back to this clear default too
            ThemedColors.SetUnthemedDefault(DockZone_TabStripBackground, NSColor.Clear);

            // 13. NumericEditor, AppKit only
            RegisterAppKitOnly(NumericEditor_FrameBackground, NSColor.ControlBackground, "AJut_Brush_PopOutControlBackground");
            RegisterAppKitOnly(NumericEditor_ReadOnlyFrameBackground, NSColor.UnderPageBackground, MobileLook.NumericEditor.FrameSurfaceDisabled);
            ThemedColors.SetUnthemedDefault(NumericEditor_ReadOnlyBorder, NSColor.Separator);
            RegisterAppKitOnly(NumericEditor_TextBoxBackground, NSColor.TextBackground, "AJut_Brush_TextBoxBackground");
            RegisterAppKitOnly(NumericEditor_Text, NSColor.Text, "TextControlForeground");
            RegisterAppKitOnly(NumericEditor_ReadOnlyText, NSColor.DisabledControlText, "TextControlForegroundDisabled");
            RegisterAppKitOnly(NumericEditor_Label, NSColor.SecondaryLabel, "TextControlHeaderForeground");
            RegisterAppKitOnly(NumericEditor_Mark, NSColor.Label, "AJut_Brush_NormalText");

            // 14. DockPanelToolbarView, shared keys. Unthemed the buttons are macOS control colors,
            //     checked is the accent with the text macOS puts on it, and hover and pressed are
            //     translucent label grays under the control text.
            ThemedColors.SetUnthemedDefault(DockPanelToolbar_Background, NSColor.UnderPageBackground);
            ThemedColors.SetUnthemedDefault(DockPanelToolbar_Border, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_NormalBackground, NSColor.Control);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_NormalBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_NormalForeground, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_PointerOverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_PressedBackground, NSColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_PressedForeground, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(DockPanelAddButton_PlusOverlayForeground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_NormalBackground, NSColor.Control);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_NormalBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_NormalForeground, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_PointerOverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_PressedBackground, NSColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_PressedForeground, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedBorder, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedForeground, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedPointerOverBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedPointerOverBorder, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedPointerOverForeground, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedPressedBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedPressedBorder, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockPanelToggleButton_CheckedPressedForeground, NSColor.AlternateSelectedControlText);

            // 15. DockDropOverlayView, shared keys. Unthemed a widget is a control face with a label
            //     glyph, and engaged it is the accent with the glyph that reads on the accent.
            ThemedColors.SetUnthemedDefault(DockDropWidget_BorderIdle, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(DockDropWidget_BackgroundIdle, NSColor.ControlBackground);
            ThemedColors.SetUnthemedDefault(DockDropWidget_GlyphIdle, NSColor.Label);
            ThemedColors.SetUnthemedDefault(DockDropWidget_BorderEngaged, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockDropWidget_BackgroundEngaged, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DockDropWidget_GlyphEngaged, NSColor.AlternateSelectedControlText);

            // 16. AutoBrushButton, shared key. Unthemed it is the macOS accent, which is itself dynamic.
            ThemedColors.SetUnthemedDefault(AutoBrushButton_Accent, NSColor.ControlAccent);

            // 17. DockTabScrollButton. Unthemed the arrow is the label color, and hover and pressed are translucent
            //     label grays, as the toolbar buttons' are.
            RegisterAppKitOnly(DockTabScrollButton_Glyph, NSColor.Label, "AJut_Brush_NormalText");
            ThemedColors.SetUnthemedDefault(DockTabScrollButton_HoverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(DockTabScrollButton_PressedBackground, NSColor.TertiaryLabel);

            // 18. DockCloseButton, shared keys. Unthemed hover and pressed are translucent label grays, as BrushButton's are.
            ThemedColors.SetUnthemedDefault(DockCloseButton_HoverBackground, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(DockCloseButton_PressedBackground, NSColor.TertiaryLabel);

            // 19. PopupMenuButton, AppKit only, on the stock ToggleButton keys the phones' PopupMenuButton look names
            RegisterAppKitOnly(PopupMenuButton_NormalBackground, NSColor.Control, MobileLook.PopupMenuButton.Fill);
            RegisterAppKitOnly(PopupMenuButton_NormalForeground, NSColor.ControlText, MobileLook.PopupMenuButton.Text);
            RegisterAppKitOnly(PopupMenuButton_NormalBorder, NSColor.Separator, MobileLook.PopupMenuButton.Border);
            RegisterAppKitOnly(PopupMenuButton_PointerOverBackground, NSColor.QuaternaryLabel, MobileLook.PopupMenuButton.PointerOverFill);
            RegisterAppKitOnly(PopupMenuButton_PointerOverForeground, NSColor.ControlText, MobileLook.PopupMenuButton.PointerOverText);
            RegisterAppKitOnly(PopupMenuButton_PointerOverBorder, NSColor.SecondaryLabel, MobileLook.PopupMenuButton.PointerOverBorder);
            RegisterAppKitOnly(PopupMenuButton_DisabledBackground, NSColor.Control, MobileLook.PopupMenuButton.DisabledFill);
            RegisterAppKitOnly(PopupMenuButton_DisabledForeground, NSColor.DisabledControlText, MobileLook.PopupMenuButton.DisabledText);
            RegisterAppKitOnly(PopupMenuButton_DisabledBorder, NSColor.QuaternaryLabel, MobileLook.PopupMenuButton.DisabledBorder);
            RegisterAppKitOnly(PopupMenuButton_OpenBackground, NSColor.ControlAccent, MobileLook.PopupMenuButton.OpenFill);
            RegisterAppKitOnly(PopupMenuButton_OpenForeground, NSColor.AlternateSelectedControlText, MobileLook.PopupMenuButton.OpenText);
            RegisterAppKitOnly(PopupMenuButton_OpenBorder, NSColor.ControlAccent, MobileLook.PopupMenuButton.OpenBorder);
            ThemedColors.SetUnthemedDefault(PopupMenuButton_Chevron, NSColor.SecondaryLabel);

            // 20. BusyWait, AppKit only. Unthemed, the overlay is WPF's: a dark fill under its #DDD text, which macOS has
            //     no system color for.
            RegisterAppKitOnly(BusyWait_Foreground, NSColor.Label, MobileLook.BusyWait.Foreground);
            RegisterAppKitOnly(BusyWait_OverlayBackground, Srgb(0xBF000000), MobileLook.BusyWait.OverlayBackground);
            RegisterAppKitOnly(BusyWait_OverlayForeground, Srgb(0xFFDDDDDD), MobileLook.BusyWait.OverlayForeground);

            // 21. EditableTextBlock, AppKit only. The well's outline is the stock focused text box border, the primary
            //     highlight themed; unthemed, the system's keyboard focus color.
            RegisterAppKitOnly(EditableTextBlock_LabelText, NSColor.Label, MobileLook.EditableTextBlock.LabelText);
            RegisterAppKitOnly(EditableTextBlock_LabelTextDisabled, NSColor.DisabledControlText, MobileLook.EditableTextBlock.LabelTextDisabled);
            RegisterAppKitOnly(EditableTextBlock_FieldBackground, NSColor.TextBackground, MobileLook.EditableTextBlock.FieldBackground);
            RegisterAppKitOnly(EditableTextBlock_FieldBorder, NSColor.KeyboardFocusIndicator, "TextControlBorderBrushFocused");
            RegisterAppKitOnly(EditableTextBlock_FieldText, NSColor.Text, MobileLook.EditableTextBlock.FieldText);

            // 22. PathSelectionControl. Unthemed, the buttons light up in the accent with the text that reads on it, where
            //     WinUI3's unthemed ones are a literal blue with white, and the invalid border and glyph are the system red.
            ThemedColors.SetUnthemedDefault(PathSelection_NormalBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(PathSelection_FocusedBorder, NSColor.KeyboardFocusIndicator);
            ThemedColors.SetUnthemedDefault(PathSelection_WarningIconForeground, NSColor.SystemRed);
            ThemedColors.SetUnthemedDefault(PathSelection_ButtonIconForeground, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(PathSelection_ButtonPointerOverBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(PathSelection_ButtonPressedBackground, NSColor.SelectedContentBackground);
            ThemedColors.SetUnthemedDefault(PathSelection_ButtonHighlightForeground, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(PathSelection_FocusedWellBackground, NSColor.TextBackground);
            RegisterAppKitOnly(PathSelection_Background, NSColor.TextBackground, "AJut_Brush_PopOutControlBackground");
            RegisterAppKitOnly(PathSelection_InvalidBorder, NSColor.SystemRed, "AJut_Brush_BadStuff");
            RegisterAppKitOnly(PathSelection_Text, NSColor.Text, "TextControlForeground");
            RegisterAppKitOnly(PathSelection_DisabledText, NSColor.DisabledControlText, "TextControlForegroundDisabled");
            RegisterAppKitOnly(PathSelection_PlaceholderText, NSColor.PlaceholderText, "TextControlPlaceholderForeground");

            //     The rim lights are WinUI3's literals, and stay so themed: with no alias, themed falls back to these
            //     The light edge is no longer drawn, and stays registered for anyone who still reads it
#pragma warning disable CS0618
            ThemedColors.SetUnthemedDefault(PathSelection_FocusRimBright, Srgb(0x55FFFFFF));
#pragma warning restore CS0618
            ThemedColors.SetUnthemedDefault(PathSelection_FocusRimDark, Srgb(0x88000000));

            // 23. BumpStack and PageStack, AppKit only
            RegisterAppKitOnly(BumpStack_ButtonBackground, NSColor.WindowBackground, "AJut_Brush_ControlBackground");
            RegisterAppKitOnly(BumpStack_ButtonForeground, NSColor.SecondaryLabel, "AJut_Brush_SymbolForeground");
            RegisterAppKitOnly(BumpStack_ButtonBorder, NSColor.Separator, "AJut_Brush_ButtonBorder");

            //     PageStack, AppKit only
            RegisterAppKitOnly(PageStack_ButtonBackground, NSColor.WindowBackground, "AJut_Brush_ControlBackground");
            RegisterAppKitOnly(PageStack_ButtonForeground, NSColor.SecondaryLabel, "AJut_Brush_SymbolForeground");
            RegisterAppKitOnly(PageStack_ButtonBorder, NSColor.Separator, "AJut_Brush_ButtonBorder");
            RegisterAppKitOnly(PageStack_Dot, NSColor.SecondaryLabel, "AJut_Brush_SymbolForeground");
            RegisterAppKitOnly(PageStack_CurrentDot, NSColor.Label, "AJut_Brush_PrimaryHighlight");

            // 24. ThemedTextField, shared keys. Unthemed it is a Mac text field's colors: the text background, a separator
            //     outline that darkens under the pointer, and the keyboard focus color while editing.
            ThemedColors.SetUnthemedDefault(TextControl_Background, NSColor.TextBackground);
            ThemedColors.SetUnthemedDefault(TextControl_BackgroundPointerOver, NSColor.TextBackground);
            ThemedColors.SetUnthemedDefault(TextControl_BackgroundFocused, NSColor.TextBackground);
            ThemedColors.SetUnthemedDefault(TextControl_BackgroundDisabled, NSColor.ControlBackground);
            ThemedColors.SetUnthemedDefault(TextControl_Border, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(TextControl_BorderPointerOver, NSColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(TextControl_BorderFocused, NSColor.KeyboardFocusIndicator);
            ThemedColors.SetUnthemedDefault(TextControl_BorderDisabled, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(TextControl_Foreground, NSColor.Text);
            ThemedColors.SetUnthemedDefault(TextControl_ForegroundFocused, NSColor.Text);
            ThemedColors.SetUnthemedDefault(TextControl_ForegroundDisabled, NSColor.DisabledControlText);
            ThemedColors.SetUnthemedDefault(TextControl_PlaceholderForeground, NSColor.PlaceholderText);
            ThemedColors.SetUnthemedDefault(TextControl_PlaceholderForegroundDisabled, NSColor.DisabledControlText);
            ThemedColors.SetUnthemedDefault(TextControl_SelectionHighlight, NSColor.SelectedTextBackground);

            // 25. ThemedPopUpButton, shared keys. Unthemed it is a Mac control face, outlined, with the accent while pressed
            ThemedColors.SetUnthemedDefault(ComboBox_Background, NSColor.Control);
            ThemedColors.SetUnthemedDefault(ComboBox_BackgroundPointerOver, NSColor.Control);
            ThemedColors.SetUnthemedDefault(ComboBox_BackgroundPressed, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(ComboBox_BackgroundFocused, NSColor.Control);
            ThemedColors.SetUnthemedDefault(ComboBox_BackgroundDisabled, NSColor.ControlBackground);
            ThemedColors.SetUnthemedDefault(ComboBox_Border, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(ComboBox_BorderPointerOver, NSColor.TertiaryLabel);
            ThemedColors.SetUnthemedDefault(ComboBox_BorderPressed, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(ComboBox_BorderFocused, NSColor.KeyboardFocusIndicator);
            ThemedColors.SetUnthemedDefault(ComboBox_BorderDisabled, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(ComboBox_Foreground, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(ComboBox_ForegroundPointerOver, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(ComboBox_ForegroundPressed, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(ComboBox_ForegroundFocused, NSColor.ControlText);
            ThemedColors.SetUnthemedDefault(ComboBox_ForegroundDisabled, NSColor.DisabledControlText);
            ThemedColors.SetUnthemedDefault(ComboBox_Glyph, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(ComboBox_GlyphFocused, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(ComboBox_GlyphDisabled, NSColor.TertiaryLabel);

            // 26. ThemedCheckBox, shared keys, every part in every check and interaction. Unthemed it is a Mac check box's
            //     colors: a control face outlined in the separator, the accent with white glyph when checked or mixed, and
            //     disabled dimmed.
            foreach (eCheckBoxCheck check in new[] { eCheckBoxCheck.Unchecked, eCheckBoxCheck.Checked, eCheckBoxCheck.Indeterminate })
            {
                bool isMarked = check != eCheckBoxCheck.Unchecked;
                foreach (eCheckBoxInteraction interaction in new[] { eCheckBoxInteraction.Rest, eCheckBoxInteraction.PointerOver, eCheckBoxInteraction.Pressed, eCheckBoxInteraction.Disabled })
                {
                    bool isDisabled = interaction == eCheckBoxInteraction.Disabled;
                    NSColor markFill = isDisabled ? NSColor.TertiaryLabel : NSColor.ControlAccent;
                    ThemedColors.SetUnthemedDefault(CheckBoxKey(CheckBox_BoxFillPart, check, interaction), isMarked ? markFill : NSColor.Control);
                    ThemedColors.SetUnthemedDefault(CheckBoxKey(CheckBox_BoxStrokePart, check, interaction), isMarked ? markFill : NSColor.Separator);
                    ThemedColors.SetUnthemedDefault(CheckBoxKey(CheckBox_GlyphPart, check, interaction), NSColor.AlternateSelectedControlText);
                    ThemedColors.SetUnthemedDefault(CheckBoxKey(CheckBox_ForegroundPart, check, interaction), isDisabled ? NSColor.DisabledControlText : NSColor.ControlText);
                }
            }

            // 27. DateTimeEditIngressControl, unthemed as PathSelectionControl is
            ThemedColors.SetUnthemedDefault(DateTimeEdit_NormalBorder, NSColor.Separator);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_FocusedBorder, NSColor.KeyboardFocusIndicator);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_InvalidBorder, NSColor.SystemRed);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_WarningIconForeground, NSColor.SystemRed);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_ButtonIconForeground, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_ButtonPointerOverBackground, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_ButtonPressedBackground, NSColor.SelectedContentBackground);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_ButtonHighlightForeground, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(DateTimeEdit_FocusedWellBackground, NSColor.TextBackground);
            RegisterAppKitOnly(DateTimeEdit_Background, NSColor.TextBackground, "AJut_Brush_PopOutControlBackground");
            RegisterAppKitOnly(DateTimeEdit_Text, NSColor.Text, "TextControlForeground");
            RegisterAppKitOnly(DateTimeEdit_DisabledText, NSColor.DisabledControlText, "TextControlForegroundDisabled");
            RegisterAppKitOnly(DateTimeEdit_PlaceholderText, NSColor.PlaceholderText, "TextControlPlaceholderForeground");

            //     The rim lights are WinUI3's literals, and stay so themed: with no alias, themed falls back to these
            //     The light edge is no longer drawn, and stays registered for anyone who still reads it
#pragma warning disable CS0618
            ThemedColors.SetUnthemedDefault(DateTimeEdit_FocusRimBright, Srgb(0x55FFFFFF));
#pragma warning restore CS0618
            ThemedColors.SetUnthemedDefault(DateTimeEdit_FocusRimDark, Srgb(0x88000000));

            // 28. AJutToggleButton's checked set, AppKit only
            RegisterAppKitOnly(ToggleButton_CheckedBackground, NSColor.ControlAccent, "ToggleButtonBackgroundChecked");
            RegisterAppKitOnly(ToggleButton_CheckedPointerOverBackground, NSColor.ControlAccent, "ToggleButtonBackgroundCheckedPointerOver");
            RegisterAppKitOnly(ToggleButton_CheckedPressedBackground, NSColor.ControlAccent, "ToggleButtonBackgroundCheckedPressed");
            RegisterAppKitOnly(ToggleButton_CheckedDisabledBackground, NSColor.TertiaryLabel, "ToggleButtonBackgroundCheckedDisabled");
            RegisterAppKitOnly(ToggleButton_CheckedForeground, NSColor.AlternateSelectedControlText, "ToggleButtonForegroundChecked");
            RegisterAppKitOnly(ToggleButton_CheckedPointerOverForeground, NSColor.AlternateSelectedControlText, "ToggleButtonForegroundCheckedPointerOver");
            RegisterAppKitOnly(ToggleButton_CheckedPressedForeground, NSColor.AlternateSelectedControlText, "ToggleButtonForegroundCheckedPressed");
            RegisterAppKitOnly(ToggleButton_CheckedDisabledForeground, NSColor.DisabledControlText, "ToggleButtonForegroundCheckedDisabled");
            RegisterAppKitOnly(ToggleButton_CheckedBorder, NSColor.ControlAccent, "ToggleButtonBorderBrushChecked");
            RegisterAppKitOnly(ToggleButton_CheckedPointerOverBorder, NSColor.ControlAccent, "ToggleButtonBorderBrushCheckedPointerOver");
            RegisterAppKitOnly(ToggleButton_CheckedPressedBorder, NSColor.ControlAccent, "ToggleButtonBorderBrushCheckedPressed");
            RegisterAppKitOnly(ToggleButton_CheckedDisabledBorder, NSColor.QuaternaryLabel, "ToggleButtonBorderBrushCheckedDisabled");

            // 29. Symbol colored buttons, shared keys. Unthemed, the accent fills it pointed at and pressed, and a lighter
            //     take on it while checked, with the text that reads on the accent over it; disabled, it fades.
            const double kSymbolPressedOpacity = 0.85;
            const double kSymbolCheckedOpacity = 0.7;
            const double kSymbolCheckedDisabledOpacity = 0.25;
            NSColor symbolChecked = NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kSymbolCheckedOpacity);
            ThemedColors.SetUnthemedDefault(SymbolButton_Background, NSColor.Clear);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundPointerOver, NSColor.ControlAccent);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundPressed, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kSymbolPressedOpacity));
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundDisabled, NSColor.Clear);
            ThemedColors.SetUnthemedDefault(SymbolButton_Foreground, NSColor.SecondaryLabel);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundPointerOver, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundPressed, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundDisabled, NSColor.QuaternaryLabel);
            ThemedColors.SetUnthemedDefault(SymbolButton_BorderBrush, NSColor.Clear);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundChecked, symbolChecked);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundCheckedPointerOver, symbolChecked);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundCheckedPressed, symbolChecked);
            ThemedColors.SetUnthemedDefault(SymbolButton_BackgroundCheckedDisabled, NSColor.ControlAccent.ColorWithAlphaComponent((nfloat)kSymbolCheckedDisabledOpacity));
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundChecked, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundCheckedPointerOver, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundCheckedPressed, NSColor.AlternateSelectedControlText);
            ThemedColors.SetUnthemedDefault(SymbolButton_ForegroundCheckedDisabled, NSColor.DisabledControlText);
        }

        /// <summary>
        /// One of WinUI3's CheckBox keys: <paramref name="part"/> (one of the CheckBox_*Part keys), then the check, then the
        /// interaction, with nothing for <see cref="eCheckBoxInteraction.Rest"/>
        /// </summary>
        internal static string CheckBoxKey (string part, eCheckBoxCheck check, eCheckBoxInteraction interaction)
        {
            string checkName;
            switch (check)
            {
                case eCheckBoxCheck.Checked: checkName = "Checked"; break;
                case eCheckBoxCheck.Indeterminate: checkName = "Indeterminate"; break;
                default: checkName = "Unchecked"; break;
            }

            string interactionName;
            switch (interaction)
            {
                case eCheckBoxInteraction.PointerOver: interactionName = "PointerOver"; break;
                case eCheckBoxInteraction.Pressed: interactionName = "Pressed"; break;
                case eCheckBoxInteraction.Disabled: interactionName = "Disabled"; break;
                default: interactionName = String.Empty; break;
            }

            return part + checkName + interactionName;
        }

        // ===========[ Helper Methods ]========================================
        private static void RegisterAppKitOnly (string key, NSColor unthemedDefault, string paletteKey)
        {
            ThemedColors.SetUnthemedDefault(key, unthemedDefault);
            ThemedColors.SetThemedAlias(key, paletteKey);
        }

        /// <summary>An sRGB color from 0xAARRGGBB, the same form as the WinUI3 literal defaults</summary>
        internal static NSColor Srgb (uint argb)
        {
            return new ColorArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb).ToNSColor();
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>Which of WinUI3's CheckBox key sets a box draws from</summary>
        internal enum eCheckBoxCheck
        {
            Unchecked,
            Checked,
            Indeterminate,
        }

        /// <summary>What the pointer is doing with a box, or that it is disabled, which picks the key within a set</summary>
        internal enum eCheckBoxInteraction
        {
            Rest,
            PointerOver,
            Pressed,
            Disabled,
        }
    }
}
