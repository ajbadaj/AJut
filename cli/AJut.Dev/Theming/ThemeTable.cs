namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>The keys one theme file gives, in the file's order</summary>
    public sealed class ThemeTable
    {
        private readonly List<ThemeEntry> m_entries;
        private readonly Dictionary<string, ThemeEntry> m_byKey;

        public ThemeTable (string name, IEnumerable<ThemeEntry> entries)
        {
            this.Name = name;
            m_entries = entries.ToList();
            m_byKey = m_entries.ToDictionary(entry => entry.Key);
        }

        /// <summary>What to call it when something in it is wrong: the file it came from</summary>
        public string Name { get; }

        public IReadOnlyList<ThemeEntry> Entries => m_entries;

        public ThemeEntry FindOrNull (string key) => m_byKey.GetValueOrDefault(key);

        /// <summary>This table with <paramref name="changes"/> in place of its own entries, which is what a touch palette is</summary>
        public ThemeTable LayOver (ThemeTable changes)
        {
            IEnumerable<ThemeEntry> added = changes.Entries.Where(change => this.FindOrNull(change.Key) == null);
            return new ThemeTable(changes.Name, m_entries.Select(entry => changes.FindOrNull(entry.Key) ?? entry).Concat(added));
        }
    }
}
