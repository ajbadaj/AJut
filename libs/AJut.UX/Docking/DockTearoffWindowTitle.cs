namespace AJut.UX.Docking
{
    using System;
    using AJut.Tree;

    /// <summary>
    /// The rules for a tearoff window's title, shared by every stack's docking manager: which panel titles a tearoff, and
    /// what text the title gets from it
    /// </summary>
    public static class DockTearoffWindowTitle
    {
        /// <summary>
        /// The panel that titles a tearoff whose root zone is <paramref name="rootZone"/>: the selected panel of the first
        /// zone in the tree that holds any, so a split tearoff takes the selected tab of its first (top or left) leaf. Null
        /// when the tearoff holds no panels.
        /// </summary>
        public static DockingContentAdapterModel? FindTitlePanel (DockZoneViewModel rootZone)
        {
            if (rootZone == null)
            {
                return null;
            }

            foreach (DockZoneViewModel zone in TreeTraversal<DockZoneViewModel>.All(rootZone))
            {
                int count = zone.DockedContent.Count;
                if (count > 0)
                {
                    return zone.DockedContent[Math.Clamp(zone.SelectedIndex, 0, count - 1)];
                }
            }

            return null;
        }

        /// <summary>
        /// The title text for a tearoff. <see cref="eTearoffWindowTitleStyle.SelectedTab"/> takes
        /// <paramref name="titlePanel"/>'s title when it is non-empty text. Otherwise, and for
        /// <see cref="eTearoffWindowTitleStyle.Fixed"/>, it is <paramref name="fixedTitle"/>, or
        /// <paramref name="rootWindowTitle"/> when that is empty too, so a tearoff is never left with a toolkit's default
        /// title.
        /// </summary>
        public static string Pick (
            eTearoffWindowTitleStyle style,
            DockingContentAdapterModel? titlePanel,
            string? fixedTitle,
            string? rootWindowTitle
        )
        {
            if ((style == eTearoffWindowTitleStyle.SelectedTab)
                && (titlePanel?.TitleContent is string panelTitle)
                && (panelTitle.Length > 0))
            {
                return panelTitle;
            }

            if (!string.IsNullOrEmpty(fixedTitle))
            {
                return fixedTitle;
            }

            return rootWindowTitle ?? string.Empty;
        }
    }
}
