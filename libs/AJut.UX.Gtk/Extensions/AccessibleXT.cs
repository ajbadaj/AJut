namespace AJut.UX
{
    using System;

    /// <summary>
    /// What a widget that draws itself tells a screen reader. GTK's own widgets say it for themselves, and GTK says for every widget
    /// whether it is enabled, focused or hidden. The rest has to be said here: what it is called, whether it is pressed in, and what it
    /// opens. What kind of thing it is goes in AccessibleRole, set once, in Initialize: GTK does not let it change after the widget has shown.
    /// </summary>
    internal static class AccessibleXT
    {
        // ===========[ Public Interface Methods ]===================================
        /// <summary>Names a widget by the text it draws. With none, GTK falls back on its tooltip.</summary>
        public static void SetAccessibleName (this Gtk.Widget widget, string name) => widget.SetAccessibleText(Gtk.AccessibleProperty.Label, name);

        /// <summary>Says more about a widget, after its name: what is wrong with what is in it, say. With none, GTK falls back on its tooltip.</summary>
        public static void SetAccessibleDescription (this Gtk.Widget widget, string description) => widget.SetAccessibleText(Gtk.AccessibleProperty.Description, description);

        /// <summary>Says whether one of a set, such as a tab, is the one that is picked</summary>
        public static void SetAccessibleSelected (this Gtk.Widget widget, bool isSelected)
        {
            widget.SetAccessibleFlag(Gtk.AccessibleState.Selected, isSelected);
        }

        /// <summary>Says whether a toggle is pressed in, which is how GTK's own toggle button says it is checked</summary>
        public static void SetAccessiblePressed (this Gtk.Widget widget, bool isPressed)
        {
            widget.SetAccessibleFlag(Gtk.AccessibleState.Pressed, isPressed);
        }

        /// <summary>Says that using a widget opens a menu. Whether it is open is <see cref="SetAccessibleExpanded"/>.</summary>
        public static void SetAccessibleHasPopup (this Gtk.Widget widget)
        {
            using (var value = new GObject.Value(true))
            {
                widget.SetAccessibleProperty(Gtk.AccessibleProperty.HasPopup, value);
            }
        }

        /// <summary>Says whether what a widget opens (a menu, a list) is open</summary>
        public static void SetAccessibleExpanded (this Gtk.Widget widget, bool isExpanded)
        {
            widget.SetAccessibleFlag(Gtk.AccessibleState.Expanded, isExpanded);
        }

        // ===========[ Helper Methods ]===================================
        private static void SetAccessibleText (this Gtk.Widget widget, Gtk.AccessibleProperty property, string text)
        {
            if (String.IsNullOrEmpty(text))
            {
                ((Gtk.Accessible)widget).ResetProperty(property);
                return;
            }

            using (var value = new GObject.Value(text))
            {
                widget.SetAccessibleProperty(property, value);
            }
        }

        // GTK's own calls for these take a C argument list, which GirCore can't make. It binds the ones language bindings are meant to
        //  use, which take arrays, but only in its Internal namespace.
        private static void SetAccessibleProperty (this Gtk.Widget widget, Gtk.AccessibleProperty property, GObject.Value value)
        {
            using (GObject.Internal.ValueArray2OwnedHandle values = GObject.Internal.ValueArray2OwnedHandle.Create(new[] { value }))
            {
                Gtk.Internal.Accessible.UpdateProperty(widget.Handle.DangerousGetHandle(), 1, new[] { property }, values);
            }
        }

        private static void SetAccessibleFlag (this Gtk.Widget widget, Gtk.AccessibleState state, bool isOn)
        {
            // An integer, though gtk_accessible_state_init_value makes an enum or a boolean of one: GTK 4.22 reads it back as an integer,
            //  and says it was misused if it is anything else
            using (var value = new GObject.Value((int)(isOn ? Gtk.AccessibleTristate.True : Gtk.AccessibleTristate.False)))
            using (GObject.Internal.ValueArray2OwnedHandle values = GObject.Internal.ValueArray2OwnedHandle.Create(new[] { value }))
            {
                Gtk.Internal.Accessible.UpdateState(widget.Handle.DangerousGetHandle(), 1, new[] { state }, values);
            }
        }
    }
}
