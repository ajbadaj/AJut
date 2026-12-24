namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>How a kind of file states a key, and how it writes comments around them</summary>
    public sealed class KeyedLineSyntax
    {
        private static readonly Regex kNamed = new Regex(@"\s(?:x:Key|name)=", RegexOptions.CultureInvariant);

        private readonly Regex m_entry;
        private readonly string m_commentStart;
        private readonly string m_commentEnd;

        private KeyedLineSyntax (string entry, string commentStart, string commentEnd)
        {
            m_entry = new Regex(entry, RegexOptions.CultureInvariant);
            m_commentStart = commentStart;
            m_commentEnd = commentEnd;
        }

        /// <summary>{ "Key", Value }, with nothing else on the line, a comment included</summary>
        public static KeyedLineSyntax CSharpEntry { get; } = new KeyedLineSyntax(@"^\s*\{ ""(?<key>\w+)"", [^{}/]* \},$", "//", null);

        /// <summary>public const string Name = "Key";</summary>
        public static KeyedLineSyntax CSharpConstant { get; } = new KeyedLineSyntax(@"^\s*public const string \w+ = ""(?<key>\w+)"";$", "//", null);

        /// <summary>
        /// An element that is named by its x:Key or its name, on one line, or on several where the last ends with its
        /// closing tag
        /// </summary>
        public static KeyedLineSyntax Xml { get; } = new KeyedLineSyntax(@"^\s*<(?<tag>[\w:]+)\s+(?:x:Key|name)=""(?<key>\w+)""", "<!--", "-->");

        /// <summary>
        /// How many lines, from <paramref name="start"/> on, are a comment or blank: 0 when the line is anything else
        /// </summary>
        public int CountBetweenEntries (IReadOnlyList<string> lines, int start)
        {
            string line = lines[start].Trim();
            if (line.Length == 0)
            {
                return 1;
            }

            if (!line.StartsWith(m_commentStart))
            {
                return 0;
            }

            if (m_commentEnd == null)
            {
                return 1;
            }

            // Something after the comment on its last line may be a key, which would be missed if the line counted as a comment
            for (int end = start; end < lines.Count; ++end)
            {
                int commentEnd = lines[end].IndexOf(m_commentEnd);
                if (commentEnd >= 0)
                {
                    bool isAlone = lines[end][(commentEnd + m_commentEnd.Length)..].Trim().Length == 0;
                    return isAlone ? end - start + 1 : 0;
                }
            }

            return 0;
        }

        /// <summary>The key stated at <paramref name="start"/> and how many lines it takes, or null when none is stated there</summary>
        public Entry ReadEntryOrNull (IReadOnlyList<string> lines, int start)
        {
            Match entry = m_entry.Match(lines[start]);
            if (!entry.Success)
            {
                return null;
            }

            string key = entry.Groups["key"].Value;
            if (!entry.Groups["tag"].Success)
            {
                return new Entry(key, 1);
            }

            // A comment in or after the element, or a second key, would be lost with the lines it's on. That isn't one key any more.
            string closingTag = $"</{entry.Groups["tag"].Value}>";
            for (int end = start; end < lines.Count; ++end)
            {
                string line = lines[end].TrimEnd();
                if (line.Contains(m_commentStart) || kNamed.Count(line) > (end == start ? 1 : 0))
                {
                    return null;
                }

                if (line.EndsWith(closingTag) || (end == start && line.EndsWith("/>")))
                {
                    return new Entry(key, end - start + 1);
                }
            }

            return null;
        }

        public sealed record Entry (string Key, int LineCount);
    }
}
