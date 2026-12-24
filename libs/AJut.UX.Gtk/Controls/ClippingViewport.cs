namespace AJut.UX.Controls
{
    using System;

    // ===========[ ClippingViewport ]===========================================
    // What a control that scrolls or slides its content puts it in: a widget with no look of its own that cuts its children off at
    // its edges, for drawing and for the pointer, so none of them shows or takes a click under what the control puts at its ends.
    // The control places the children itself, since only it knows where they go.
    [GObject.Subclass<CustomWidget>]
    internal partial class ClippingViewport : CustomWidget
    {
        public static ClippingViewport New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.SetOverflow(Gtk.Overflow.Hidden);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            for (Gtk.Widget child = this.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                this.SnapshotChild(child, snapshot);
            }
        }
    }
}
