namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using ObjCRuntime;
    using UIKit;

    /// <summary>
    /// The shipped one accent button, kept so existing code builds and looks the same: an AJutButton whose accent, while
    /// none is set (null, the default), is the AJut accent (SystemAccentColor) when the theme is loaded, and otherwise the
    /// view's TintColor, the way UIKit's own buttons pick up the app's accent, and follows the tint as it changes. AJutButton
    /// is the same button with no accent until one is set.
    /// </summary>
    [Obsolete("AutoBrushButton is now AJutButton with its PropagatedAccentColor set. AutoBrushButton is removed at the next major version.")]
    public class AutoBrushButton : AJutButton
    {
        private UIColor m_ownAccent;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AutoBrushButton ()
        {
            this.ApplyAccent();
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected AutoBrushButton (NativeHandle handle) : base(handle)
        {
            this.ApplyAccent();
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// The accent the whole palette is derived from. Null (the default) uses the AJut accent (SystemAccentColor) when
        /// the theme is loaded, and otherwise the view's TintColor.
        /// </summary>
        public new UIColor PropagatedAccentColor
        {
            get => m_ownAccent;
            set
            {
                m_ownAccent = value;
                this.ApplyAccent();
            }
        }

        // ===========[ Public Interface Methods ]===================================
        public override void TintColorDidChange ()
        {
            base.TintColorDidChange();
            if (m_ownAccent == null)
            {
                this.ApplyAccent();
            }
        }

        private void ApplyAccent ()
        {
            base.PropagatedAccentColor = m_ownAccent
                ?? ThemedColors.Get(ThemedColorKeys.SystemAccentColor)
                ?? this.TintColor
                ?? UIColor.SystemBlue;
        }
    }
}
