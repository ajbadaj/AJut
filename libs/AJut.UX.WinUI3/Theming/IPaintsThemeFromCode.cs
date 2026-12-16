namespace AJut.UX.Theming
{
    /// <summary>
    /// A control that paints brushes it looks up from code for its theme, and so repaints on its ActualThemeChanged. WinUI
    /// doesn't raise ActualThemeChanged inside an open popup, so <see cref="PopupTheming"/> calls
    /// <see cref="OnActualThemeChanged"/> on each one in an element whose theme it changes while the element is open.
    /// </summary>
    internal interface IPaintsThemeFromCode
    {
        /// <summary>The control's ActualTheme changed: look its brushes up again and repaint</summary>
        void OnActualThemeChanged ();
    }
}
