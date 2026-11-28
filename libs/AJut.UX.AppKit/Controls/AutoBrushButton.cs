namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using AppKit;
    using ObjCRuntime;

    // ===========[ AutoBrushButton ]============================================
    // The shipped one accent button, kept so existing code builds and looks the same: an
    // AJutButton whose accent defaults to the AJut accent with the theme loaded, and to the
    // system accent color without it, which the user picks in System Settings. Setting it to null
    // puts that default back, as it always has. AJutButton is the same button with no accent until
    // one is set.
    [Obsolete("AutoBrushButton is now AJutButton with its PropagatedAccentColor set. AutoBrushButton is removed at the next major version.")]
    public class AutoBrushButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        public AutoBrushButton ()
        {
            base.PropagatedAccentColor = DefaultAccent;
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected AutoBrushButton (NativeHandle handle) : base(handle)
        {
            base.PropagatedAccentColor = DefaultAccent;
        }

        // ===========[ Properties ]============================================
        /// <summary>The color every state is derived from. By default, and when set to null, the AJut accent with the theme loaded and the system accent color without it.</summary>
        public new NSColor PropagatedAccentColor
        {
            get => base.PropagatedAccentColor;
            set => base.PropagatedAccentColor = value ?? DefaultAccent;
        }

        private static NSColor DefaultAccent => ThemedColors.Get(ThemedColorKeys.AutoBrushButton_Accent);
    }
}
