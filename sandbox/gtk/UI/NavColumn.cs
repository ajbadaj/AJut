namespace AJutShowRoomGtk.UI
{
    using System;
    using AJut.UX.Theming;

    // A column of navigation items, one selected at a time, with room for header and footer widgets. The window's area list and
    // each area's page list are both one of these, each on its own level of the showroom's surfaces. The list scrolls in whatever
    // height the header and footer leave.
    public sealed class NavColumn
    {
        private const int kColumnWidth = 210;
        private const int kRoomAround = 12;
        private const int kFooterCharacters = 24;

        private readonly ThemedView m_view;
        private readonly Gtk.Box m_header = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        private readonly Gtk.Box m_footer = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        private readonly Gtk.ListBox m_list = Gtk.ListBox.New();
        private int m_itemCount;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>A column on <paramref name="backgroundColorKey"/>, one of ShowroomStyle's surface keys</summary>
        public NavColumn (string backgroundColorKey)
        {
            m_list.AddCssClass("navigation-sidebar");
            m_list.SetSelectionMode(Gtk.SelectionMode.Browse);
            m_list.OnRowSelected += this.List_OnRowSelected;

            Gtk.ScrolledWindow scroll = Gtk.ScrolledWindow.New();
            scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            scroll.SetVexpand(true);
            scroll.SetChild(m_list);

            Gtk.Box column = Gtk.Box.New(Gtk.Orientation.Vertical, 10).WithMargin(kRoomAround);
            column.Append(m_header);
            column.Append(scroll);
            column.Append(m_footer);

            m_view = ShowroomStyle.Surface(backgroundColorKey, column);
            m_view.SetSizeRequest(kColumnWidth, -1);
        }

        public void Teardown () => m_list.OnRowSelected -= this.List_OnRowSelected;

        // ===========[ Events ]================================================
        /// <summary>Raised when the user picks an item, or <see cref="Select"/> picks one</summary>
        public event EventHandler<EventArgs> SelectionChanged;

        private void List_OnRowSelected (Gtk.ListBox sender, Gtk.ListBox.RowSelectedSignalArgs e)
        {
            // Raised with no row as the list is taken apart
            if (e.Row != null)
            {
                this.SelectedIndex = e.Row.GetIndex();
                this.SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // ===========[ Properties ]============================================
        public Gtk.Widget View => m_view;
        public int SelectedIndex { get; private set; } = -1;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Adds a label above the items, such as the area's title and blurb</summary>
        public void AddHeader (Gtk.Label label) => m_header.Append(Narrowed(label));

        /// <summary>Adds a label to the bottom of the column</summary>
        public void AddFooter (Gtk.Label label) => m_footer.Append(Narrowed(label));

        public void AddItem (string title)
        {
            const int kItemPadding = 6;

            Gtk.Label label = Gtk.Label.New(title).WithMargin(kItemPadding);
            label.SetXalign(0f);
            label.SetEllipsize(Pango.EllipsizeMode.End);
            m_list.Append(label);
            ++m_itemCount;
        }

        public void Select (int index)
        {
            if (index >= 0 && index < m_itemCount)
            {
                m_list.SelectRow(m_list.GetRowAtIndex(index));
            }
        }

        // ===========[ Helper Methods ]========================================
        // A wrapping label asks for the width its text would take on fewer lines, and the column would grow to give it that
        private static Gtk.Label Narrowed (Gtk.Label label)
        {
            label.SetMaxWidthChars(kFooterCharacters);
            return label;
        }
    }
}
