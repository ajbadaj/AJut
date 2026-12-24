namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>One place in a project file that gives AJut packages a version</summary>
    /// <param name="Packages">The AJut packages it's for, nearly always one</param>
    /// <param name="NamesOthers">Whether the same item names packages that aren't AJut's too</param>
    /// <param name="IsCentral">Whether it's a central version, which projects anywhere below the file take</param>
    /// <param name="Start">Where the version starts in the file's text</param>
    /// <param name="Text">The version as it's written, which can be a range or a property</param>
    /// <param name="Line">The line it's on, counting from 1</param>
    /// <param name="IsInPieces">Whether there's markup, such as a comment, in the middle of it</param>
    public sealed record VersionSpot (IReadOnlyList<string> Packages, bool NamesOthers, bool IsCentral, int Start, string Text, int Line, bool IsInPieces)
    {
        private static readonly Regex kExactPin = new Regex(@"^\[([^,\[\]()]+)\]\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// Why this one has to be set by hand, or null when it doesn't. A version that comes from a property is set where the
        /// property is, which may be anywhere and may be used for more than AJut, so writing over it here would break the tie.
        /// </summary>
        public string ReasonToLeaveAlone
        {
            get
            {
                if (this.NamesOthers)
                {
                    return "the same item names packages that aren't AJut's";
                }

                if (this.IsInPieces || this.Text.Contains('&'))
                {
                    return "the version isn't written as plain text";
                }

                if (this.Text.Contains("$(") || this.Text.Contains("@(") || this.Text.Contains("%("))
                {
                    return $"the version comes from {this.Text}";
                }

                return null;
            }
        }

        /// <summary>
        /// How a version is written here: in brackets where the old one was pinned that way ([2.4.0] is exactly 2.4.0), and
        /// plain anywhere else, a range or a floating version included.
        /// </summary>
        public string TextFor (PackageVersion version) => kExactPin.IsMatch(this.Text) ? $"[{version}]" : version.ToString();

        public bool IsAlready (PackageVersion version)
        {
            Match pin = kExactPin.Match(this.Text);
            return PackageVersion.TryParse(pin.Success ? pin.Groups[1].Value.Trim() : this.Text, out PackageVersion current)
                && current == version;
        }
    }

    /// <summary>A version to write in place of the one that's there</summary>
    public sealed record VersionChange (VersionSpot Spot, string NewText);
}
