namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using System.Xml;

    /// <summary>
    /// Sets the version of every AJut package referenced in a folder and below it. This is for a project that uses AJut, so
    /// it depends on nothing in an AJut checkout.
    /// </summary>
    public sealed class ApplyAJutVersionCommand : DevCommand
    {
        private const string kShowOnly = "--show-only";

        private readonly string m_folder;
        private readonly AJutPackageVersions m_packages;
        private readonly NuGetIndex m_nuget;

        // ===========[ Setup/Construction/Teardown ]===================================
        public ApplyAJutVersionCommand (Terminal terminal, string folder, AJutPackageVersions packages, NuGetIndex nuget) : base(terminal)
        {
            m_folder = folder;
            m_packages = packages;
            m_nuget = nuget;
        }

        // ===========[ Properties ]===================================
        public override string Name => "apply-ajut-version";

        public override string Summary => "Set every AJut package reference in this folder and below to one version";

        public override string Help => $"""
            ajut.dev apply-ajut-version [<version>] [{kShowOnly}]

            Sets the version of every AJut package referenced in the folder you run it in and every folder below it. It covers
            PackageReference in project files, .props and .targets, and central versions in Directory.Packages.props. Only the
            versions change: every other line, the line endings and the encoding stay as they were. bin, obj and .git are
            skipped.

              <version>      The AJut version to set, such as 2.4.1. Left out, each package gets its latest on nuget.org.
                             A patch doesn't always move every package. One that has no 2.4.1 gets its newest 2.4 before it.
              {kShowOnly}    Show what would change, and write nothing.

            Left for you to set, and listed: a version that comes from a property, such as $(AJutVersion).

            Exit codes: 0 done, or already at that version. 1 something failed. 2 the command line is wrong. 3 no AJut package
            references here. 4 nuget.org couldn't be read, or doesn't have that version. 5 some were left for you to set.
            """;

        // ===========[ Public Interface Methods ]===================================
        public override IReadOnlyList<string> AskForParameters ()
        {
            string version = this.Terminal.Ask("Which version? (Enter for the latest)");
            return version.Length == 0 ? [] : [version];
        }

        public override async Task<eExitCode> RunAsync (IReadOnlyList<string> arguments)
        {
            CommandArguments parsed = CommandArguments.Parse(arguments, flags: [kShowOnly], options: [], maxValues: 1);
            string askedText = parsed.ValueOrNull(0);
            PackageVersion asked = null;
            if (askedText != null && !PackageVersion.TryParse(askedText, out asked))
            {
                throw new AJutDevException(eExitCode.BadUsage, $"'{askedText}' isn't a whole version. Give all of its numbers, such as 2.4.1.");
            }

            return await this.ApplyAsync(asked, parsed.Has(kShowOnly));
        }

        // ===========[ Helper Methods ]===================================
        private async Task<eExitCode> ApplyAsync (PackageVersion asked, bool showOnly)
        {
            // 1. Find every version, before anything is decided or written
            bool anyFailed = false;
            List<FoundFile> files = this.FindFiles(ref anyFailed);
            this.SayLookalikes(files);

            List<VersionSpot> spots = files.SelectMany(f => f.Contents.Versions).ToList();
            List<string> versionsElsewhere = FindPackagesVersionedElsewhere(files);
            if (spots.Count == 0 && versionsElsewhere.Count == 0)
            {
                this.Terminal.Say($"No AJut package references in {m_folder} or below it. Nothing was changed.");
                return anyFailed ? eExitCode.Failed : eExitCode.NothingFound;
            }

            // 2. Decide what each package goes to. Nothing has been written yet, so a version nuget.org doesn't have stops
            //    this with every file as it was.
            List<string> used = spots.Where(s => s.ReasonToLeaveAlone == null).SelectMany(s => s.Packages).Distinct().ToList();
            Dictionary<string, PackageVersion> versions = await this.PickVersionsAsync(used, asked);

            // 3. Make the changes, a file at a time
            int changed = 0;
            int filesChanged = 0;
            int already = 0;
            int left = 0;
            foreach (FoundFile file in files.Where(f => f.Contents.Versions.Count > 0))
            {
                List<VersionChange> changes = new List<VersionChange>();
                List<string> lines = new List<string>();
                foreach (VersionSpot spot in file.Contents.Versions)
                {
                    string packages = String.Join(", ", spot.Packages);
                    string reason = spot.ReasonToLeaveAlone;
                    List<PackageVersion> targets = reason == null ? spot.Packages.Select(p => versions[p]).Distinct().ToList() : [];
                    if (targets.Count > 1)
                    {
                        reason = $"they share one version here and go to different ones: {String.Join(", ", spot.Packages.Select(p => $"{p} {versions[p]}"))}";
                    }

                    if (reason != null)
                    {
                        ++left;
                        lines.Add($"  line {spot.Line}: {packages} left for you to set, since {reason}");
                    }
                    else if (spot.IsAlready(targets[0]))
                    {
                        ++already;
                    }
                    else
                    {
                        VersionChange change = new VersionChange(spot, spot.TextFor(targets[0]));
                        changes.Add(change);
                        lines.Add($"  line {spot.Line}: {packages} {spot.Text} -> {change.NewText}");
                    }
                }

                if (changes.Count > 0 && !showOnly && !this.TryWrite(file, changes))
                {
                    anyFailed = true;
                    continue;
                }

                if (lines.Count > 0)
                {
                    this.Terminal.Say(file.RelativePath);
                    lines.ForEach(this.Terminal.Say);
                    this.Terminal.Say();
                }

                changed += changes.Count;
                filesChanged += changes.Count > 0 ? 1 : 0;
            }

            // 4. Sum it up
            foreach (string package in versionsElsewhere)
            {
                this.Terminal.Say($"{package} is referenced here with no version. It comes from a file above this folder, most likely a Directory.Packages.props: run this from the folder that one is in.");
            }

            this.Terminal.Say($"{(showOnly ? "Would change" : "Changed")} {Count(changed, "version")} in {Count(filesChanged, "file")}. Already right: {already}. Left for you: {left + versionsElsewhere.Count}.");
            if (showOnly)
            {
                this.Terminal.Say("This only shows the changes. Nothing was written.");
            }

            if (anyFailed)
            {
                return eExitCode.Failed;
            }

            return left + versionsElsewhere.Count > 0 ? eExitCode.LeftForAPerson : eExitCode.Success;
        }

        private List<FoundFile> FindFiles (ref bool anyFailed)
        {
            List<string> failures = new List<string>();
            List<FoundFile> files = new List<FoundFile>();
            foreach (string path in ProjectFileFinder.FindIn(m_folder, (folder, exc) => failures.Add($"Couldn't look in {folder}: {exc.Message}")))
            {
                string relativePath = Path.GetRelativePath(m_folder, path);
                try
                {
                    files.Add(new FoundFile(path, relativePath, ProjectFile.Read(File.ReadAllBytes(path), m_packages)));
                }
                catch (Exception exc) when (exc is IOException or UnauthorizedAccessException or XmlException)
                {
                    failures.Add($"Couldn't read {relativePath}, so it was left as it is: {exc.Message}");
                }
            }

            failures.ForEach(this.Terminal.SayError);
            anyFailed |= failures.Count > 0;
            return files;
        }

        private void SayLookalikes (List<FoundFile> files)
        {
            foreach (string name in files.SelectMany(f => f.Contents.Lookalikes).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                this.Terminal.Say($"Left alone: {name}, which isn't in the list of AJut's packages this ajut.dev was built with.");
            }
        }

        /// <summary>
        /// Packages a project references with no version, when nothing that was found gives them one. A version in a .props or
        /// .targets counts for every project, since which projects import it isn't worked out here.
        /// </summary>
        private static List<string> FindPackagesVersionedElsewhere (List<FoundFile> files)
        {
            HashSet<string> shared = files
                .SelectMany(f => f.Contents.Versions.Where(v => v.IsCentral || !f.IsProject))
                .SelectMany(v => v.Packages)
                .ToHashSet();

            return files
                .SelectMany(f => f.Contents.PackagesWithoutVersion.Except(f.Contents.Versions.SelectMany(v => v.Packages)))
                .Where(p => !shared.Contains(p))
                .Distinct()
                .ToList();
        }

        private async Task<Dictionary<string, PackageVersion>> PickVersionsAsync (List<string> used, PackageVersion asked)
        {
            Dictionary<string, PackageVersion> picked = new Dictionary<string, PackageVersion>();
            if (used.Count == 0)
            {
                return picked;
            }

            if (asked == null)
            {
                foreach (string package in used)
                {
                    picked[package] = await m_nuget.GetLatestVersionAsync(package)
                        ?? throw new AJutDevException(eExitCode.VersionNotAvailable, $"nuget.org has no version of {package}. Nothing was changed.");
                }

                return picked;
            }

            // The version has to be a real one, though not of every package used here. Only when none of those has it are the
            // rest of AJut's packages asked about.
            Dictionary<string, IReadOnlyList<PackageVersion>> published = new Dictionary<string, IReadOnlyList<PackageVersion>>();
            bool isReal = false;
            foreach (string package in used.Concat(m_packages.Packages.Select(p => p.Name).Except(used)))
            {
                if (isReal && !used.Contains(package))
                {
                    break;
                }

                published[package] = await m_nuget.GetPublishedVersionsAsync(package);
                isReal |= published[package].Contains(asked);
            }

            if (!isReal)
            {
                throw new AJutDevException(eExitCode.VersionNotAvailable, $"No AJut package has a version {asked} on nuget.org. Nothing was changed.");
            }

            foreach (string package in used)
            {
                picked[package] = AJutVersionPicker.PickFor(asked, published[package])
                    ?? throw new AJutDevException(eExitCode.VersionNotAvailable, $"{package} has no version {asked} on nuget.org, and none that goes with it. Nothing was changed.");
                if (picked[package] != asked)
                {
                    this.Terminal.Say($"{package} has no {asked}. {picked[package]} is the one that goes with it.");
                }
            }

            return picked;
        }

        private bool TryWrite (FoundFile file, List<VersionChange> changes)
        {
            try
            {
                File.WriteAllBytes(file.Path, file.Contents.BuildContentsWith(changes));
                return true;
            }
            catch (Exception exc) when (exc is IOException or UnauthorizedAccessException)
            {
                this.Terminal.SayError($"Couldn't write {file.RelativePath}: {exc.Message}");
                return false;
            }
        }

        private static string Count (int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";

        // ===========[ Subclasses/structs ]===================================
        private sealed record FoundFile (string Path, string RelativePath, ProjectFile Contents)
        {
            public bool IsProject => this.Path.EndsWith("proj", StringComparison.OrdinalIgnoreCase);
        }
    }
}
