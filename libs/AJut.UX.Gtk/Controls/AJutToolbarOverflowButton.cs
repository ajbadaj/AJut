namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;

    // ===========[ AJutToolbarOverflowButton ]==================================
    // The button at the end of an AJutToolbar that lists what the bar has hidden: a PopupMenuButton
    // with three dots on it, sized like a small item and drawn like the items (ghosted, symbol
    // colored). Its menu is filled by the bar each time it opens, so every entry's label, check and
    // enabled state is current. It finds its bar by its parent, so it never keeps one.
    [GObject.Subclass<PopupMenuButton>]
    internal partial class AJutToolbarOverflowButton : PopupMenuButton
    {
        // The button's name, for its tooltip and a screen reader
        private const string kName = "More";

        private static readonly PathMarkupData kDots = PathMarkup.Parse("M1,8 A1.5,1.5 0 1 1 4,8 A1.5,1.5 0 1 1 1,8 Z M6.5,8 A1.5,1.5 0 1 1 9.5,8 A1.5,1.5 0 1 1 6.5,8 Z M12,8 A1.5,1.5 0 1 1 15,8 A1.5,1.5 0 1 1 12,8 Z");

        // ===========[ Setup/Construction/Teardown ]===========================
        public static new AJutToolbarOverflowButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.Core = new AJutToolbarItemCore(this, hasChevron: false)
            {
                Icon = kDots,
                Label = kName,
                IsSmall = true,
            };
        }

        // ===========[ Properties ]============================================
        public AJutToolbarItemCore Core { get; private set; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Only ever small</summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            this.Core.Measure(orientation, out minimum, out _);
            natural = minimum;
        }

        // ===========[ Helper Methods ]========================================
        internal override void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            this.Core.DrawContent(snapshot, width, height, foreground);
        }

        internal override void OnMenuOpening () => (this.GetParent() as AJutToolbar)?.FillOverflowMenu();
    }
}
