namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// Shows the git tags to make after a publish. It has no way to make them yet.
    /// </summary>
    public sealed class TagCommand : DevCommand
    {
        private const string kRepo = "--repo";

        private readonly string m_folder;
        private readonly NuGetIndex m_nuget;

        public TagCommand (Terminal terminal, string folder, NuGetIndex nuget) : base(terminal)
        {
            m_folder = folder;
            m_nuget = nuget;
        }

        public override string Name => "tag";

        public override string Summary => "Show the git tags to make after a publish (it can't make them yet)";

        public override string Help => $"""
            ajut.dev tag [{kRepo} <folder>]

            Shows the git tags that mark a publish, once nuget.org has the packages: <package>/v<version> for each one, and
            v<major>.<minor>.0 for a release of the whole set. They go on the publish commit, the newest one on main that
            changed a version. That is all it does: it makes and pushes no tag, and this ajut.dev has no way to.

              {kRepo} <folder>    A clone of the AJut repository. Left out, it's the one you run this in.

            main and the tags are read as the clone last fetched them.

            Exit codes: 0 shown. 1 something failed. 2 the command line is wrong. 4 nuget.org couldn't be read.
            """;

        public override async Task<eExitCode> RunAsync (IReadOnlyList<string> arguments)
        {
            CommandArguments parsed = CommandArguments.Parse(arguments, flags: [], options: [kRepo], maxValues: 0);
            AJutCheckout checkout = AJutCheckout.FindFor(parsed.OptionOrNull(kRepo), m_folder, this.Terminal);
            Commit commit = checkout.ReadPublishCommit();
            AJutPackageVersions versions = checkout.ReadVersionsAt(commit);
            IReadOnlyList<PackageOnNuGet> packages = await PackageOnNuGet.CheckAsync(versions, m_nuget);
            TagPlan plan = TagPlan.Build(packages, versions.WholeSetVersion, checkout.ReadTags());

            this.Terminal.Say("This only shows the tags. None is made or pushed.");
            this.Terminal.Say();
            this.Terminal.Say($"The publish commit: {commit}");
            this.SayTags("Already made:", plan.AlreadyMade);
            this.SayTags("Not yet, since nuget.org doesn't have what they're for:", plan.Waiting);
            this.SayTags("Would be made:", plan.ToMake);

            this.Terminal.Say();
            if (plan.ToMake.Count == 0)
            {
                this.Terminal.Say(plan.Waiting.Count == 0 ? "There's no tag to make." : "There's no tag to make yet.");
                return eExitCode.Success;
            }

            this.Terminal.Say("The commands for that:");
            foreach (Tag tag in plan.ToMake)
            {
                this.Terminal.Say($"  git -C \"{checkout.Folder}\" tag -a {tag.Name} {commit.Id} -m \"{tag.Message}\"");
            }

            this.Terminal.Say($"  git -C \"{checkout.Folder}\" push origin {String.Join(' ', plan.ToMake.Select(t => t.Name))}");
            return eExitCode.Success;
        }

        private void SayTags (string heading, IReadOnlyList<Tag> tags)
        {
            if (tags.Count == 0)
            {
                return;
            }

            this.Terminal.Say();
            this.Terminal.Say(heading);
            foreach (Tag tag in tags)
            {
                this.Terminal.Say($"  {tag.Name}");
            }
        }
    }
}
