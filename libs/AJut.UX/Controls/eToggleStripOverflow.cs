namespace AJut.UX.Controls
{
    // ===========[ eToggleStripOverflow ]=======================================
    // How a ToggleStrip responds when its items do not all fit in the length available along it
    // (its width when horizontal, its height when vertical).

    public enum eToggleStripOverflow
    {
        /// <summary>Items are clipped to the length available along the strip (the original behavior).</summary>
        Clip,

        /// <summary>The strip scrolls along its own axis so every item stays reachable.</summary>
        Scroll,

        /// <summary>
        /// Items that do not fit move into an overflow popup opened by a chevron button at the
        /// trailing edge. Selected items are kept visible in the strip where possible.
        /// </summary>
        OverflowPopup,

        /// <summary>
        /// Items that do not fit flow onto a next row (a next column, on a vertical strip), so every item shows and
        /// nothing overflows. Rows are as long as the strip's own length along its axis; a strip sized by its items wraps
        /// at the length its parent offers it, and keeps one row where it is offered no limit. Every row is filled to the
        /// strip's far end. The ToggleStrip on every stack wraps: WinUI3, WPF, AppKit, UIKit and Android.
        /// </summary>
        Wrap,
    }
}
