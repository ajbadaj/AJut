namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;

    /// <summary>
    /// A tray icon's <see cref="PopupMenuItem"/>s as a Win32 menu takes them: a tree of entries, with an id for each one that
    /// can be picked. A picked id leads back to its item.
    /// </summary>
    internal sealed class WindowsTrayMenu
    {
        // By id, less one: Windows gives 0 back for a menu closed with nothing picked, so no item can have it
        private readonly List<PopupMenuItem> m_pickable = new List<PopupMenuItem>();

        // ===========[ Setup/Construction/Teardown ]===========================
        public WindowsTrayMenu (IEnumerable<PopupMenuItem> items)
        {
            this.Entries = this.BuildEntries(items);
        }

        // ===========[ Properties ]============================================
        public IReadOnlyList<Entry> Entries { get; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>The item with the id Windows gave back, or null for 0 (nothing was picked)</summary>
        public PopupMenuItem? FindPicked (int id)
        {
            return ((id > 0) && (id <= m_pickable.Count)) ? m_pickable[id - 1] : null;
        }

        // ===========[ Helper Methods ]========================================
        private List<Entry> BuildEntries (IEnumerable<PopupMenuItem> items)
        {
            var entries = new List<Entry>();
            foreach (IReadOnlyList<PopupMenuItem> group in PopupMenuItem.GroupBySeparators(items))
            {
                if (entries.Count > 0)
                {
                    entries.Add(Entry.Separator);
                }

                foreach (PopupMenuItem item in group)
                {
                    // A Win32 menu takes '&' as the mark of its access key, and doubled as the character itself
                    string text = (item.Text ?? String.Empty).Replace("&", "&&");
                    if (item.HasSubmenu)
                    {
                        entries.Add(new Entry(0, text, item.IsEnabled, false, this.BuildEntries(item.Items)));
                        continue;
                    }

                    m_pickable.Add(item);
                    entries.Add(new Entry(m_pickable.Count, text, item.CanInvoke, item.IsCheckable && item.IsChecked, null));
                }
            }

            return entries;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <param name="Id">What Windows gives back when it is picked, or 0 for a separator or a submenu</param>
        /// <param name="Text">Its text, with every '&amp;' doubled; null for a separator</param>
        /// <param name="IsEnabled">False draws it grayed, and it can't be picked or opened</param>
        /// <param name="IsChecked">Whether it has a check beside it</param>
        /// <param name="Submenu">The entries it opens, or null when it opens nothing</param>
        internal sealed record Entry (int Id, string? Text, bool IsEnabled, bool IsChecked, IReadOnlyList<Entry>? Submenu)
        {
            public static Entry Separator { get; } = new Entry(0, null, false, false, null);

            public bool IsSeparator => this.Text == null;
        }
    }
}
