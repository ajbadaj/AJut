namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using ObjCRuntime;

    /// <summary>
    /// The shipped per state colored button, kept so existing code builds and looks the same: an AJutButton whose twelve
    /// slots start as the stock button key colors, as they always have, so reading one gives that color, and setting one
    /// to null paints nothing for that part, as it always has. AJutButton is the same button with every slot left to its
    /// theme key until set.
    /// </summary>
    [Obsolete("BrushButton is now AJutButton, which takes the same per state colors. BrushButton is removed at the next major version.")]
    public class BrushButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===================================
        public BrushButton ()
        {
            this.NormalBackground = ThemedColors.Get(ThemedColorKeys.ButtonBackground);
            this.NormalForeground = ThemedColors.Get(ThemedColorKeys.ButtonForeground);
            this.NormalBorderBrush = ThemedColors.Get(ThemedColorKeys.ButtonBorderBrush);
            this.PointerOverBackground = ThemedColors.Get(ThemedColorKeys.ButtonBackgroundPointerOver);
            this.PointerOverForeground = ThemedColors.Get(ThemedColorKeys.ButtonForegroundPointerOver);
            this.PointerOverBorderBrush = ThemedColors.Get(ThemedColorKeys.ButtonBorderBrushPointerOver);
            this.PressedBackground = ThemedColors.Get(ThemedColorKeys.ButtonBackgroundPressed);
            this.PressedForeground = ThemedColors.Get(ThemedColorKeys.ButtonForegroundPressed);
            this.PressedBorderBrush = ThemedColors.Get(ThemedColorKeys.ButtonBorderBrushPressed);
            this.DisabledBackground = ThemedColors.Get(ThemedColorKeys.ButtonBackgroundDisabled);
            this.DisabledForeground = ThemedColors.Get(ThemedColorKeys.ButtonForegroundDisabled);
            this.DisabledBorderBrush = ThemedColors.Get(ThemedColorKeys.ButtonBorderBrushDisabled);
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected BrushButton (NativeHandle handle) : base(handle)
        {
        }

        internal override bool NullSlotMeansNoPaint => true;
    }
}
