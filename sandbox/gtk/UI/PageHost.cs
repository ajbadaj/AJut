namespace AJutShowRoomGtk.UI
{
    /// <summary>
    /// Something the showroom can show: what it looks like, and letting go of what it hooked up when it is navigated away from.
    /// Pages are plain classes that build GTK widgets rather than widgets themselves, so they can be made with a constructor.
    /// </summary>
    public interface IShowroomPage
    {
        Gtk.Widget View { get; }
        void Teardown ();
    }

    // Shows one page at a time, filling its bounds. The page being replaced is torn down.
    public sealed class PageHost
    {
        private readonly Gtk.Box m_view = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);

        // ===========[ Setup/Construction/Teardown ]===========================
        public PageHost ()
        {
            m_view.SetHexpand(true);
            m_view.SetVexpand(true);
        }

        // ===========[ Properties ]============================================
        public Gtk.Widget View => m_view;
        public IShowroomPage Current { get; private set; }

        // ===========[ Public Interface Methods ]==============================
        public void Show (IShowroomPage page)
        {
            if (this.Current != null)
            {
                this.Current.Teardown();
                m_view.Remove(this.Current.View);

                // GTK's own signals hold on to a page that listens to them, even once it has stopped. Disposing the top of the page
                //  lets all of it go. AJut's controls don't need this.
                this.Current.View.Dispose();
            }

            this.Current = page;
            if (page != null)
            {
                page.View.SetHexpand(true);
                page.View.SetVexpand(true);
                m_view.Append(page.View);
            }
        }

        public void Clear () => this.Show(null);
    }
}
