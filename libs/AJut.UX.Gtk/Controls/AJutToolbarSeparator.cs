namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ AJutToolbarSeparator ]=======================================
    // A line between groups of items on an AJutToolbar, across the bar: upright in a horizontal
    // bar, flat in a vertical one. It shows only between two items on the bar, never leading,
    // trailing or beside another, and divides groups in the overflow menu the same way. The line
    // is the common border with the AJut theme loaded, and the border GTK gives a button without it.
    [GObject.Subclass<CustomWidget>]
    public partial class AJutToolbarSeparator : CustomWidget, IAJutToolbarItem
    {
        private Gtk.Orientation m_barOrientation = Gtk.Orientation.Horizontal;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a separator</summary>
        public static AJutToolbarSeparator New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Separator;
        }

        // ===========[ Properties ]============================================
        AJutToolbarItemCore IAJutToolbarItem.Core => null;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Its line and the space beside it along the bar. Across it, it takes whatever the bar is, so it asks for no least.</summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            const int kAlong = (int)(MobileLook.AJutToolbar.SeparatorThickness + (2 * MobileLook.AJutToolbar.SeparatorAlongMargin));
            const int kAcross = (int)(MobileLook.AJutToolbar.SeparatorThickness + (2 * MobileLook.AJutToolbar.SeparatorAcrossMargin));

            bool isAlong = orientation == m_barOrientation;
            minimum = isAlong ? kAlong : 0;
            natural = isAlong ? kAlong : kAcross;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kThickness = MobileLook.AJutToolbar.SeparatorThickness;
            const double kAcrossMargin = MobileLook.AJutToolbar.SeparatorAcrossMargin;

            int width = this.GetWidth();
            int height = this.GetHeight();
            if (m_barOrientation == Gtk.Orientation.Horizontal)
            {
                snapshot.AppendThemedBox(ThemedColorKeys.AJutToolbar_Separator, (width - kThickness) / 2.0, kAcrossMargin, kThickness, height - (2.0 * kAcrossMargin));
            }
            else
            {
                snapshot.AppendThemedBox(ThemedColorKeys.AJutToolbar_Separator, kAcrossMargin, (height - kThickness) / 2.0, width - (2.0 * kAcrossMargin), kThickness);
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>Runs the line across a bar of this orientation</summary>
        internal void SetBarOrientation (Gtk.Orientation barOrientation)
        {
            if (m_barOrientation != barOrientation)
            {
                m_barOrientation = barOrientation;
                this.QueueResize();
            }
        }
    }
}
