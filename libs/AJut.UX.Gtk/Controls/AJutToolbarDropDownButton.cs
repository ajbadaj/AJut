namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;

    // ===========[ AJutToolbarDropDownButton ]==================================
    // A drop down on an AJutToolbar: a PopupMenuButton, ghosted and symbol colored by default, that
    // shows its Icon, Label and chevron, or only its icon and chevron while the bar has made it
    // small (the label then becomes its tooltip). Its chevron takes the item's text color, as the
    // bar's other glyphs do, rather than PopupMenuButton's own chevron key. When the bar hides it,
    // its overflow menu lists it as a submenu of its MenuItems.
    [GObject.Subclass<PopupMenuButton>]
    public partial class AJutToolbarDropDownButton : PopupMenuButton, IAJutToolbarItem
    {
        private AJutToolbarItemCore m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a drop down with an empty menu, and no icon or label</summary>
        public static new AJutToolbarDropDownButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            m_toolbarCore = new AJutToolbarItemCore(this, hasChevron: true);
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The icon, shown at full size and when small: a PathMarkupData or a symbolic Gio.Icon, drawn in the drop down's text color, or
        /// any other Gio.Icon or Gdk.Paintable, drawn as it is
        /// </summary>
        public object Icon
        {
            get => m_toolbarCore.Icon;
            set => m_toolbarCore.Icon = value;
        }

        /// <summary>The label, shown beside the icon at full size, and as the tooltip and overflow submenu otherwise</summary>
        public string Label
        {
            get => m_toolbarCore.Label;
            set => m_toolbarCore.Label = value;
        }

        /// <summary>Higher stays on the bar longer: the lowest hides first, and among equals the one nearest the bar's end</summary>
        public int Priority
        {
            get => m_toolbarCore.Priority;
            set => m_toolbarCore.Priority = value;
        }

        /// <summary>
        /// The initials shown in place of the label once the bar makes this item small, when it has no icon and the bar's
        /// LabelOnlyShrinkEffect is Initials. Null, the default, takes the first letter of each word of the label.
        /// </summary>
        public string Initials
        {
            get => m_toolbarCore.Initials;
            set => m_toolbarCore.Initials = value;
        }

        /// <summary>Whether the bar has made this drop down small: icon and chevron, with its label as the tooltip. Set by the bar.</summary>
        public bool IsSmall => m_toolbarCore.IsSmall;

        AJutToolbarItemCore IAJutToolbarItem.Core => m_toolbarCore;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Its small width as its minimum, and its width with its label as its natural one</summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            m_toolbarCore.Measure(orientation, out minimum, out natural);
        }

        // ===========[ Helper Methods ]========================================
        internal override void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            m_toolbarCore.DrawContent(snapshot, width, height, foreground);
        }
    }
}
