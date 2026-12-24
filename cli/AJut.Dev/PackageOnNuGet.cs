namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>An AJut package at the version a checkout gives it, and whether nuget.org has that version</summary>
    public sealed record PackageOnNuGet (string Name, PackageVersion Version, bool IsPublished)
    {
        public static async Task<IReadOnlyList<PackageOnNuGet>> CheckAsync (AJutPackageVersions versions, NuGetIndex nuget)
        {
            List<PackageOnNuGet> packages = new List<PackageOnNuGet>();
            foreach (AJutPackage package in versions.Packages)
            {
                IReadOnlyList<PackageVersion> published = await nuget.GetPublishedVersionsAsync(package.Name);
                packages.Add(new PackageOnNuGet(package.Name, package.Version, published.Contains(package.Version)));
            }

            return packages;
        }
    }
}
