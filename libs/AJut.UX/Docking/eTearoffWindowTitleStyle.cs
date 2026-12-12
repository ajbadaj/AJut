namespace AJut.UX.Docking
{
    /// <summary>
    /// How a docking manager titles its tearoff windows: the title the OS shows for each one in its taskbar entry and window
    /// switchers (Alt+Tab and Task View on Windows), and to screen readers
    /// </summary>
    public enum eTearoffWindowTitleStyle
    {
        /// <summary>
        /// Each tearoff takes the title of its first panel (the first tab of its first zone), following that panel's title
        /// as it changes. A tearoff with no panel titled in text falls back the way <see cref="Fixed"/> does.
        /// </summary>
        First,

        /// <summary>
        /// Each tearoff lists its panels' titles, comma separated, up to the manager's summary limit, and past it reads as its
        /// first panel's title and how many more ("Panel A +2"), following the panels as they come, go and are renamed. A
        /// tearoff with no panel titled in text falls back the way <see cref="Fixed"/> does.
        /// </summary>
        Summary,

        /// <summary>
        /// Every tearoff takes the manager's fixed tearoff title, or the root window's title when that is empty
        /// </summary>
        Fixed,
    }
}
