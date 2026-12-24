namespace AJut.Dev
{
    using System;
    using System.Globalization;
    using System.Text.RegularExpressions;

    /// <summary>
    /// A package's version. AJut's have three parts since 2.0, and had four before it, which nuget.org still lists.
    /// </summary>
    public sealed record PackageVersion (int Major, int Minor, int Patch, int Revision = 0, string Prerelease = "") : IComparable<PackageVersion>
    {
        private static readonly Regex kPattern = new Regex(
            @"^(\d{1,9})\.(\d{1,9})\.(\d{1,9})(?:\.(\d{1,9}))?(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?\z",
            RegexOptions.CultureInvariant
        );

        public bool IsPrerelease => this.Prerelease.Length > 0;

        /// <summary>Reads a whole version. "2.4" is not one: it could mean 2.4.0 or the newest 2.4.</summary>
        public static bool TryParse (string text, out PackageVersion version)
        {
            Match match = kPattern.Match(text ?? String.Empty);
            if (!match.Success)
            {
                version = null;
                return false;
            }

            // nuget.org's index lists versions in lower case, and NuGet compares them without regard to case
            version = new PackageVersion(
                _Number(match.Groups[1]),
                _Number(match.Groups[2]),
                _Number(match.Groups[3]),
                match.Groups[4].Success ? _Number(match.Groups[4]) : 0,
                match.Groups[5].Value.ToLowerInvariant()
            );
            return true;

            int _Number (Group group) => Int32.Parse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        public bool SharesMajorMinorWith (PackageVersion other) => this.Major == other.Major && this.Minor == other.Minor;

        /// <summary>
        /// Prereleases sort before their release, and among themselves by plain text. That isn't SemVer's full ordering, which
        /// nothing here needs: a prerelease is only ever asked for by its exact name.
        /// </summary>
        public int CompareTo (PackageVersion other)
        {
            if (other is null)
            {
                return 1;
            }

            int[] mine = { this.Major, this.Minor, this.Patch, this.Revision };
            int[] theirs = { other.Major, other.Minor, other.Patch, other.Revision };
            for (int index = 0; index < mine.Length; ++index)
            {
                if (mine[index] != theirs[index])
                {
                    return mine[index].CompareTo(theirs[index]);
                }
            }

            if (this.IsPrerelease != other.IsPrerelease)
            {
                return this.IsPrerelease ? -1 : 1;
            }

            return String.CompareOrdinal(this.Prerelease, other.Prerelease);
        }

        public override string ToString ()
        {
            string numbers = $"{this.Major}.{this.Minor}.{this.Patch}";
            if (this.Revision != 0)
            {
                numbers += $".{this.Revision}";
            }

            return this.IsPrerelease ? $"{numbers}-{this.Prerelease}" : numbers;
        }
    }
}
