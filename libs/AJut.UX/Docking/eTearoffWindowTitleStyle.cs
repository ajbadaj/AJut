namespace AJut.UX.Docking
{
    /// <summary>
    /// How a docking manager titles its tearoff windows: the title the OS shows for each one in its taskbar entry and window
    /// switchers (Alt+Tab and Task View on Windows), and to screen readers
    /// </summary>
    public enum eTearoffWindowTitleStyle
    {
        /// <summary>
        /// Every tearoff takes the manager's fixed tearoff title, or the root window's title when that is empty
        /// </summary>
        Fixed,

        /// <summary>
        /// Each tearoff takes the title of its selected panel, following the selection and the panel's title as they change.
        /// A panel whose title is not text, or is empty, falls back the way <see cref="Fixed"/> does.
        /// </summary>
        SelectedTab,
    }
}
