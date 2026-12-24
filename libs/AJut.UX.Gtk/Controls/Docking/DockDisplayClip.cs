namespace AJut.UX.Controls
{
    using System;

    // ===========[ DockDisplayClip ]============================================
    // What a docked panel's display sits in. A display is never held open by its own minimum size: given less room than that it is laid
    // out at its minimum and cut off, as docked panels are on the other stacks, where GTK would otherwise make the whole window bigger
    // to fit it.
    //
    // It is a widget of its own because cutting off what is drawn isn't enough. GTK finds what is under the pointer by where widgets
    // are, so the part that doesn't show would still take clicks, over whatever is there. It leaves out what is past the edges of a
    // widget that hides its overflow.
    [GObject.Subclass<CustomWidget>]
    internal partial class DockDisplayClip : CustomWidget
    {
        private Gtk.Widget m_display;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes one around a panel's display, or null for a panel with nothing to show</summary>
        public static DockDisplayClip New (Gtk.Widget display)
        {
            DockDisplayClip clip = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            clip.m_display = display;

            // The zone that showed it last can still have it, when a panel moves from one to the other
            if (display?.GetParent() is DockDisplayClip showedLast)
            {
                showedLast.Release();
            }
            else if (display?.GetParent() != null)
            {
                display.Unparent();
            }

            display?.SetParent(clip);
            return clip;
        }

        partial void Initialize () => this.SetOverflow(Gtk.Overflow.Hidden);

        /// <summary>Lets go of the display, so another zone can show it</summary>
        public void Release ()
        {
            if (m_display?.GetParent() == this)
            {
                m_display.Unparent();
            }

            m_display = null;
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            m_display?.Measure(orientation, -1, out int _, out natural, out int _, out int _);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            if ((m_display != null) && m_display.ShouldLayout())
            {
                m_display.Measure(Gtk.Orientation.Horizontal, -1, out int leastWidth, out int _, out int _, out int _);
                int displayWidth = Math.Max(leastWidth, width);
                m_display.Measure(Gtk.Orientation.Vertical, displayWidth, out int leastHeight, out int _, out int _, out int _);
                m_display.Allocate(displayWidth, Math.Max(leastHeight, height), -1, null);
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            if (m_display != null)
            {
                this.SnapshotChild(m_display, snapshot);
            }
        }
    }
}
