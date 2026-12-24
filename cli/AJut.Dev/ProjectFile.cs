namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Xml;

    /// <summary>
    /// A project file (or a .props or .targets), and every place in it that gives an AJut package a version. New versions are
    /// put in place of the old ones and every other byte stays as it was: the line endings, the encoding, the byte order
    /// mark, and however the file was laid out by hand.
    /// </summary>
    public sealed class ProjectFile
    {
        // Loading the xml, changing it and saving it would be less code, but XDocument and XmlDocument both lose something on
        // the way through: the space between attributes, a line break inside a tag, which quotes were used, and an xml
        // declaration's exact text. A one line version bump would then show up in a diff as a rewritten file. So the xml
        // reader is only asked whether the file is sound, and the versions are found by position in the text, which is enough
        // to splice new ones in.
        //
        // In xml that is known to be well formed this one pattern splits all of the markup: "<" can't appear in an attribute's
        // value or in text, and a ">" inside quotes is stepped over with its value. Comments and CDATA come first, so that a
        // reference that was commented out is never taken for a real one.
        private static readonly Regex kMarkup = new Regex(
            @"<!--.*?-->|<!\[CDATA\[.*?\]\]>|<\?.*?\?>|<(?<close>/)?(?<name>[^\s/>]+)(?<attributes>(?:[^""'>]|""[^""]*""|'[^']*')*?)(?<empty>/)?>",
            RegexOptions.Singleline | RegexOptions.CultureInvariant
        );
        private static readonly Regex kAttribute = new Regex(
            @"(?<name>[^\s=]+)\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)')",
            RegexOptions.CultureInvariant
        );

        /// <summary>The items that can carry a version: a project's references, and central package management's two</summary>
        private static readonly string[] kProjectItems = { "PackageReference" };
        private static readonly string[] kCentralItems = { "PackageVersion", "GlobalPackageReference" };

        /// <summary>VersionOverride is how one project steps away from the central version</summary>
        private static readonly string[] kVersionNames = { "Version", "VersionOverride" };
        private static readonly string[] kPackageNames = { "Include", "Update" };
        private const string kAJutPrefix = "AJut.";

        private readonly Encoding m_encoding;
        private readonly string m_text;
        private readonly List<VersionSpot> m_versions = new List<VersionSpot>();
        private readonly HashSet<string> m_withoutVersion = new HashSet<string>();
        private readonly HashSet<string> m_lookalikes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // ===========[ Setup/Construction/Teardown ]===================================
        private ProjectFile (Encoding encoding, string text)
        {
            m_encoding = encoding;
            m_text = text;
        }

        // ===========[ Properties ]===================================
        /// <summary>Every version given to an AJut package, in the order they appear</summary>
        public IReadOnlyList<VersionSpot> Versions => m_versions;

        /// <summary>AJut packages referenced with no version beside them, as under central package management</summary>
        public IReadOnlyCollection<string> PackagesWithoutVersion => m_withoutVersion;

        /// <summary>Packages named like AJut's that aren't in its list</summary>
        public IReadOnlyCollection<string> Lookalikes => m_lookalikes;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Finds the versions in a file's contents</summary>
        /// <exception cref="XmlException">The file mentions AJut and isn't well formed xml</exception>
        public static ProjectFile Read (byte[] contents, AJutPackageVersions packages)
        {
            Encoding encoding = PickEncoding(contents);
            ProjectFile file = new ProjectFile(encoding, encoding.GetString(contents));

            // Most files in a big solution never mention AJut. Those aren't looked at further, so a file that's broken for
            // some reason of its own isn't reported here either.
            if (file.m_text.Contains(kAJutPrefix, StringComparison.OrdinalIgnoreCase))
            {
                ThrowIfNotWellFormed(contents);
                file.FindVersions(packages);
            }

            return file;
        }

        /// <summary>The file's contents with new versions in place, in the encoding it came in</summary>
        public byte[] BuildContentsWith (IEnumerable<VersionChange> changes)
        {
            // Last to first, so that the positions still to come stay right
            StringBuilder text = new StringBuilder(m_text);
            foreach (VersionChange change in changes.OrderByDescending(c => c.Spot.Start))
            {
                text.Remove(change.Spot.Start, change.Spot.Text.Length);
                text.Insert(change.Spot.Start, change.NewText);
            }

            return m_encoding.GetBytes(text.ToString());
        }

        // ===========[ Helper Methods ]===================================
        /// <summary>
        /// An encoding that gives back the same bytes it was given. Only UTF-16 needs decoding for real. Everything else a
        /// project file is saved in (UTF-8 with or without its mark, or a Windows code page) spells markup, package names and
        /// versions in plain ASCII, so it is read as Latin-1, which maps each byte to one character and back again.
        /// </summary>
        /// <remarks>
        /// Text outside ASCII is therefore not readable in <see cref="m_text"/>, only safe. Nothing prints it.
        /// </remarks>
        private static Encoding PickEncoding (byte[] contents)
        {
            foreach (Encoding utf16 in new[] { Encoding.Unicode, Encoding.BigEndianUnicode })
            {
                if (contents.AsSpan().StartsWith(utf16.Preamble))
                {
                    return utf16;
                }
            }

            return Encoding.Latin1;
        }

        private static void ThrowIfNotWellFormed (byte[] contents)
        {
            using XmlReader reader = XmlReader.Create(new MemoryStream(contents));
            while (reader.Read())
            {
            }
        }

        private void FindVersions (AJutPackageVersions packages)
        {
            int depth = 0;
            OpenItem item = null;
            OpenVersion version = null;

            for (Match markup = kMarkup.Match(m_text); markup.Success; markup = markup.NextMatch())
            {
                string name = markup.Groups["name"].Value;

                // 1. Comments, CDATA and processing instructions change nothing, except inside a version, whose text is then
                //    in pieces
                if (name.Length == 0)
                {
                    version?.MarkAsInPieces();
                    continue;
                }

                // 2. An element ending
                if (markup.Groups["close"].Success)
                {
                    --depth;
                    if (version?.Depth == depth)
                    {
                        this.AddVersion(item, version.Start, m_text.Substring(version.Start, markup.Index - version.Start), version.IsInPieces);
                        version = null;
                    }
                    else if (item?.Depth == depth)
                    {
                        this.CloseItem(item);
                        item = null;
                    }

                    continue;
                }

                // 3. An element starting: an item, a version inside one, or anything else
                bool isEmpty = markup.Groups["empty"].Success;
                if (item == null)
                {
                    item = this.TryOpenItem(name, markup.Groups["attributes"], depth, packages);
                    if (item != null && isEmpty)
                    {
                        this.CloseItem(item);
                        item = null;
                    }
                }
                else if (version != null)
                {
                    version.MarkAsInPieces();
                }
                else if (!isEmpty && depth == item.Depth + 1 && IsOneOf(name, kVersionNames))
                {
                    version = new OpenVersion(depth, markup.Index + markup.Length);
                }

                if (!isEmpty)
                {
                    ++depth;
                }
            }
        }

        /// <summary>Starts an item, when it is one that names an AJut package</summary>
        private OpenItem TryOpenItem (string elementName, Group attributes, int depth, AJutPackageVersions packages)
        {
            bool isCentral = IsOneOf(elementName, kCentralItems);
            if (!isCentral && !IsOneOf(elementName, kProjectItems))
            {
                return null;
            }

            // 1. Which packages it names. MSBuild takes several in one item, separated by semicolons.
            List<string> names = new List<string>();
            bool namesOthers = false;
            foreach (Match attribute in AttributesIn(attributes).Where(a => IsOneOf(a.Groups["name"].Value, kPackageNames)))
            {
                foreach (string id in attribute.Groups["value"].Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    string packageName = packages.FindName(id);
                    if (packageName != null)
                    {
                        names.Add(packageName);
                        continue;
                    }

                    namesOthers = true;
                    if (id.StartsWith(kAJutPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        m_lookalikes.Add(id);
                    }
                }
            }

            if (names.Count == 0)
            {
                return null;
            }

            // 2. The versions beside them
            OpenItem item = new OpenItem(depth, names, namesOthers, isCentral);
            foreach (Match attribute in AttributesIn(attributes).Where(a => IsOneOf(a.Groups["name"].Value, kVersionNames)))
            {
                this.AddVersion(item, attribute.Groups["value"].Index, attribute.Groups["value"].Value, isInPieces: false);
            }

            return item;
        }

        private void AddVersion (OpenItem item, int start, string text, bool isInPieces)
        {
            // An element's text often has a line of its own, and the space around it stays
            string trimmed = text.Trim();
            if (trimmed.Length == 0)
            {
                return;
            }

            start += text.IndexOf(trimmed, StringComparison.Ordinal);
            item.HasVersion = true;
            m_versions.Add(new VersionSpot(
                item.Packages,
                item.NamesOthers,
                item.IsCentral,
                start,
                trimmed,
                this.LineAt(start),
                isInPieces
            ));
        }

        private void CloseItem (OpenItem item)
        {
            if (!item.HasVersion)
            {
                m_withoutVersion.UnionWith(item.Packages);
            }
        }

        private int LineAt (int position) => 1 + m_text.AsSpan(0, position).Count('\n');

        private IEnumerable<Match> AttributesIn (Group attributes)
        {
            for (Match match = kAttribute.Match(m_text, attributes.Index, attributes.Length); match.Success; match = match.NextMatch())
            {
                yield return match;
            }
        }

        /// <summary>MSBuild ignores case in the names of items and of their metadata</summary>
        private static bool IsOneOf (string name, string[] names) => names.Contains(name, StringComparer.OrdinalIgnoreCase);

        // ===========[ Subclasses/structs ]===================================
        private sealed class OpenItem
        {
            public OpenItem (int depth, IReadOnlyList<string> packages, bool namesOthers, bool isCentral)
            {
                this.Depth = depth;
                this.Packages = packages;
                this.NamesOthers = namesOthers;
                this.IsCentral = isCentral;
            }

            public int Depth { get; }
            public IReadOnlyList<string> Packages { get; }
            public bool NamesOthers { get; }
            public bool IsCentral { get; }
            public bool HasVersion { get; set; }
        }

        private sealed class OpenVersion
        {
            public OpenVersion (int depth, int start)
            {
                this.Depth = depth;
                this.Start = start;
            }

            public int Depth { get; }
            public int Start { get; }
            public bool IsInPieces { get; private set; }

            public void MarkAsInPieces () => this.IsInPieces = true;
        }
    }
}
