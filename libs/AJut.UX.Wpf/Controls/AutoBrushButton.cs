namespace AJut.UX.Controls
{
    using System;
    using System.Windows;

    /// <summary>
    /// A button colored by a single accent. Kept so existing markup and code go on working exactly as before: it is an
    /// <see cref="AJutButton"/> whose default style gives <see cref="AJutButton.PropagatedAccentColor"/> the light theme
    /// accent (the AJut primary highlight when themed), so an untouched one still draws in the accent, and ghosted it still
    /// rests in its own Foreground.
    /// </summary>
    [Obsolete("Use AJutButton with PropagatedAccentColor set, which derives the same palette. AutoBrushButton is removed in the next major version.")]
    public class AutoBrushButton : AJutButton
    {
        static AutoBrushButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AutoBrushButton), new FrameworkPropertyMetadata(typeof(AutoBrushButton)));
        }
    }
}
