namespace AJut.UX.Tests
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Whether a closed menu or other popover has let go of its window. GTK only empties the window of a popover that is kept, and
    /// some desktops go on showing what was last in it: WSL's leaves a picture of the menu that takes no clicks.
    /// </summary>
    internal static class PopoverCheck
    {
        // ===========[ Public Interface Methods ]===================================
        /// <summary>Waits for every popover in <paramref name="owner"/> that isn't showing to have let go of its window</summary>
        public static void WaitUntilClosedOnesAreLetGo (Gtk.Widget owner)
        {
            GtkTestThread.WaitUntil(() => FindPopovers(owner).All(popover => popover.GetMapped() || !popover.GetRealized()), "what closed let go of its window");
        }

        /// <summary>Every popover in a widget, those inside other popovers included</summary>
        public static IEnumerable<Gtk.Popover> FindPopovers (Gtk.Widget widget)
        {
            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (child is Gtk.Popover popover)
                {
                    yield return popover;
                }

                foreach (Gtk.Popover inside in FindPopovers(child))
                {
                    yield return inside;
                }
            }
        }
    }
}
