namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// A file the theme is written into. Only what it says for the theme's keys is written: the comments, the order, the blank
    /// lines, the line endings and the byte order mark stay the file's own.
    /// </summary>
    public sealed class ThemeTextFile
    {
        // The other way would be to write each file whole. The comments are why not: some explain a key for one stack alone, such as what
        // a constant is for, and the source has no place to keep those. So the file on disk is where they live,
        // and a key that comes or goes is the only thing that moves any line.

        private readonly string m_path;
        private readonly string m_originalText;
        private readonly Encoding m_encoding;
        private readonly string m_newLine;
        private readonly List<string> m_lines;
        private readonly List<string> m_added = new List<string>();
        private readonly List<string> m_changed = new List<string>();
        private readonly List<string> m_removed = new List<string>();
        private readonly HashSet<string> m_leftAComment = new HashSet<string>();

        // ===========[ Setup/Construction/Teardown ]===================================
        private ThemeTextFile (string name, string path, string text, Encoding encoding)
        {
            this.Name = name;
            m_path = path;
            m_originalText = text;
            m_encoding = encoding;
            m_newLine = text.Contains("\r\n") ? "\r\n" : "\n";
            m_lines = text.Split(m_newLine).ToList();
        }

        // ===========[ Properties ]===================================
        /// <summary>The file's path from the top of the checkout</summary>
        public string Name { get; }

        /// <summary>The file as the theme says it should be</summary>
        public string Text => String.Join(m_newLine, m_lines);

        /// <summary>Whether the file on disk already says what the theme does</summary>
        public bool IsInStep => this.Text == m_originalText;

        /// <summary>The keys the theme has and the file didn't</summary>
        public IReadOnlyList<string> Added => m_added;

        /// <summary>The keys the file stated some other way, which can be a matter of typing alone</summary>
        public IReadOnlyList<string> Changed => m_changed;

        /// <summary>The keys the file had and the theme doesn't</summary>
        public IReadOnlyList<string> Removed => m_removed;

        /// <summary>The ones of those that had a comment above them, which is still in the file, above whatever comes next</summary>
        public IReadOnlySet<string> LeftAComment => m_leftAComment;

        // ===========[ Public Interface Methods ]===================================
        public static ThemeTextFile Read (string checkoutFolder, string name)
        {
            string path = Path.Combine(checkoutFolder, name);
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                bool hasByteOrderMark = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
                UTF8Encoding encoding = new UTF8Encoding(hasByteOrderMark, throwOnInvalidBytes: true);
                ThemeTextFile file = new ThemeTextFile(name, path, encoding.GetString(bytes.AsSpan(hasByteOrderMark ? Encoding.UTF8.Preamble.Length : 0)), encoding);
                int mixed = file.m_lines.FindIndex(line => line.Contains('\n'));
                return mixed < 0
                    ? file
                    : throw new AJutDevException(eExitCode.Failed, $"{name}({mixed + 1}): this line ends differently from the rest of the file. Give every line the same ending, and run this again.");
            }
            catch (Exception exc) when (exc is IOException or UnauthorizedAccessException or DecoderFallbackException)
            {
                throw new AJutDevException(eExitCode.Failed, $"{name} couldn't be read: {exc.Message}", exc);
            }
        }

        public void Save ()
        {
            try
            {
                File.WriteAllText(m_path, this.Text, m_encoding);
            }
            catch (Exception exc) when (exc is IOException or UnauthorizedAccessException)
            {
                throw new AJutDevException(eExitCode.Failed, $"{this.Name} couldn't be written: {exc.Message}", exc);
            }
        }

        /// <summary>
        /// Makes the keys stated between two lines the ones in <paramref name="wanted"/>. A key that is there keeps its place and
        /// the comments above it, one that isn't goes in after the key it follows in <paramref name="wanted"/>, and one that
        /// isn't wanted comes out.
        /// </summary>
        /// <param name="isStart">Picks the line above the first key</param>
        /// <param name="isEnd">Picks the line below the last one</param>
        public void Rewrite (Func<string, bool> isStart, Func<string, bool> isEnd, KeyedLineSyntax syntax, IReadOnlyList<KeyedLines> wanted)
        {
            string twice = wanted.GroupBy(lines => lines.Key).FirstOrDefault(group => group.Count() > 1)?.Key;
            if (twice != null)
            {
                throw new AJutDevException(eExitCode.Failed, $"{this.Name} would get {twice} twice.");
            }

            // 1. Find the block, and take it apart
            int start = m_lines.FindIndex(line => isStart(line.Trim())) + 1;
            int end = start == 0 ? -1 : m_lines.FindIndex(start, line => isEnd(line.Trim()));
            if (end < 0)
            {
                throw new AJutDevException(eExitCode.Failed, $"{this.Name} isn't laid out the way ajut.dev knows, so it can't tell where the theme's keys go.");
            }

            List<string> below = new List<string>();
            List<Item> items = this.TakeApart(start, end, syntax, below);

            // 2. Give every key that stays its new lines, and take out the rest
            Dictionary<string, KeyedLines> wantedByKey = wanted.ToDictionary(lines => lines.Key);
            for (int index = 0; index < items.Count; ++index)
            {
                Item item = items[index];
                if (wantedByKey.TryGetValue(item.Key, out KeyedLines lines))
                {
                    if (!item.Lines.SequenceEqual(lines.Lines))
                    {
                        m_changed.Add(item.Key);
                        item.Lines = lines.Lines;
                    }

                    continue;
                }

                // What was above it may be a heading for the keys that follow, so it's passed on to them for a person to look at
                m_removed.Add(item.Key);
                if (item.Above.Any(line => line.Trim().Length > 0))
                {
                    m_leftAComment.Add(item.Key);
                }

                items.RemoveAt(index--);
                PassOn(item.Above, index + 1 < items.Count ? items[index + 1].Above : below);
            }

            // 3. Put in every key that is new
            int previous = -1;
            foreach (KeyedLines lines in wanted)
            {
                int current = items.FindIndex(item => item.Key == lines.Key);
                if (current < 0)
                {
                    current = previous + 1;
                    bool startsAGroup = previous >= 0 && wantedByKey[items[previous].Key].Group != lines.Group;
                    items.Insert(current, new Item(lines.Key, startsAGroup ? [String.Empty] : [], lines.Lines));
                    m_added.Add(lines.Key);
                }

                previous = current;
            }

            // 4. Put the block back
            m_lines.RemoveRange(start, end - start);
            m_lines.InsertRange(start, items.SelectMany(item => item.Above.Concat(item.Lines)).Concat(below));
        }

        // ===========[ Helper Methods ]===================================
        private List<Item> TakeApart (int start, int end, KeyedLineSyntax syntax, List<string> below)
        {
            List<string> block = m_lines.GetRange(start, end - start);
            List<Item> items = new List<Item>();
            List<string> above = new List<string>();
            int index = 0;
            while (index < block.Count)
            {
                int between = syntax.CountBetweenEntries(block, index);
                if (between > 0)
                {
                    above.AddRange(block.GetRange(index, between));
                    index += between;
                    continue;
                }

                // Anything unknown stops the write, since the alternative is to lose it
                KeyedLineSyntax.Entry entry = syntax.ReadEntryOrNull(block, index)
                    ?? throw new AJutDevException(eExitCode.Failed, $"{this.Name}({start + index + 1}): ajut.dev can't read this line, so it won't write over it: {block[index].Trim()}");
                if (items.Any(item => item.Key == entry.Key))
                {
                    throw new AJutDevException(eExitCode.Failed, $"{this.Name}({start + index + 1}): {entry.Key} is there twice.");
                }

                items.Add(new Item(entry.Key, above, block.GetRange(index, entry.LineCount)));
                above = new List<string>();
                index += entry.LineCount;
            }

            below.AddRange(above);
            return items;
        }

        private static void PassOn (List<string> lines, List<string> to)
        {
            bool wouldDoubleABlank = lines.Count > 0 && to.Count > 0 && lines[^1].Trim().Length == 0 && to[0].Trim().Length == 0;
            to.InsertRange(0, wouldDoubleABlank ? lines.SkipLast(1) : lines);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>A key as the file has it: the comments and blank lines above it, and the lines that state it</summary>
        private sealed class Item
        {
            public Item (string key, List<string> above, IReadOnlyList<string> lines)
            {
                this.Key = key;
                this.Above = above;
                this.Lines = lines;
            }

            public string Key { get; }

            public List<string> Above { get; }

            public IReadOnlyList<string> Lines { get; set; }
        }
    }

    /// <summary>The lines that state one key in a file</summary>
    /// <param name="Group">What the key belongs with, for files that leave a blank line between groups. A key of a group new to its place gets one above it.</param>
    public sealed record KeyedLines (string Key, IReadOnlyList<string> Lines, string Group = null);
}
