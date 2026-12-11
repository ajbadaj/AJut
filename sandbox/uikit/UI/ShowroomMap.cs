namespace AJutShowRoomUIKit.UI
{
    using System;
    using System.Collections.Generic;
    using AJutShowRoomUIKit.UI.Controls;
    using AJutShowRoomUIKit.UI.Diagnostics;
    using AJutShowRoomUIKit.UI.Pages;
    using AJutShowRoomUIKit.UI.UxUtils;
    using UIKit;

    /// <summary>
    /// The showroom's page map, the same one the WPF and WinUI3 showrooms follow, cut down to what applies to a
    /// phone: Home, Controls (one page per control), UX Utils, and Debug. Content Flows (docking) and Strategies have
    /// nothing phone sized in them yet, so they are left out rather than shown empty. A new page is one line in the
    /// area it belongs to.
    /// </summary>
    public static class ShowroomMap
    {
        public static IReadOnlyList<ShowroomEntry> Areas { get; } = new[]
        {
            new ShowroomEntry("Home", static () => new HomePage()),
            Area("Controls",
                new ShowroomEntry("AJutButton", static () => new AJutButtonPage()),
                new ShowroomEntry("AJutToolbar", static () => new AJutToolbarPage()),
                new ShowroomEntry("Auto Brush", static () => new AutoBrushPage()),
                new ShowroomEntry("AutoGrid", static () => new AutoGridPage()),
                new ShowroomEntry("BusyWait", static () => new BusyWaitPage()),
                new ShowroomEntry("ColorEditIngressControl", static () => new ColorEditIngressControlPage()),
                new ShowroomEntry("DateTimeEditIngressControl", static () => new DateTimeEditIngressControlPage()),
                new ShowroomEntry("EditableTextBlock", static () => new EditableTextBlockPage()),
                new ShowroomEntry("FlatTreeListView", static () => new FlatTreeListViewPage()),
                new ShowroomEntry("NumericEditor", static () => new NumericEditorPage()),
                new ShowroomEntry("PageStack", static () => new PageStackPage()),
                new ShowroomEntry("PopupMenuButton", static () => new PopupMenuButtonPage()),
                new ShowroomEntry("PropertyGrid", static () => new PropertyGridPage()),
                new ShowroomEntry("SimpleWrapPanel", static () => new SimpleWrapPanelPage()),
                new ShowroomEntry("Svg", static () => new SvgPage()),
                new ShowroomEntry("ToggleStrip", static () => new ToggleStripPage()),
                new ShowroomEntry("UIElementRepeater", static () => new UIElementRepeaterPage()),
                new ShowroomEntry("EnumToggleStrip & EnumComboBox", static () => new EnumPickersPage())
            ),
            Area("UX Utils",
                new ShowroomEntry("BindingSet", static () => new BindingSetPage())
            ),
            Area("Debug",
                new ShowroomEntry("AppThemeManager", static () => new AppThemeManagerPage()),
                new ShowroomEntry("Leak Probe", static () => new LeakProbePage()),
                new ShowroomEntry("Theme Tester", static () => new ThemeTesterPage())
            ),
        };

        private static ShowroomEntry Area (string title, params ShowroomEntry[] pages)
        {
            return new ShowroomEntry(title, () => new ShowroomListController(title, pages));
        }
    }

    /// <summary>One row in a showroom list: its title, and what opens when it is tapped.</summary>
    public sealed record ShowroomEntry (string Title, Func<UIViewController> Open);
}
