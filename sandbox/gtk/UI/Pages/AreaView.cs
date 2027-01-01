namespace AJutShowRoomGtk.UI.Pages
{
    using System;

    // One area: its own page list on the left (title, blurb, the pages, then what the other stacks have here), and the selected page
    // on the right. The same nesting as the other showrooms' area pages.
    public sealed class AreaView : IShowroomPage
    {
        private readonly ShowroomArea m_area;
        private readonly NavColumn m_nav = new NavColumn(ShowroomStyle.SidebarBackground);
        private readonly PageHost m_pageHost = new PageHost();

        // ===========[ Setup/Construction/Teardown ]===========================
        public AreaView (ShowroomArea area)
        {
            m_area = area;
            m_nav.AddHeader(ShowroomStyle.Heading(area.Title));
            m_nav.AddHeader(ShowroomStyle.Understated(area.Blurb));
            foreach (ShowroomPageEntry page in area.Pages)
            {
                m_nav.AddItem(page.Title);
            }

            if (area.Pages.Count == 0)
            {
                m_nav.AddHeader(ShowroomStyle.Understated("Nothing here on GTK yet."));
            }

            m_nav.AddFooter(ShowroomStyle.Understated(area.OtherStacksNote));
            m_nav.SelectionChanged += this.Nav_SelectionChanged;

            Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            row.Append(m_nav.View);
            row.Append(Gtk.Separator.New(Gtk.Orientation.Vertical));
            row.Append(m_pageHost.View);
            this.View = row;
            this.OpenPage(0);
        }

        public void Teardown ()
        {
            m_nav.SelectionChanged -= this.Nav_SelectionChanged;
            m_nav.Teardown();
            m_pageHost.Clear();
        }

        // ===========[ Events ]================================================
        private void Nav_SelectionChanged (object sender, EventArgs e) => m_pageHost.Show(m_area.Pages[m_nav.SelectedIndex].Create());

        // ===========[ Properties ]============================================
        public Gtk.Widget View { get; }

        // ===========[ Public Interface Methods ]==============================
        public void OpenPage (int index) => m_nav.Select(index);
    }
}
