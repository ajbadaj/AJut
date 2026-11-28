namespace AJut.UX.Controls
{
    using System;

    /// <summary>
    /// The one accent button from before the AJut button family. It is an <see cref="AJutButton"/> now, whose
    /// PropagatedAccentColor derives every state the same way, and its default style still starts it on the system accent,
    /// so it looks exactly as it did. Use AJutButton and set PropagatedAccentColor.
    /// </summary>
    [Obsolete("AutoBrushButton is now AJutButton with PropagatedAccentColor set. AutoBrushButton will be removed in the next major version.")]
    public class AutoBrushButton : AJutButton
    {
        public AutoBrushButton ()
        {
            this.DefaultStyleKey = typeof(AutoBrushButton);
        }
    }
}
