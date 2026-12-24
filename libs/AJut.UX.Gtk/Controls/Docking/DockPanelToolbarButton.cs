namespace AJut.UX.Controls
{
    using System;

    // ===========[ DockPanelToolbarButton ]=====================================
    // What the two buttons of a DockPanelToolbarView share: WinUI3's size, padding and corners, at least 28 pixels square so a short
    // label still makes a comfortable target. Each is an AJutButton that answers its theme keys with the WinUI3 docking toolbar's own.
    //
    // In a toolbar, a click goes to it by asking what the button is in, rather than by a handler on Clicked: GTK keeps a child's C#
    // half, and a handler of the toolbar's on it would keep the toolbar as well.
    [GObject.Subclass<AJutButton>]
    public partial class DockPanelToolbarButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        partial void Initialize ()
        {
            const double kCornerRadius = 3.0;

            this.Padding = new ButtonPadding(4, 2, 4, 2);
            this.CornerRadius = kCornerRadius;
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            const int kMinimumSize = 28;

            base.OnMeasure(orientation, forSize, out minimum, out natural);
            minimum = Math.Max(minimum, kMinimumSize);
            natural = Math.Max(natural, kMinimumSize);
        }

        protected override void OnClick ()
        {
            base.OnClick();
            (this.GetAncestor(DockPanelToolbarView.GetGType()) as DockPanelToolbarView)?.OnButtonClicked(this);
        }
    }
}
