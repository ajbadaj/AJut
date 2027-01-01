namespace AJutShowRoomGtk.UI
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Pages;

    // The showroom shell: the theme bar across the top, Home and the five areas down the left, the selected one on the right, and
    // the library versions at the bottom of the list.
    [GObject.Subclass<ThemedWindow>]
    public partial class ShowroomWindow : ThemedWindow
    {
        private const string kHomeTitle = "Home";

        private readonly ThemeBar m_themeBar = new ThemeBar();
        private readonly NavColumn m_areaNav = new NavColumn(ShowroomStyle.ShellBackground);
        private readonly PageHost m_pageHost = new PageHost();

        // ===========[ Setup/Construction/Teardown ]===========================
        public static new ShowroomWindow New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kDefaultWidth = 1200;
            const int kDefaultHeight = 800;

            this.Title = "AJut Showroom (GTK)";
            this.SetDefaultSize(kDefaultWidth, kDefaultHeight);

            // 1. Area list: Home first, then the shared areas, on the shell's level with the theme bar above it
            m_areaNav.AddItem(kHomeTitle);
            foreach (ShowroomArea area in ShowroomAreas.All)
            {
                m_areaNav.AddItem(area.Title);
            }

            // 2. Footer: versions. The theme controls are in the theme bar.
            m_areaNav.AddFooter(ShowroomStyle.Understated($"AJut.Core {VersionOf(typeof(AJut.Logger))}"));
            m_areaNav.AddFooter(ShowroomStyle.Understated($"AJut.UX.Gtk {VersionOf(typeof(ThemedColors))}"));

            // 3. Layout: the theme bar over the list, divider and page
            Gtk.Box body = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            body.Append(m_areaNav.View);
            body.Append(Gtk.Separator.New(Gtk.Orientation.Vertical));
            body.Append(m_pageHost.View);

            Gtk.Box root = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
            root.Append(m_themeBar.View);
            root.Append(Gtk.Separator.New(Gtk.Orientation.Horizontal));
            root.Append(body);
            this.WindowContents = root;

            m_areaNav.SelectionChanged += this.AreaNav_SelectionChanged;
            this.Closed += this.OnClosed;
            m_areaNav.Select(0);
        }

        // ===========[ Events ]================================================
        // Index 0 is Home, the areas follow in ShowroomAreas order
        private void AreaNav_SelectionChanged (object sender, EventArgs e)
        {
            int index = m_areaNav.SelectedIndex;
            m_pageHost.Show(index == 0 ? new HomePage(this.OpenArea) : new AreaView(ShowroomAreas.All[index - 1]));
        }

        private void OnClosed (object sender, EventArgs e)
        {
            this.Closed -= this.OnClosed;
            m_areaNav.SelectionChanged -= this.AreaNav_SelectionChanged;
            m_themeBar.Teardown();
            m_areaNav.Teardown();
            m_pageHost.Clear();
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Opens an area, by its place in <see cref="ShowroomAreas.All"/>, on its first page</summary>
        public void OpenArea (int areaIndex) => m_areaNav.Select(areaIndex + 1);

        /// <summary>Opens a page, by its area's place in <see cref="ShowroomAreas.All"/> and its own place in that area</summary>
        public void OpenPage (int areaIndex, int pageIndex)
        {
            this.OpenArea(areaIndex);
            ((AreaView)m_pageHost.Current).OpenPage(pageIndex);
        }

        // ===========[ Helper Methods ]========================================
        private static string VersionOf (Type type) => type.Assembly.GetName().Version?.ToString() ?? "?";
    }
}
