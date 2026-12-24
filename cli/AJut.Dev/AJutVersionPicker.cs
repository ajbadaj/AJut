namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Decides which version of a package goes with a version of AJut</summary>
    public static class AJutVersionPicker
    {
        /// <summary>
        /// Since 2.0 every AJut package shares its major and minor, and each has its own patch. Before it, two packages with
        /// the same major and minor had nothing to do with each other.
        /// </summary>
        private const int kFirstSharedMajor = 2;

        /// <summary>
        /// The version of one package that belongs with the version asked for, or null when there isn't one.
        /// </summary>
        /// <remarks>
        /// A patch moves only the packages it's for and those built on them, so a release can leave packages behind: 2.4.1
        /// has no AJut.Core, and its AJut.UX is built on AJut.Core 2.4.0. Asking for 2.4.1 therefore gives AJut.Core its
        /// newest 2.4 up to that patch. Writing 2.4.1 for it anyway would name a package that doesn't exist, and the project
        /// would stop restoring.
        /// </remarks>
        public static PackageVersion PickFor (PackageVersion asked, IReadOnlyCollection<PackageVersion> published)
        {
            if (published.Contains(asked))
            {
                return asked;
            }

            if (asked.Major < kFirstSharedMajor || asked.IsPrerelease)
            {
                return null;
            }

            return published
                .Where(v => v.SharesMajorMinorWith(asked) && !v.IsPrerelease && v.CompareTo(asked) < 0)
                .Max();
        }
    }
}
