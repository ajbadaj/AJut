namespace AJut.Dev.UnitTests
{
    using System;
    using System.IO;
    using System.Net;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The commands from end to end, on a folder of files made for each test and a stand-in for nuget.org
    /// </summary>
    [TestClass]
    public class CommandTests
    {
        private string m_folder;
        private FakeNuGet m_nuget;
        private StringWriter m_output;
        private StringWriter m_errors;

        [TestInitialize]
        public void Setup ()
        {
            m_folder = Path.Combine(AppContext.BaseDirectory, "_scratch", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(m_folder);
            m_output = new StringWriter();
            m_errors = new StringWriter();
            m_nuget = new FakeNuGet()
                .Add("AJut.Core", "2.3.0", "2.3.1", "2.4.0")
                .Add("AJut.UX", "2.3.1", "2.4.0", "2.4.1");
        }

        [TestCleanup]
        public void Teardown ()
        {
            foreach (string file in Directory.GetFiles(m_folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(m_folder, recursive: true);
        }

        // ===========[ apply-ajut-version ]===================================
        [TestMethod]
        public async Task Apply_NoVersion_GivesEachPackageItsOwnLatest ()
        {
            string project = this.Write("App/App.csproj", Reference("AJut.Core", "2.3.1") + Reference("AJut.UX", "2.3.1"));

            Assert.AreEqual(eExitCode.Success, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.4.0") + Reference("AJut.UX", "2.4.1")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_NoVersion_PassesOverAnUnlistedReleaseAndAPrerelease ()
        {
            m_nuget.Add("AJut.Core", "2.4.0", "-2.4.1", "2.5.0-beta1");
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            await this.RunAsync("apply-ajut-version");

            Assert.AreEqual(Project(Reference("AJut.Core", "2.4.0")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_NoVersion_LooksThroughEveryPageOfVersions ()
        {
            m_nuget.AddInPages("AJut.Core", ["1.0.0", "2.3.1"], ["2.4.0", "2.10.0"]);
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            await this.RunAsync("apply-ajut-version");

            Assert.AreEqual(Project(Reference("AJut.Core", "2.10.0")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_AVersion_GivesAPackageThePatchLeftBehindTheOneThatGoesWithIt ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1") + Reference("AJut.UX", "2.3.1"));

            Assert.AreEqual(eExitCode.Success, await this.RunAsync("apply-ajut-version", "2.4.1"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.4.0") + Reference("AJut.UX", "2.4.1")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_AVersionOnlyAPackageNotUsedHereHas_IsStillARealOne ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            Assert.AreEqual(eExitCode.Success, await this.RunAsync("apply-ajut-version", "2.4.1"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.4.0")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_AVersionThatDoesNotExist_ChangesNothing ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            Assert.AreEqual(eExitCode.VersionNotAvailable, await this.RunAsync("apply-ajut-version", "2.4.9"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_NuGetDoesNotAnswer_ChangesNothing ()
        {
            m_nuget.Failure = HttpStatusCode.ServiceUnavailable;
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            Assert.AreEqual(eExitCode.VersionNotAvailable, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_ShowOnly_WritesNothing ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));
            DateTime written = File.GetLastWriteTimeUtc(project);

            Assert.AreEqual(eExitCode.Success, await this.RunAsync("apply-ajut-version", "--show-only"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(project));
            Assert.AreEqual(written, File.GetLastWriteTimeUtc(project));
            StringAssert.Contains(m_output.ToString(), "2.3.1 -> 2.4.0");
        }

        [TestMethod]
        [DataRow("bin/Debug/App.csproj")]
        [DataRow("App/obj/App.csproj.nuget.g.props")]
        [DataRow(".git/App.csproj")]
        [DataRow("App/packages.txt")]
        public async Task Apply_OnlyInAPlaceItSkips_FindsNothing (string path)
        {
            string file = this.Write(path, Reference("AJut.Core", "2.3.1"));

            Assert.AreEqual(eExitCode.NothingFound, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(file));
        }

        [TestMethod]
        public async Task Apply_CentralVersions_SetsThemAndLeavesTheProjectsAlone ()
        {
            string central = this.Write("Directory.Packages.props", """<PackageVersion Include="AJut.Core" Version="2.3.1" />""");
            string project = this.Write("App/App.csproj", """<PackageReference Include="AJut.Core" />""");

            Assert.AreEqual(eExitCode.Success, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project("""<PackageVersion Include="AJut.Core" Version="2.4.0" />"""), File.ReadAllText(central));
            Assert.AreEqual(Project("""<PackageReference Include="AJut.Core" />"""), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_BelowTheCentralVersions_SaysTheyAreElsewhere ()
        {
            this.Write("App/App.csproj", """<PackageReference Include="AJut.Core" />""");

            Assert.AreEqual(eExitCode.LeftForAPerson, await this.RunAsync("apply-ajut-version"));
        }

        [TestMethod]
        public async Task Apply_OneVersionFromAProperty_LeavesItAndSetsTheRest ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "$(AJutVersion)") + Reference("AJut.UX", "2.3.1"));

            Assert.AreEqual(eExitCode.LeftForAPerson, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project(Reference("AJut.Core", "$(AJutVersion)") + Reference("AJut.UX", "2.4.1")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_TwoPackagesInOneItemGoingToDifferentVersions_LeavesIt ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core;AJut.UX", "2.3.1"));

            Assert.AreEqual(eExitCode.LeftForAPerson, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project(Reference("AJut.Core;AJut.UX", "2.3.1")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task Apply_AFileThatCantBeWritten_FailsAndStillDoesTheOthers ()
        {
            string locked = this.Write("A/A.csproj", Reference("AJut.Core", "2.3.1"));
            string open = this.Write("B/B.csproj", Reference("AJut.Core", "2.3.1"));
            File.SetAttributes(locked, FileAttributes.ReadOnly);

            Assert.AreEqual(eExitCode.Failed, await this.RunAsync("apply-ajut-version"));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(locked));
            Assert.AreEqual(Project(Reference("AJut.Core", "2.4.0")), File.ReadAllText(open));
        }

        [TestMethod]
        [DataRow("--show-olny")]
        [DataRow("2.4")]
        [DataRow("2.4.0", "2.4.1")]
        public async Task Apply_ACommandLineItDoesNotUnderstand_ChangesNothing (params string[] arguments)
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            Assert.AreEqual(eExitCode.BadUsage, await this.RunAsync(["apply-ajut-version", .. arguments]));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(project));
        }

        // ===========[ Asking, and not asking ]===================================
        [TestMethod]
        [DataRow("publish-to-nuget")]
        [DataRow("tag")]
        public async Task NoCheckoutAndNobodyToAsk_IsAnErrorAndNotAQuestion (string command)
        {
            using StringReader input = new StringReader("an answer nobody should read");

            Assert.AreEqual(eExitCode.BadUsage, await this.RunAsync(input, canAsk: false, OutsideAnyCheckout(), command));

            Assert.AreEqual("an answer nobody should read", input.ReadToEnd());
        }

        [TestMethod]
        [DataRow("publish-to-nuget")]
        [DataRow("tag")]
        public async Task NoCheckoutAndSomebodyThere_AsksUntilTheyStop (string command)
        {
            using StringReader input = new StringReader($"{OutsideAnyCheckout()}\n\nleft over");

            Assert.AreEqual(eExitCode.BadUsage, await this.RunAsync(input, canAsk: true, OutsideAnyCheckout(), command));

            Assert.AreEqual("left over", input.ReadToEnd());
        }

        [TestMethod]
        public async Task NoCommandAndSomebodyThere_RunsTheOneTheyPick ()
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));
            using StringReader input = new StringReader("9\n1\n2.3.0\n");

            Assert.AreEqual(eExitCode.Success, await this.RunAsync(input, canAsk: true, m_folder));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.0")), File.ReadAllText(project));
        }

        [TestMethod]
        public async Task NoCommandAndNobodyToAsk_IsAnError ()
        {
            Assert.AreEqual(eExitCode.BadUsage, await this.RunAsync());
        }

        [TestMethod]
        [DataRow("apply-ajut-version", "--help")]
        [DataRow("help", "apply-ajut-version")]
        [DataRow("apply-ajut-version", "2.4.1", "-h")]
        public async Task Help_AnywhereInTheCommandLine_RunsNothing (params string[] arguments)
        {
            string project = this.Write("App.csproj", Reference("AJut.Core", "2.3.1"));

            Assert.AreEqual(eExitCode.Success, await this.RunAsync(arguments));

            Assert.AreEqual(Project(Reference("AJut.Core", "2.3.1")), File.ReadAllText(project));
        }

        // ===========[ Helper Methods ]===================================
        private Task<eExitCode> RunAsync (params string[] arguments) => this.RunAsync(TextReader.Null, canAsk: false, m_folder, arguments);

        private async Task<eExitCode> RunAsync (TextReader input, bool canAsk, string folder, params string[] arguments)
        {
            using NuGetIndex nuget = new NuGetIndex(m_nuget);
            return await new CommandLine(new Terminal(input, m_output, m_errors, canAsk), folder, nuget).RunAsync(arguments);
        }

        private string Write (string path, string items)
        {
            string fullPath = Path.Combine(m_folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllText(fullPath, Project(items));
            return fullPath;
        }

        private static string Project (string items) => $"<Project>\n  <ItemGroup>\n    {items}\n  </ItemGroup>\n</Project>\n";

        private static string Reference (string package, string version) => $"""<PackageReference Include="{package}" Version="{version}" />""";

        /// <summary>The tests themselves run from inside an AJut checkout, and the top of the drive isn't in one</summary>
        private static string OutsideAnyCheckout () => Path.GetPathRoot(AppContext.BaseDirectory);
    }
}
