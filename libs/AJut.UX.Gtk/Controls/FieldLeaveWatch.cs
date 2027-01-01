namespace AJut.UX.Controls
{
    using System;

    // ===========[ FieldLeaveWatch ]============================================
    // Tells an editor when its field has been left, which is when what was typed becomes the value. A window that is no longer the
    // active one has taken the keyboard, but the field is still the window's focus: going to another window and back finds the edit as
    // it was.
    //
    // GTK's EventControllerFocus says "leave" for both, and only once. After it has said so for the window, it is silent when the focus
    // then moves off the field, since the field had no keyboard left to lose. That happens: a window closed from the taskbar, a click
    // that reaches another field before the window has become active, a page changed from code. So from then until the field has the
    // keyboard again, the window's focus is watched, and so is whether the field still shows.
    // See gtk_window_root_set_focus and update_focus in https://gitlab.gnome.org/GNOME/gtk (gtkwindow.c, gtkeventcontrollerfocus.c).
    /// <summary>Calls back when the keyboard has left a field for good, and not when its window is only no longer the active one</summary>
    internal sealed class FieldLeaveWatch : IDisposable
    {
        private readonly Gtk.Widget m_field;
        private readonly Action m_onLeft;
        private readonly GObject.SignalHandler<Gtk.Widget> m_fieldUnmappedHandler;

        // One handler for every time the window is watched, since GirCore keeps each one it was given for as long as the window lives
        private readonly GObject.SignalHandler<GObject.Object, GObject.Object.NotifySignalArgs> m_windowPropertyHandler;

        // Null once disposed
        private Gtk.EventControllerFocus m_focus;

        // Set from when the window stops being the active one, with the field its focus, until the field has the keyboard again or is left
        private Gtk.Window m_inactiveWindow;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Watches <paramref name="field"/> for as long as it lives. The owner of both keeps what this makes.</summary>
        public FieldLeaveWatch (Gtk.Widget field, Action onLeft)
        {
            m_field = field;
            m_onLeft = onLeft;
            m_windowPropertyHandler = WeakRelay.For<FieldLeaveWatch, GObject.Object, GObject.Object.NotifySignalArgs>(this, OnWindowPropertyChanged);

            m_fieldUnmappedHandler = WeakRelay.For<FieldLeaveWatch, Gtk.Widget>(this, OnFieldUnmapped);

            m_focus = Gtk.EventControllerFocus.New();
            m_focus.OnEnter += WeakRelay.For<FieldLeaveWatch, Gtk.EventControllerFocus>(this, OnFocusEntered);
            m_focus.OnLeave += WeakRelay.For<FieldLeaveWatch, Gtk.EventControllerFocus>(this, OnFocusLeft);
            field.AddController(m_focus);
            field.OnUnmap += m_fieldUnmappedHandler;
        }

        /// <summary>Stops watching, for an owner that can be done with the field before the field goes. One that goes along with its field needn't.</summary>
        public void Dispose ()
        {
            if (m_focus != null)
            {
                this.StopWatchingWindow();
                m_field.OnUnmap -= m_fieldUnmappedHandler;
                m_field.RemoveController(m_focus);
                m_focus = null;
            }
        }

        // ===========[ Events ]================================================
        // The focus can go into the field's own menu and back with the window still not the active one, and GTK says "enter" then too
        private static void OnFocusEntered (FieldLeaveWatch self, Gtk.EventControllerFocus focus)
        {
            if (self.m_inactiveWindow?.GetIsActive() == true)
            {
                self.StopWatchingWindow();
            }
        }

        private static void OnFocusLeft (FieldLeaveWatch self, Gtk.EventControllerFocus focus)
        {
            self.StopWatchingWindow();
            if (self.m_field.GetMapped() && IsFocusOfItsWindow(self.m_field) && (self.m_field.GetRoot() is Gtk.Window window))
            {
                self.m_inactiveWindow = window;
                window.OnNotify += self.m_windowPropertyHandler;
                return;
            }

            self.m_onLeft();
        }

        private static void OnWindowPropertyChanged (FieldLeaveWatch self, GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            if ((e.Pspec.GetName() == "focus-widget") && !IsFocusOfItsWindow(self.m_field))
            {
                self.LeaveInactiveWindow();
            }
        }

        // The window closed, or the field's page went
        private static void OnFieldUnmapped (FieldLeaveWatch self, Gtk.Widget field) => self.LeaveInactiveWindow();

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Whether <paramref name="field"/> has its window's focus, which it keeps while the window isn't the active one. The field's own
        /// menu is inside the field, and has the focus while it is open.
        /// </summary>
        public static bool IsFocusOfItsWindow (Gtk.Widget field)
        {
            Gtk.Widget focused = field.GetRoot()?.GetFocus();
            return (focused != null) && ((focused == field) || focused.IsAncestor(field));
        }

        // ===========[ Helper Methods ]========================================
        private void LeaveInactiveWindow ()
        {
            if (m_inactiveWindow != null)
            {
                this.StopWatchingWindow();
                m_onLeft();
            }
        }

        private void StopWatchingWindow ()
        {
            if (m_inactiveWindow != null)
            {
                m_inactiveWindow.OnNotify -= m_windowPropertyHandler;
                m_inactiveWindow = null;
            }
        }
    }
}
