namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using AJut.OS.Run;

    /// <summary>
    /// A clone of the AJut repository, read through git. Every git command here only reads.
    /// </summary>
    public sealed class AJutCheckout
    {
        /// <summary>Where the versions are kept, as git writes the path</summary>
        public const string kPropsPath = "libs/Directory.Build.props";

        /// <summary>
        /// Packages are only ever published from main as it is on GitHub, so that is what gets read, whatever is checked out
        /// and whatever has been edited. It's as fresh as the last fetch: fetching would be a change to the clone.
        /// </summary>
        private const string kPublishedBranch = "origin/main";
        private const string kCommitFormat = "--format=%H%n%cs%n%s";

        private readonly ProcConfiguration m_git;

        private AJutCheckout (string folder)
        {
            this.Folder = folder;

            // git reports progress and warnings as error output, so only its exit code says whether it worked
            m_git = new ProcConfiguration("git") { WorkingDir = folder, FailIfAnyErrors = false };
        }

        public string Folder { get; }

        /// <summary>The checkout a folder is in, or null when it isn't in one</summary>
        public static AJutCheckout FindAround (string folder)
        {
            for (DirectoryInfo current = new DirectoryInfo(folder); current != null; current = current.Parent)
            {
                string propsPath = Path.Combine(current.FullName, "libs", "Directory.Build.props");
                if (File.Exists(propsPath) && File.ReadAllText(propsPath).Contains("<AJutVersionMajorMinor>"))
                {
                    return new AJutCheckout(current.FullName);
                }
            }

            return null;
        }

        /// <summary>
        /// The checkout a command works on: the folder that was given, or the one it runs in, or the answer to a question
        /// when there's somebody to ask
        /// </summary>
        public static AJutCheckout FindFor (string givenFolder, string currentFolder, Terminal terminal)
        {
            if (givenFolder != null)
            {
                return FindAround(Path.GetFullPath(givenFolder, currentFolder))
                    ?? throw new AJutDevException(eExitCode.BadUsage, $"{givenFolder} isn't in a clone of the AJut repository.");
            }

            AJutCheckout checkout = FindAround(currentFolder);
            while (checkout == null && terminal.CanAsk)
            {
                string answer = terminal.Ask("Which folder is your clone of the AJut repository in? (Enter to stop)");
                if (answer.Length == 0)
                {
                    break;
                }

                checkout = FindAround(Path.GetFullPath(answer.Trim('"'), currentFolder));
                if (checkout == null)
                {
                    terminal.Say($"{answer} isn't in one.");
                }
            }

            return checkout
                ?? throw new AJutDevException(eExitCode.BadUsage, "This has to run in a clone of the AJut repository, or be given one: --repo <folder>.");
        }

        /// <summary>The newest commit on main</summary>
        public Commit ReadMain () => this.ReadCommit($"log -1 {kCommitFormat} {kPublishedBranch}");

        /// <summary>
        /// The publish commit: the newest one on main that changed a version. The tags go on it even when main has moved on,
        /// since it's the commit the packages were made from.
        /// </summary>
        public Commit ReadPublishCommit ()
        {
            return this.ReadCommit($"log -1 {kCommitFormat} \"-G<AJutVersionPatch |<AJutVersionMajorMinor>\" {kPublishedBranch} -- {kPropsPath}");
        }

        public AJutPackageVersions ReadVersionsAt (Commit commit) => AJutPackageVersions.Parse(this.RunGit($"show {commit.Id}:{kPropsPath}"));

        /// <summary>Every tag this clone knows of</summary>
        public HashSet<string> ReadTags () => LinesIn(this.RunGit("tag --list")).ToHashSet();

        private Commit ReadCommit (string arguments)
        {
            string[] lines = LinesIn(this.RunGit(arguments));
            if (lines.Length < 3)
            {
                throw new AJutDevException(eExitCode.Failed, $"Couldn't find the commit to publish on {kPublishedBranch} in {this.Folder}.");
            }

            return new Commit(lines[0], lines[1], lines[2]);
        }

        private static string[] LinesIn (string text) => text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        private string RunGit (string arguments)
        {
            ProcRunner runner = m_git.BuildRunner();
            StandardOutput output = new StandardOutput();
            runner.OutputReceived += output.OnOutputReceived;
            ProcRunResults results;
            try
            {
                results = runner.Run($"--no-pager {arguments}");
            }
            finally
            {
                runner.OutputReceived -= output.OnOutputReceived;
            }

            if (!results.Success)
            {
                string why = results.ExceptionEncountered?.Message ?? results.ErrorText?.Trim();
                throw new AJutDevException(eExitCode.Failed, $"git {arguments} didn't work in {this.Folder}: {why}");
            }

            return output.Text;
        }

        /// <summary>
        /// Gathers what a process writes to its standard output. <see cref="ProcRunResults.OutputText"/> has the error output
        /// mixed in with it, and a warning from git would be read as part of the answer.
        /// </summary>
        private sealed class StandardOutput
        {
            private readonly StringBuilder m_text = new StringBuilder();

            public string Text => m_text.ToString();

            public void OnOutputReceived (object sender, ProcessOutputReceivedEventArgs e)
            {
                if (e.OutputType == eProcOutputType.Output)
                {
                    m_text.Append(e.OutputText).Append('\n');
                }
            }
        }
    }

    public sealed record Commit (string Id, string Date, string Subject)
    {
        private const int kShortLength = 8;

        public override string ToString () => $"{this.Id[..Math.Min(kShortLength, this.Id.Length)]} ({this.Date}) {this.Subject}";
    }
}
