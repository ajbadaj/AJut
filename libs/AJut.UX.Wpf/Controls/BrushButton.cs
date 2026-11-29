namespace AJut.UX.Controls
{
    using System;
    using System.Windows;

    /// <summary>
    /// A button whose per state brushes are plain dependency properties. Kept so existing markup and code go on working
    /// exactly as before: every slot is <see cref="AJutButton"/>'s own, with the same names, defaults and theme, so
    /// <c>BrushButton.NormalBackgroundProperty</c> and the rest still compile.
    /// </summary>
    [Obsolete("Use AJutButton, which has the same per state brush properties. BrushButton is removed in the next major version.")]
    public class BrushButton : AJutButton
    {
        static BrushButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(BrushButton), new FrameworkPropertyMetadata(typeof(BrushButton)));
        }
    }
}
