namespace AJut.UX.Controls
{
    // ===========[ PendingText ]================================================
    // An editor that waits to write its text, such as a PropertyGrid's, does so when the keyboard leaves it. The close button of a
    // window, a shortcut, and a page being swapped out all move no keyboard, so an app that saves then saves the old text. The
    // keyboard is taken away for that, and given straight back, since typing can still go on.
    /// <summary>Has the text being typed in a window written before something reads it</summary>
    internal static class PendingText
    {
        /// <summary>
        /// Has whatever has the window's keyboard write its text, as it does when the keyboard leaves, and gives the keyboard back
        /// with the cursor and any selection where they were
        /// </summary>
        public static void Write (Gtk.Window window)
        {
            Gtk.Widget focused = window.GetFocus();
            if (focused == null)
            {
                return;
            }

            var text = focused as Gtk.Editable;
            int selectionStart = 0;
            int selectionEnd = 0;
            text?.GetSelectionBounds(out selectionStart, out selectionEnd);
            bool isCursorAtStart = (text != null) && (text.GetPosition() == selectionStart);
            window.SetFocus(null);

            // What was written can have changed what the window shows
            if (!focused.GetMapped() || (focused.GetRoot() != window) || (window.GetFocus() != null))
            {
                return;
            }

            // GTK selects all of a text it gives the keyboard to, and the next key would then replace it. The cursor goes at the second of
            //  the two places.
            window.SetFocus(focused);
            text?.SelectRegion(isCursorAtStart ? selectionEnd : selectionStart, isCursorAtStart ? selectionStart : selectionEnd);
        }
    }
}
