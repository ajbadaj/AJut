namespace AJut.UX
{
    /// <summary>Where a <see cref="TrayIcon"/> in the Mac's menu bar shows its <see cref="TrayIconBase.BadgeCount"/></summary>
    public enum eTrayBadgePlacement
    {
        /// <summary>In a small badge over the icon's top right corner, in <see cref="TrayIconBase.BadgeColor"/></summary>
        OverIcon,

        /// <summary>
        /// As text beside the icon, in the menu bar's own color. Nothing of the icon is covered, and the item is wider while
        /// there is a count.
        /// </summary>
        BesideIcon,
    }
}
