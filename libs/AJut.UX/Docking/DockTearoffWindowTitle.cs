namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.Tree;

    /// <summary>
    /// The rules for a tearoff window's title, shared by every stack's docking manager: which panels title a tearoff, and
    /// what text the title gets from them
    /// </summary>
    public static class DockTearoffWindowTitle
    {
        /// <summary>
        /// The most panel titles a <see cref="eTearoffWindowTitleStyle.Summary"/> title lists by name, by default
        /// </summary>
        public const int kDefaultSummaryLimit = 3;

        /// <summary>
        /// The panels a tearoff whose root zone is <paramref name="rootZone"/> holds, in layout order: zone by zone through
        /// its tree, so a split tearoff lists its first (top or left) zone first, and each zone's tabs in order. Empty when
        /// the tearoff holds no panels.
        /// </summary>
        public static List<DockingContentAdapterModel> FindPanels (DockZoneViewModel rootZone)
        {
            var panels = new List<DockingContentAdapterModel>();
            if (rootZone == null)
            {
                return panels;
            }

            foreach (DockZoneViewModel zone in TreeTraversal<DockZoneViewModel>.All(rootZone))
            {
                panels.AddRange(zone.DockedContent);
            }

            return panels;
        }

        /// <summary>
        /// The title text for a tearoff holding <paramref name="panels"/>, in layout order. Only a panel whose title is
        /// non-empty text counts. <see cref="eTearoffWindowTitleStyle.First"/> takes the first one's title, and
        /// <see cref="eTearoffWindowTitleStyle.Summary"/> lists them all, comma separated, while there are no more than
        /// <paramref name="summaryLimit"/> (taken as at least 1), or past that the first one's title and how many more
        /// ("Panel A +2"). When no panel counts, and for <see cref="eTearoffWindowTitleStyle.Fixed"/>, it is
        /// <paramref name="fixedTitle"/>, or <paramref name="rootWindowTitle"/> when that is empty too, so a tearoff is never
        /// left with a toolkit's default title.
        /// </summary>
        public static string Pick (
            eTearoffWindowTitleStyle style,
            IReadOnlyList<DockingContentAdapterModel> panels,
            string? fixedTitle,
            string? rootWindowTitle,
            int summaryLimit
        )
        {
            if (style != eTearoffWindowTitleStyle.Fixed)
            {
                List<string> panelTitles = (panels ?? Array.Empty<DockingContentAdapterModel>())
                    .Select(p => p.TitleContent as string)
                    .Where(t => !string.IsNullOrEmpty(t))
                    .Select(t => t!)
                    .ToList();

                if (panelTitles.Count > 0)
                {
                    return style == eTearoffWindowTitleStyle.First
                        ? panelTitles[0]
                        : Summarize(panelTitles, summaryLimit);
                }
            }

            if (!string.IsNullOrEmpty(fixedTitle))
            {
                return fixedTitle;
            }

            return rootWindowTitle ?? string.Empty;
        }

        private static string Summarize (List<string> panelTitles, int summaryLimit)
        {
            if (panelTitles.Count <= Math.Max(summaryLimit, 1))
            {
                return string.Join(", ", panelTitles);
            }

            return $"{panelTitles[0]} +{panelTitles.Count - 1}";
        }
    }
}
