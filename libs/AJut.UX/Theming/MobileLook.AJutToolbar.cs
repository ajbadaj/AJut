namespace AJut.UX.Theming
{
    public static partial class MobileLook
    {
        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// AJutToolbar: with the AJut theme loaded, the bar sits on the banner surface, outlined in the common border with
        /// rounded corners, its items inset from that border, as the WinUI3 and WPF bars do. Unthemed, the bar draws nothing
        /// of its own but keeps a border width, so a border color set on it shows. Its items are ghosted, symbol colored AJut
        /// buttons, so they take the button family's keys; its separators take the common border.
        /// </summary>
        public static class AJutToolbar
        {
            // ===========[ Keys ]===================================
            /// <summary>The bar's fill, themed only</summary>
            public const string Surface = "AJut_Brush_BannerBackground";

            /// <summary>The bar's border, themed only</summary>
            public const string Border = "AJut_Brush_BorderCommon";

            /// <summary>The line a separator draws across the bar</summary>
            public const string Separator = "AJut_Brush_BorderCommon";

            // ===========[ Sizes ]===================================
            /// <summary>The bar's corner radius, themed only</summary>
            public const float CornerRadius = 6f;

            /// <summary>The space between the bar's border and its items, themed only</summary>
            public const float Padding = 5f;

            /// <summary>The bar's border thickness, themed or not</summary>
            public const float BorderThickness = 1f;

            /// <summary>An item's icon is drawn in a square this size</summary>
            public const float IconSize = 20f;

            /// <summary>
            /// The least an item is across and along the bar, on a touch stack (UIKit, Android): every item is at least this
            /// wide and tall, and a label-only item made small shrinks its label to it. The bar's MinItemSize defaults to it.
            /// </summary>
            public const float MinItemSize = 35f;

            /// <summary>
            /// MinItemSize's default on a desktop stack (AppKit, WinUI3, WPF), whose items are smaller than a touch stack's: a
            /// 16 point icon and its padding, so desktop bars keep the height they have
            /// </summary>
            public const float DesktopMinItemSize = 30f;

            /// <summary>The space between an item's edges and its icon or label, left and right</summary>
            public const float ItemPaddingHorizontal = 8f;

            /// <summary>The space between an item's edges and its icon or label, top and bottom</summary>
            public const float ItemPaddingVertical = 6f;

            /// <summary>The space between an item's icon and its label, and before a drop down's chevron</summary>
            public const float IconLabelGap = 6f;

            /// <summary>A separator's line thickness</summary>
            public const float SeparatorThickness = 1f;

            /// <summary>The space on either side of a separator's line, along the bar</summary>
            public const float SeparatorAlongMargin = 4f;

            /// <summary>The space between a separator's line and the bar's edges, across the bar</summary>
            public const float SeparatorAcrossMargin = 6f;
        }
    }
}
