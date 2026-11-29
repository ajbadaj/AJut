namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using ObjCRuntime;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ BrushButton ]================================================
    // The shipped per state colored button, kept so existing code builds and looks the same: an
    // AJutButton whose twelve slots start as their themed colors, as they always have, so reading
    // one gives that color, and setting one to null draws nothing for that part, as it always has.
    // AJutButton is the same button with every slot left to its theme key until set.
    [Obsolete("BrushButton is now AJutButton, which takes the same per state colors. BrushButton is removed at the next major version.")]
    public class BrushButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        public BrushButton ()
        {
            this.NormalBackground = ThemedColors.Get(ThemedColorKeys.BrushButton_NormalBackground);
            this.NormalForeground = ThemedColors.Get(ThemedColorKeys.BrushButton_NormalForeground);
            this.NormalBorder = ThemedColors.Get(ThemedColorKeys.BrushButton_NormalBorder);
            this.PointerOverBackground = ThemedColors.Get(ThemedColorKeys.BrushButton_PointerOverBackground);
            this.PointerOverForeground = ThemedColors.Get(ThemedColorKeys.BrushButton_PointerOverForeground);
            this.PointerOverBorder = ThemedColors.Get(ThemedColorKeys.BrushButton_PointerOverBorder);
            this.PressedBackground = ThemedColors.Get(ThemedColorKeys.BrushButton_PressedBackground);
            this.PressedForeground = ThemedColors.Get(ThemedColorKeys.BrushButton_PressedForeground);
            this.PressedBorder = ThemedColors.Get(ThemedColorKeys.BrushButton_PressedBorder);
            this.DisabledBackground = ThemedColors.Get(ThemedColorKeys.BrushButton_DisabledBackground);
            this.DisabledForeground = ThemedColors.Get(ThemedColorKeys.BrushButton_DisabledForeground);
            this.DisabledBorder = ThemedColors.Get(ThemedColorKeys.BrushButton_DisabledBorder);
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected BrushButton (NativeHandle handle) : base(handle)
        {
        }

        internal override bool NullSlotMeansNoPaint => true;
    }
}
