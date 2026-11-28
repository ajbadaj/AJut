namespace AJut.UX.Controls
{
    using System;

    /// <summary>
    /// The button with per state brushes from before the AJut button family. It is an <see cref="AJutButton"/> now, which
    /// has the same twelve slots, and its default style still sets each one to the stock button brush, so it looks and
    /// reads exactly as it did. Use AJutButton.
    /// </summary>
    [Obsolete("BrushButton is now AJutButton, which has the same per state brushes. BrushButton will be removed in the next major version.")]
    public class BrushButton : AJutButton
    {
        public BrushButton ()
        {
            this.DefaultStyleKey = typeof(BrushButton);
        }
    }
}
