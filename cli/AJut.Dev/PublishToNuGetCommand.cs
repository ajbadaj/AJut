namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// Shows what publishing AJut to nuget.org would do. It has no way to do it yet.
    /// </summary>
    public sealed class PublishToNuGetCommand : DevCommand
    {
        private const string kRepo = "--repo";
        private const string kGitHubRepository = "ajbadaj/AJut";
        private const string kWorkflow = "PublishToNuGet.yml";

        private readonly string m_folder;
        private readonly NuGetIndex m_nuget;

        public PublishToNuGetCommand (Terminal terminal, string folder, NuGetIndex nuget) : base(terminal)
        {
            m_folder = folder;
            m_nuget = nuget;
        }

        public override string Name => "publish-to-nuget";

        public override string Summary => "Show what publishing AJut to nuget.org would do (it can't publish yet)";

        public override string Help => $"""
            ajut.dev publish-to-nuget [{kRepo} <folder>]

            Shows which AJut packages a publish would put on nuget.org, at which versions, and the gh commands that start the
            {kWorkflow} workflow on GitHub and follow it. That is all it does: it starts nothing, and this ajut.dev has no
            way to.

              {kRepo} <folder>    A clone of the AJut repository. Left out, it's the one you run this in.

            The versions are read from main on GitHub, as the clone last fetched it, since that is what gets published.

            Exit codes: 0 shown. 1 something failed. 2 the command line is wrong. 4 nuget.org couldn't be read.
            """;

        public override async Task<eExitCode> RunAsync (IReadOnlyList<string> arguments)
        {
            CommandArguments parsed = CommandArguments.Parse(arguments, flags: [], options: [kRepo], maxValues: 0);
            AJutCheckout checkout = AJutCheckout.FindFor(parsed.OptionOrNull(kRepo), m_folder, this.Terminal);
            Commit main = checkout.ReadMain();
            IReadOnlyList<PackageOnNuGet> packages = await PackageOnNuGet.CheckAsync(checkout.ReadVersionsAt(main), m_nuget);

            // 1. The packages
            this.Terminal.Say("This only shows what a publish would do. Nothing is started.");
            this.Terminal.Say();
            this.Terminal.Say($"main, when {checkout.Folder} last fetched it: {main}");
            this.Terminal.Say();
            foreach (PackageOnNuGet package in packages)
            {
                this.Terminal.Say($"  {package.Name} {package.Version}: {(package.IsPublished ? "already on nuget.org" : "would be published")}");
            }

            // 2. The commands
            this.Terminal.Say();
            if (packages.All(p => p.IsPublished))
            {
                this.Terminal.Say("There's nothing to publish until the versions are bumped. These are the commands for when they are.");
                this.Terminal.Say();
            }

            this.Terminal.Say("To try it first, which packs everything and pushes nothing:");
            this.Terminal.Say($"  {BuildStartCommand(isDryRun: true)}");
            this.Terminal.Say("To publish:");
            this.Terminal.Say($"  {BuildStartCommand(isDryRun: false)}");
            this.Terminal.Say("To follow either one, with the run's id from gh run list:");
            this.Terminal.Say($"  gh run list --repo {kGitHubRepository} --workflow {kWorkflow} --limit 1");
            this.Terminal.Say($"  gh run watch <id> --repo {kGitHubRepository} --exit-status");
            return eExitCode.Success;
        }

        private static string BuildStartCommand (bool isDryRun)
        {
            return $"gh workflow run {kWorkflow} --repo {kGitHubRepository} --ref main -f dryRun={(isDryRun ? "true" : "false")}";
        }
    }
}
