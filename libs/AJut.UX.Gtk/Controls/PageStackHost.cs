namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ PageStackHost ]==============================================
    // What a PageStack puts each page in, so the stack can move and fade a page without writing to the app's own widget. Only the
    // shown page takes the pointer or the keyboard, so a neighbor's peek can't be clicked or tabbed into.
    [GObject.Subclass<ThemedView>]
    internal partial class PageStackHost : ThemedView
    {
        private bool m_isShownPage;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PageStackHost New (Gtk.Widget page)
        {
            PageStackHost host = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            host.Page = page;

            // The same page twice, or one that is somewhere else already, has one parent only and leaves this host empty
            if ((page != null) && (page.GetParent() == null))
            {
                host.Child = page;
            }

            return host;
        }

        partial void Initialize ()
        {
            this.SetCanTarget(false);
            this.SetCanFocus(false);
        }

        // ===========[ Properties ]============================================
        /// <summary>The page the host is for</summary>
        public Gtk.Widget Page { get; private set; }

        /// <summary>
        /// Whether this is the page the stack shows. It queues a layout, so set it when the page changes and not from inside one.
        /// </summary>
        public bool IsShownPage
        {
            get => m_isShownPage;
            set
            {
                if (m_isShownPage != value)
                {
                    m_isShownPage = value;
                    this.SetCanTarget(value);
                    this.SetCanFocus(value);
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Ends every press under way on the page. GTK goes on sending a press to the widget it began on, and a page that is no longer
        /// shown is never told of the release, so a button held on it would keep repeating. A widget that is disabled drops its presses,
        /// so the host is disabled and enabled again, all before the next frame is drawn.
        /// </summary>
        public void EndPresses ()
        {
            this.SetSensitive(false);
            this.SetSensitive(true);
        }
    }
}
