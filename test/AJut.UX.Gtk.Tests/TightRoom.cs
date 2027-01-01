namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;

    /// <summary>
    /// Gives one widget a set length, whatever it asks for, and as much the other way as it wants at that length: what happens
    /// to it in a window too small for all of it
    /// </summary>
    [GObject.Subclass<CustomWidget>]
    internal partial class TightRoom : CustomWidget
    {
        private Gtk.Widget m_child;
        private Gtk.Orientation m_orientation;
        private int m_length;

        public static TightRoom New (Gtk.Widget child, Gtk.Orientation orientation, int length)
        {
            TightRoom room = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            room.m_child = child;
            room.m_orientation = orientation;
            room.m_length = length;
            child.SetParent(room);
            return room;
        }

        /// <summary>Changes the length, as a person does by sizing the window</summary>
        public void SetLength (int length)
        {
            m_length = length;
            this.QueueResize();
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            m_child.Measure(orientation, orientation == m_orientation ? -1 : m_length, out minimum, out natural, out _, out _);
            if (orientation == m_orientation)
            {
                minimum = m_length;
                natural = m_length;
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline) => m_child.Allocate(width, height, baseline, null);
        protected override void OnSnapshot (Gtk.Snapshot snapshot) => this.SnapshotChild(m_child, snapshot);
    }
}
