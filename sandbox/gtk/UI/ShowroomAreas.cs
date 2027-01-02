namespace AJutShowRoomGtk.UI
{
    using System;
    using System.Collections.Generic;

    /// <summary>One page in an area: its name in the area's list, and how to build it</summary>
    public sealed record ShowroomPageEntry (string Title, Func<IShowroomPage> Create);

    /// <summary>One of the showroom's areas, with the pages listed under it</summary>
    public sealed class ShowroomArea
    {
        public ShowroomArea (string title, string blurb, string otherStacksNote, params ShowroomPageEntry[] pages)
        {
            this.Title = title;
            this.Blurb = blurb;
            this.OtherStacksNote = otherStacksNote;
            this.Pages = pages;
        }

        public string Title { get; }
        public string Blurb { get; }

        /// <summary>What the other showrooms have in this area that GTK does not (yet)</summary>
        public string OtherStacksNote { get; }

        public IReadOnlyList<ShowroomPageEntry> Pages { get; }
    }

    // ===========[ ShowroomAreas ]==============================================
    // The page map, shared with the other showrooms: the same areas with the same names, and the same page names where a feature
    // exists on more than one stack. A page goes in here when its control lands on GTK.
    public static class ShowroomAreas
    {
        public static IReadOnlyList<ShowroomArea> All { get; } = new[]
        {
            new ShowroomArea(
                "Controls",
                "The standalone controls, one page each.",
                "On WinUI3: GridSplitter. On WPF: ToggleSwitchButton, the color controls, and more.",
                new ShowroomPageEntry("AJutButton", CreateAJutButtonPage),
                new ShowroomPageEntry("AJutToolbar", CreateAJutToolbarPage),
                new ShowroomPageEntry("Auto Brush", CreateAutoBrushPage),
                new ShowroomPageEntry("AutoGrid", CreateAutoGridPage),
                new ShowroomPageEntry("BumpStack", CreateBumpStackPage),
                new ShowroomPageEntry("BusyWait", CreateBusyWaitPage),
                new ShowroomPageEntry("ColorEditIngressControl", CreateColorEditIngressControlPage),
                new ShowroomPageEntry("DateTimeEditIngressControl", CreateDateTimeEditIngressControlPage),
                new ShowroomPageEntry("EditableTextBlock", CreateEditableTextBlockPage),
                new ShowroomPageEntry("EnumComboBox", CreateEnumComboBoxPage),
                new ShowroomPageEntry("EnumToggleStrip", CreateEnumToggleStripPage),
                new ShowroomPageEntry("FlatTreeListControl", CreateFlatTreeListControlPage),
                new ShowroomPageEntry("NumericEditor", CreateNumericEditorPage),
                new ShowroomPageEntry("PageStack", CreatePageStackPage),
                new ShowroomPageEntry("PathSelectionControl", CreatePathSelectionControlPage),
                new ShowroomPageEntry("PopupMenuButton", CreatePopupMenuButtonPage),
                new ShowroomPageEntry("PropertyGrid", CreatePropertyGridPage),
                new ShowroomPageEntry("SimpleWrapPanel", CreateSimpleWrapPanelPage),
                new ShowroomPageEntry("Svg", CreateSvgPage),
                new ShowroomPageEntry("ThemedSplitView", CreateThemedSplitViewPage),
                new ShowroomPageEntry("ToggleStrip", CreateToggleStripPage),
                new ShowroomPageEntry("UIElementRepeater", CreateUIElementRepeaterPage)
            ),
            new ShowroomArea(
                "Content Flows",
                "More than a control: the docking framework, with its models, controls and managers working together.",
                "On WPF: Stack Nav.",
                new ShowroomPageEntry("Docking Framework", CreateDockingFrameworkPage)
            ),
            new ShowroomArea(
                "UX Utils",
                "The code-side helpers: layout, theming lookups and color math.",
                "On WinUI3 and WPF: Converters and Code Helpers. On WPF: Attached Properties.",
                new ShowroomPageEntry("App Theming", CreateAppThemingPage),
                new ShowroomPageEntry("Single Instance", CreateSingleInstancePage),
                new ShowroomPageEntry("WindowManager", CreateWindowManagerPage)
            ),
            new ShowroomArea(
                "Strategies",
                "Worked examples: undo and redo, settings saved as JSON, layered overrides, or editing any object, each built with AJut.",
                "On WinUI3 and WPF: Undo and Redo, Settings as JSON, Layered Overrides with Stratabase, and Edit Any Object."
            ),
            new ShowroomArea(
                "Debug",
                "The probes, repros and diagnostics. Kept apart from the demos on purpose.",
                "On AppKit: Leak Probe. On WinUI3: ThemeResource resolver, Palette Doubles, and more. On WPF: Theme state.",
                new ShowroomPageEntry("Theme Tester", CreateThemeTesterPage),
                new ShowroomPageEntry("Window Chrome", CreateWindowChromePage)
            ),
        };

        // Named factories rather than lambdas, so the list reads as a table of pages
        private static IShowroomPage CreateAJutButtonPage () => new Controls.AJutButtonPage();
        private static IShowroomPage CreateAJutToolbarPage () => new Controls.AJutToolbarPage();
        private static IShowroomPage CreateThemedSplitViewPage () => new Controls.ThemedSplitViewPage();
        private static IShowroomPage CreateDockingFrameworkPage () => new ContentFlows.DockingFrameworkPage();
        private static IShowroomPage CreateSingleInstancePage () => new Utilities.AJutSingleInstanceAppPage();
        private static IShowroomPage CreateWindowManagerPage () => new Utilities.WindowManagerPage();
        private static IShowroomPage CreateAppThemingPage () => new Utilities.AppThemingPage();
        private static IShowroomPage CreateFlatTreeListControlPage () => new Controls.FlatTreeListControlPage();
        private static IShowroomPage CreateToggleStripPage () => new Controls.ToggleStripPage();
        private static IShowroomPage CreateEnumToggleStripPage () => new Controls.EnumToggleStripPage();
        private static IShowroomPage CreateEnumComboBoxPage () => new Controls.EnumComboBoxPage();
        private static IShowroomPage CreateNumericEditorPage () => new Controls.NumericEditorPage();
        private static IShowroomPage CreatePropertyGridPage () => new Controls.PropertyGridPage();
        private static IShowroomPage CreateAutoBrushPage () => new Controls.AutoBrushPage();
        private static IShowroomPage CreatePopupMenuButtonPage () => new Controls.PopupMenuButtonPage();
        private static IShowroomPage CreateColorEditIngressControlPage () => new Controls.ColorEditIngressControlPage();
        private static IShowroomPage CreatePathSelectionControlPage () => new Controls.PathSelectionControlPage();
        private static IShowroomPage CreateAutoGridPage () => new Controls.AutoGridPage();
        private static IShowroomPage CreateSimpleWrapPanelPage () => new Controls.SimpleWrapPanelPage();
        private static IShowroomPage CreateUIElementRepeaterPage () => new Controls.UIElementRepeaterPage();
        private static IShowroomPage CreateDateTimeEditIngressControlPage () => new Controls.DateTimeEditIngressControlPage();
        private static IShowroomPage CreateBumpStackPage () => new Controls.BumpStackPage();
        private static IShowroomPage CreatePageStackPage () => new Controls.PageStackPage();
        private static IShowroomPage CreateSvgPage () => new Controls.SvgPage();
        private static IShowroomPage CreateBusyWaitPage () => new Controls.BusyWaitPage();
        private static IShowroomPage CreateEditableTextBlockPage () => new Controls.EditableTextBlockPage();
        private static IShowroomPage CreateThemeTesterPage () => new Diagnostics.ThemeTesterPage();
        private static IShowroomPage CreateWindowChromePage () => new Diagnostics.WindowChromePage();
    }
}
