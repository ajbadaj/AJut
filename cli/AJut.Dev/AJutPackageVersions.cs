namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// AJut's packages and their versions, read from libs/Directory.Build.props, where each package has a patch line of its
    /// own under one shared major and minor. The patterns match the ones in .github/scripts/ajut-packages.ps1, and like that
    /// script this stops at a line in any other shape: one skipped is a package nobody publishes or updates.
    /// </summary>
    public sealed class AJutPackageVersions
    {
        private const string kEmbeddedPropsName = "AJutVersions.props";
        private static readonly Regex kMajorMinor = new Regex(@"<AJutVersionMajorMinor>(\d+\.\d+)</AJutVersionMajorMinor>");
        private static readonly Regex kPatch = new Regex(@"<AJutVersionPatch Condition=""'\$\(AJutVersionedAs\)' == '([\w.]+)'"">(\d+)</AJutVersionPatch>");
        private static readonly Regex kAnyPatch = new Regex(@"<AJutVersionPatch[\s>]");

        private AJutPackageVersions (IReadOnlyList<AJutPackage> packages)
        {
            this.Packages = packages;
        }

        /// <summary>The packages in the order the file lists them, which has each one after those it is built on</summary>
        public IReadOnlyList<AJutPackage> Packages { get; }

        /// <summary>The version of a whole set release (2.4.0), or null when any package has been patched since</summary>
        public PackageVersion WholeSetVersion => this.Packages.All(p => p.Version.Patch == 0) ? this.Packages[0].Version : null;

        /// <summary>
        /// The packages of the AJut this ajut.dev was built from. Only the names are of use outside that checkout.
        /// </summary>
        public static AJutPackageVersions ReadBuiltIn ()
        {
            using Stream stream = typeof(AJutPackageVersions).Assembly.GetManifestResourceStream(kEmbeddedPropsName);
            using StreamReader reader = new StreamReader(stream);
            return Parse(reader.ReadToEnd());
        }

        public static AJutPackageVersions Parse (string propsText)
        {
            MatchCollection majorMinor = kMajorMinor.Matches(propsText);
            if (majorMinor.Count != 1)
            {
                throw new AJutDevException(eExitCode.Failed, $"Expected one <AJutVersionMajorMinor>major.minor</AJutVersionMajorMinor> in {AJutCheckout.kPropsPath}, and found {majorMinor.Count}.");
            }

            MatchCollection patches = kPatch.Matches(propsText);
            if (patches.Count == 0 || patches.Count != kAnyPatch.Count(propsText))
            {
                throw new AJutDevException(eExitCode.Failed, $"The <AJutVersionPatch> lines in {AJutCheckout.kPropsPath} aren't all in the shape expected, so the versions can't be read.");
            }

            List<AJutPackage> packages = new List<AJutPackage>();
            foreach (Match patch in patches)
            {
                if (!PackageVersion.TryParse($"{majorMinor[0].Groups[1].Value}.{patch.Groups[2].Value}", out PackageVersion version))
                {
                    throw new AJutDevException(eExitCode.Failed, $"{patch.Groups[1].Value} has a version in {AJutCheckout.kPropsPath} that can't be read.");
                }

                packages.Add(new AJutPackage(patch.Groups[1].Value, version));
            }

            return new AJutPackageVersions(packages);
        }

        /// <summary>
        /// The package's name as AJut spells it, or null when it isn't one of AJut's. NuGet ignores case in package names.
        /// </summary>
        public string FindName (string packageId)
        {
            return this.Packages.FirstOrDefault(p => p.Name.Equals(packageId, StringComparison.OrdinalIgnoreCase))?.Name;
        }
    }

    public sealed record AJutPackage (string Name, PackageVersion Version);
}
