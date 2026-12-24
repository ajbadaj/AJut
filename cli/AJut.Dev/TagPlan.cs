namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The tags a publish leaves behind: one for each package at its version, and one for the whole set when every package is
    /// at major.minor.0
    /// </summary>
    public sealed class TagPlan
    {
        private TagPlan (IReadOnlyList<Tag> toMake, IReadOnlyList<Tag> alreadyMade, IReadOnlyList<Tag> waiting)
        {
            this.ToMake = toMake;
            this.AlreadyMade = alreadyMade;
            this.Waiting = waiting;
        }

        public IReadOnlyList<Tag> ToMake { get; }

        public IReadOnlyList<Tag> AlreadyMade { get; }

        /// <summary>
        /// Tags for something nuget.org doesn't have yet. They're made last, so that a publish that stops partway never
        /// leaves a tag for a version nobody can get.
        /// </summary>
        public IReadOnlyList<Tag> Waiting { get; }

        /// <param name="wholeSetVersion">The version of a whole set release, or null when this isn't one</param>
        public static TagPlan Build (IReadOnlyList<PackageOnNuGet> packages, PackageVersion wholeSetVersion, IReadOnlySet<string> existingTags)
        {
            List<Tag> toMake = new List<Tag>();
            List<Tag> alreadyMade = new List<Tag>();
            List<Tag> waiting = new List<Tag>();
            foreach (PackageOnNuGet package in packages)
            {
                _Place(new Tag($"{package.Name}/v{package.Version}", $"{package.Name} {package.Version}"), package.IsPublished);
            }

            if (wholeSetVersion != null)
            {
                _Place(new Tag($"v{wholeSetVersion}", $"AJut {wholeSetVersion}"), packages.All(p => p.IsPublished));
            }

            return new TagPlan(toMake, alreadyMade, waiting);

            void _Place (Tag tag, bool isPublished)
            {
                if (existingTags.Contains(tag.Name))
                {
                    alreadyMade.Add(tag);
                }
                else
                {
                    (isPublished ? toMake : waiting).Add(tag);
                }
            }
        }
    }

    public sealed record Tag (string Name, string Message);
}
