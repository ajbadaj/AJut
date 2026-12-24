namespace AJut.UX.Tests
{
    using System;

    /// <summary>A window on the hidden display with the widgets under test in it, one above the other, each at the size it asks for</summary>
    internal sealed class TestWindow : IDisposable
    {
        private readonly Gtk.Window m_window;
        private readonly Gtk.Box m_content;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <summary>Opens the window. Make and dispose it on the GTK thread.</summary>
        public TestWindow (params Gtk.Widget[] widgets)
        {
            const int kRoomAround = 40;

            m_window = Gtk.Window.New();
            m_content = Gtk.Box.New(Gtk.Orientation.Vertical, kRoomAround);
            m_content.SetMarginTop(kRoomAround);
            m_content.SetMarginBottom(kRoomAround);
            m_content.SetMarginStart(kRoomAround);
            m_content.SetMarginEnd(kRoomAround);
            foreach (Gtk.Widget widget in widgets)
            {
                widget.SetHalign(Gtk.Align.Start);
                m_content.Append(widget);
            }

            m_window.SetChild(m_content);
            m_window.Present();
        }

        public void Dispose () => m_window.Destroy();

        // ===========[ Properties ]===================================
        public Gtk.Window Window => m_window;

        /// <summary>What the X server calls the window, for giving it the keyboard</summary>
        public ulong WindowId => GdkX11Native.GetWindowId(m_window.GetSurface());

        // ===========[ Public Interface Methods ]===================================
        public void Add (Gtk.Widget widget) => m_content.Append(widget);
        public void Remove (Gtk.Widget widget) => m_content.Remove(widget);
    }
}
