namespace AJut.UX.Controls
{
    using System;
    using Android.Content;
    using Android.Runtime;
    using Android.Util;

    /// <summary>
    /// A button whose per state colors are plain properties. It is now <see cref="AJutButton"/>, which has every slot it
    /// had, under the same names and layout attributes, and draws the same; this stays so existing layouts and code keep
    /// working, and goes at the next major version.
    /// </summary>
    [Obsolete("BrushButton is now AJutButton, which has the same per state color properties and layout attributes. Use AJutButton.")]
    [Register("ajut.ux.controls.BrushButton")]
    public class BrushButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===================================
        public BrushButton (Context context) : base(context)
        {
        }

        public BrushButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
        }

        public BrushButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
        }

        protected BrushButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }
    }
}
