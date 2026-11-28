namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using Android.Content;
    using Android.Runtime;
    using Android.Util;
    using AndroidColor = Android.Graphics.Color;

    /// <summary>
    /// A button colored from one accent. It is now <see cref="AJutButton"/> with <see cref="AJutButton.PropagatedAccentColor"/>
    /// set; this stays so existing layouts and code keep working, and goes at the next major version. What it adds is the
    /// accent it starts with: with none set, the AJut accent with the AJut theme loaded, and the system accent (the
    /// wallpaper derived accent on Android 12 and later, then the theme's colorAccent) without it, looked up again on a
    /// night mode switch, as it always has.
    /// </summary>
    [Obsolete("AutoBrushButton is now AJutButton with PropagatedAccentColor (ajutPropagatedAccentColor) set. Use AJutButton.")]
    [Register("ajut.ux.controls.AutoBrushButton")]
    public class AutoBrushButton : AJutButton
    {
        private AndroidColor? m_defaultAccent;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AutoBrushButton (Context context) : base(context)
        {
            this.Initialize(context);
        }

        public AutoBrushButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context);
        }

        public AutoBrushButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context);
        }

        protected AutoBrushButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// The one color every state's colors are derived from. Until it is set, the AJut accent with the AJut theme loaded,
        /// and the system accent without it.
        /// </summary>
        public new AndroidColor PropagatedAccentColor
        {
            get => base.PropagatedAccentColor ?? AJutButtonCore.FindDefaultAccent(this.Context!);
            set => base.PropagatedAccentColor = value;
        }

        // ===========[ Public Interface Methods ]===================================
        // The default accent depends on night mode (both the AJut accent and the system palette have a light and dark tone),
        // so an accent nobody set is looked up again
        protected override void OnThemeMayHaveChanged ()
        {
            if (m_defaultAccent.HasValue && (base.PropagatedAccentColor == m_defaultAccent))
            {
                m_defaultAccent = AJutButtonCore.FindDefaultAccent(this.Context!);
                base.PropagatedAccentColor = m_defaultAccent;
            }
        }

        // ===========[ Helper Methods ]===================================
        // An accent from the layout's ajutPropagatedAccentColor was read by AJutButton already; with none, it starts from the
        //  default, and remembers which default it took, so a night mode switch can tell it from one set on purpose
        private void Initialize (Context context)
        {
            if (!base.PropagatedAccentColor.HasValue)
            {
                m_defaultAccent = AJutButtonCore.FindDefaultAccent(context);
                base.PropagatedAccentColor = m_defaultAccent;
            }
        }
    }
}
