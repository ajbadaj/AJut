namespace AJut.Dev.UnitTests
{
    using System;
    using System.Linq;
    using System.Text;
    using System.Xml;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Finding and replacing the versions in a project file. Every rewrite is compared with the whole file it should give, so
    /// a change to anything but the version fails.
    /// </summary>
    [TestClass]
    public class ProjectFileTests
    {
        private static readonly AJutPackageVersions kPackages = AJutPackageVersions.ReadBuiltIn();
        private static readonly PackageVersion kNew = new PackageVersion(2, 4, 1);

        [TestMethod]
        [DataRow("""<PackageReference Include="AJut.Core" Version="{0}" />""", DisplayName = "An attribute")]
        [DataRow("""<PackageReference Version='{0}'   Include='AJut.Core'/>""", DisplayName = "The version first, in single quotes")]
        [DataRow("<PackageReference Include=\"AJut.Core\"\r\n                  Version = \"{0}\"\r\n                  PrivateAssets=\"all\" />", DisplayName = "Attributes on lines of their own")]
        [DataRow("""<PackageReference Include="AJut.Core"><Version>{0}</Version></PackageReference>""", DisplayName = "An element")]
        [DataRow("<PackageReference Include=\"AJut.Core\">\r\n  <PrivateAssets>all</PrivateAssets>\r\n  <Version>\r\n    {0}\r\n  </Version>\r\n</PackageReference>", DisplayName = "An element with space around the version")]
        [DataRow("""<PackageReference Include="ajut.core" version="{0}" />""", DisplayName = "Names in another case")]
        [DataRow("""<PackageReference Update="AJut.Core" Version="{0}" />""", DisplayName = "An update")]
        [DataRow("""<PackageReference Include="AJut.Core" VersionOverride="{0}" />""", DisplayName = "A project's own version under central management")]
        [DataRow("""<PackageReference Condition="'$(Count)' > '1'" Include="AJut.Core" Version="{0}" />""", DisplayName = "A greater than sign inside an attribute")]
        [DataRow("""<PackageReference Include="AJut.UX;AJut.UX.Wpf" Version="{0}" />""", DisplayName = "Two AJut packages in one item")]
        [DataRow("""<PackageVersion Include="AJut.Core" Version="{0}" />""", DisplayName = "A central version")]
        [DataRow("""<PackageVersion Include="AJut.Core"><Version>{0}</Version></PackageVersion>""", DisplayName = "A central version as an element")]
        [DataRow("""<GlobalPackageReference Include="AJut.Core" Version="{0}" />""", DisplayName = "A global reference")]
        public void Rewrite_EveryShapeOfReference_ChangesOnlyTheVersion (string shape)
        {
            string before = InProject(shape.Replace("{0}", "2.3.1"));
            string after = InProject(shape.Replace("{0}", "2.4.1"));

            Assert.AreEqual(after, Rewrite(before));
        }

        [TestMethod]
        [DataRow("[2.3.1]", "[2.4.1]", DisplayName = "An exact pin stays one")]
        [DataRow("[2.3.1,3.0.0)", "2.4.1", DisplayName = "A range")]
        [DataRow("2.*", "2.4.1", DisplayName = "A floating version")]
        [DataRow("1.5.7.139", "2.4.1", DisplayName = "Four parts, from before 2.0")]
        public void Rewrite_OtherWaysToWriteAVersion_SetsTheNewOne (string before, string after)
        {
            Assert.AreEqual(
                InProject($"""<PackageReference Include="AJut.Core" Version="{after}" />"""),
                Rewrite(InProject($"""<PackageReference Include="AJut.Core" Version="{before}" />"""))
            );
        }

        [TestMethod]
        [DataRow("""<PackageReference Include="AJut.Extras" Version="2.3.1" />""", DisplayName = "A name AJut's packages start with")]
        [DataRow("""<PackageReference Include="AJut" Version="2.3.1" />""", DisplayName = "The prefix alone")]
        [DataRow("""<PackageReference Include="Someone.AJut.Core" Version="2.3.1" />""", DisplayName = "AJut.Core at the end of a name")]
        [DataRow("""<PackageReference Include="AJut.Core.SourceGenerators" Version="2.3.1" />""", DisplayName = "A library that isn't a package")]
        [DataRow("""<!-- <PackageReference Include="AJut.Core" Version="2.3.1" /> -->""", DisplayName = "Commented out")]
        [DataRow("""<Note><![CDATA[<PackageReference Include="AJut.Core" Version="2.3.1" />]]></Note>""", DisplayName = "Inside CDATA")]
        [DataRow("""<PackageReference Remove="AJut.Core" Version="2.3.1" />""", DisplayName = "A removal")]
        [DataRow("""<AssemblyReference Include="AJut.Core" Version="2.3.1" />""", DisplayName = "Some other item")]
        [DataRow("""<PackageReference Include="AJut.Extras"><Version>2.3.1</Version></PackageReference>""", DisplayName = "A lookalike's element")]
        public void Read_NotAnAJutPackageReference_FindsNoVersion (string shape)
        {
            Assert.IsEmpty(Read(InProject(shape)).Versions);
        }

        [TestMethod]
        public void Read_ANameLikeAJuts_IsReportedAsALookalike ()
        {
            ProjectFile file = Read(InProject("""<PackageReference Include="AJut.Extras" Version="1.0.0" /><PackageReference Include="Newtonsoft.Json" Version="1.0.0" />"""));

            CollectionAssert.AreEqual(new[] { "AJut.Extras" }, file.Lookalikes.ToArray());
        }

        [TestMethod]
        [DataRow("""<PackageReference Include="AJut.Core" Version="$(AJutVersion)" />""", DisplayName = "From a property")]
        [DataRow("""<PackageReference Include="AJut.Core;Newtonsoft.Json" Version="2.3.1" />""", DisplayName = "Shared with another package")]
        [DataRow("""<PackageReference Include="AJut.Core"><Version>2.3<!-- not yet -->.1</Version></PackageReference>""", DisplayName = "A comment in the middle")]
        public void Read_AVersionThatCantBeSetHere_SaysWhy (string shape)
        {
            Assert.IsNotNull(Read(InProject(shape)).Versions.Single().ReasonToLeaveAlone);
        }

        [TestMethod]
        [DataRow("""<PackageReference Include="AJut.Core" />""", DisplayName = "Nothing there")]
        [DataRow("""<PackageReference Include="AJut.Core" Version="" />""", DisplayName = "An empty version")]
        [DataRow("""<PackageReference Include="AJut.Core"><PrivateAssets>all</PrivateAssets></PackageReference>""", DisplayName = "Other metadata only")]
        public void Read_AReferenceWithNoVersion_IsKeptApart (string shape)
        {
            ProjectFile file = Read(InProject(shape));

            Assert.IsEmpty(file.Versions);
            CollectionAssert.AreEqual(new[] { "AJut.Core" }, file.PackagesWithoutVersion.ToArray());
        }

        [TestMethod]
        public void Read_AVersionElementOfTheNextItem_IsNotTakenForThisOnes ()
        {
            const string kItems = """<PackageReference Include="AJut.Core" /><PackageReference Include="Newtonsoft.Json"><Version>2.3.1</Version></PackageReference>""";

            Assert.IsEmpty(Read(InProject(kItems)).Versions);
        }

        [TestMethod]
        public void Read_SeveralVersions_KnowsEachOnesLine ()
        {
            ProjectFile file = Read("<Project>\r\n  <ItemGroup>\r\n    <PackageReference Include=\"AJut.Core\" Version=\"2.3.1\" />\r\n    <PackageReference Include=\"AJut.UX\">\r\n      <Version>2.3.1</Version>\r\n    </PackageReference>\r\n  </ItemGroup>\r\n</Project>");

            CollectionAssert.AreEqual(new[] { 3, 5 }, file.Versions.Select(v => v.Line).ToArray());
        }

        [TestMethod]
        [DataRow("\n", DisplayName = "LF")]
        [DataRow("\r\n", DisplayName = "CRLF")]
        [DataRow("\r", DisplayName = "CR")]
        public void Rewrite_AnyLineEnding_KeepsIt (string ending)
        {
            // The last line has no ending and one in the middle has another kind, as a file edited by two tools does
            string before = $"<Project>{ending}  <ItemGroup>\n    <PackageReference Include=\"AJut.Core\" Version=\"2.3.1\" />{ending}{ending}  </ItemGroup>\t {ending}</Project>";

            Assert.AreEqual(before.Replace("2.3.1", "2.4.1"), Rewrite(before));
        }

        [TestMethod]
        [DataRow("utf-8", false, DisplayName = "UTF-8")]
        [DataRow("utf-8", true, DisplayName = "UTF-8 with its mark")]
        [DataRow("utf-16", true, DisplayName = "UTF-16")]
        [DataRow("utf-16BE", true, DisplayName = "UTF-16, big endian")]
        [DataRow("iso-8859-1", false, DisplayName = "One byte for each character")]
        public void Rewrite_AnyEncoding_GivesBackTheSameBytesAroundTheVersion (string encodingName, bool hasMark)
        {
            Encoding encoding = Encoding.GetEncoding(encodingName);
            string before = $"<?xml version=\"1.0\" encoding=\"{encodingName}\"?>\r\n<Project><!-- caf\u00E9 \u00A9 --><ItemGroup><PackageReference Include=\"AJut.Core\" Version=\"2.3.1\" /></ItemGroup></Project>";

            byte[] rewritten = Rewrite(_Encode(before));

            CollectionAssert.AreEqual(_Encode(before.Replace("2.3.1", "2.4.1")), rewritten);

            byte[] _Encode (string text) => (hasMark ? encoding.GetPreamble() : []).Concat(encoding.GetBytes(text)).ToArray();
        }

        [TestMethod]
        public void Rewrite_VersionsOfDifferentLengths_PutsEachInItsPlace ()
        {
            string before = InProject("""<PackageReference Include="AJut.Core" Version="1.5.14.139" /><PackageReference Include="AJut.UX" Version="2.*" /><PackageReference Include="AJut.UX.Wpf" Version="2.3.1" />""");
            string after = InProject("""<PackageReference Include="AJut.Core" Version="2.4.1" /><PackageReference Include="AJut.UX" Version="2.4.1" /><PackageReference Include="AJut.UX.Wpf" Version="2.4.1" />""");

            Assert.AreEqual(after, Rewrite(before));
        }

        [TestMethod]
        public void Read_ABrokenFileThatMentionsAJut_Throws ()
        {
            Assert.ThrowsExactly<XmlException>(() => Read("""<Project><ItemGroup><PackageReference Include="AJut.Core" Version="2.3.1" /></Project>"""));
        }

        [TestMethod]
        public void Read_ABrokenFileThatDoesNot_IsLeftOutOfIt ()
        {
            Assert.IsEmpty(Read("<Project><ItemGroup></Project>").Versions);
        }

        [TestMethod]
        [DataRow("2.4.1", true)]
        [DataRow("[2.4.1]", true)]
        [DataRow("2.4.1.0", true)]
        [DataRow("2.4.10", false)]
        [DataRow("2.4.*", false)]
        public void IsAlready_ComparesVersionsAndNotTheirText (string written, bool isAlready)
        {
            VersionSpot spot = Read(InProject($"""<PackageReference Include="AJut.Core" Version="{written}" />""")).Versions.Single();

            Assert.AreEqual(isAlready, spot.IsAlready(kNew));
        }

        private static string InProject (string items) => $"<Project Sdk=\"Microsoft.NET.Sdk\">\r\n  <ItemGroup>\r\n    {items}\r\n    <PackageReference Include=\"Newtonsoft.Json\" Version=\"2.3.1\" />\r\n  </ItemGroup>\r\n</Project>\r\n";

        private static ProjectFile Read (string text) => ProjectFile.Read(Encoding.UTF8.GetBytes(text), kPackages);

        private static string Rewrite (string text) => Encoding.UTF8.GetString(Rewrite(Encoding.UTF8.GetBytes(text)));

        private static byte[] Rewrite (byte[] contents)
        {
            ProjectFile file = ProjectFile.Read(contents, kPackages);
            Assert.IsTrue(file.Versions.All(v => v.ReasonToLeaveAlone == null));
            return file.BuildContentsWith(file.Versions.Select(v => new VersionChange(v, v.TextFor(kNew))));
        }
    }
}
