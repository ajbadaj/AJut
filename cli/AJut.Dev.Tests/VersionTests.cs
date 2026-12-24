namespace AJut.Dev.UnitTests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>Reading versions, picking the one that goes with a release, and planning the tags for one</summary>
    [TestClass]
    public class VersionTests
    {
        // ===========[ PackageVersion ]===================================
        [TestMethod]
        [DataRow("")]
        [DataRow("2")]
        [DataRow("2.4")]
        [DataRow("v2.4.1")]
        [DataRow("2.4.1\n")]
        [DataRow("2.4.1.0.0")]
        [DataRow("2.4.99999999999")]
        [DataRow("latest")]
        public void PackageVersion_NotAWholeVersion_IsRefused (string text)
        {
            Assert.IsFalse(PackageVersion.TryParse(text, out _));
        }

        [TestMethod]
        [DataRow("2.4.9", "2.4.10")]
        [DataRow("1.5.14.139", "2.0.0")]
        [DataRow("1.5.7.9", "1.5.7.139")]
        [DataRow("2.5.0-beta1", "2.5.0")]
        [DataRow("2.4.1", "2.5.0-beta1")]
        public void PackageVersion_Order_IsByNumberWithAPrereleaseBeforeItsRelease (string older, string newer)
        {
            Assert.IsLessThan(0, Version(older).CompareTo(Version(newer)));
            Assert.IsGreaterThan(0, Version(newer).CompareTo(Version(older)));
        }

        // ===========[ AJutVersionPicker ]===================================
        [TestMethod]
        [DataRow("2.4.1", "2.4.0 2.4.1 2.5.0", "2.4.1", DisplayName = "The version itself")]
        [DataRow("2.4.2", "2.3.0 2.4.0 2.4.1 2.5.0", "2.4.1", DisplayName = "Left behind by a patch")]
        [DataRow("2.4.1", "2.4.0 2.4.2", "2.4.0", DisplayName = "Never one newer than was asked for")]
        [DataRow("2.4.1", "2.4.0 2.4.1-beta1", "2.4.0", DisplayName = "Never a prerelease")]
        [DataRow("2.4.1", "2.3.0 2.5.0", null, DisplayName = "Nothing in that minor")]
        [DataRow("1.5.8", "1.5.7.139", null, DisplayName = "Before 2.0 the packages' versions had nothing to do with each other")]
        [DataRow("2.5.0-beta1", "2.5.0-alpha1", null, DisplayName = "A prerelease is itself or nothing")]
        public void AJutVersionPicker_PicksThePatchThatGoesWithARelease (string asked, string published, string expected)
        {
            List<PackageVersion> versions = published.Split(' ').Select(Version).ToList();

            Assert.AreEqual(expected, AJutVersionPicker.PickFor(Version(asked), versions)?.ToString());
        }

        // ===========[ AJutPackageVersions ]===================================
        [TestMethod]
        public void AJutPackageVersions_EachPackage_HasItsOwnPatch ()
        {
            AJutPackageVersions versions = AJutPackageVersions.Parse(Props("2.4", ("AJut.Core", 0), ("AJut.UX", 1)));

            CollectionAssert.AreEqual(new[] { "AJut.Core 2.4.0", "AJut.UX 2.4.1" }, versions.Packages.Select(p => $"{p.Name} {p.Version}").ToArray());
            Assert.IsNull(versions.WholeSetVersion);
        }

        [TestMethod]
        public void AJutPackageVersions_ALineInAnotherShape_StopsRatherThanSkippingAPackage ()
        {
            string props = Props("2.4", ("AJut.Core", 0)) + "<AJutVersionPatch Condition=\"$(AJutVersionedAs) == AJut.UX\">1</AJutVersionPatch>";

            Assert.ThrowsExactly<AJutDevException>(() => AJutPackageVersions.Parse(props));
        }

        // ===========[ TagPlan ]===================================
        [TestMethod]
        public void TagPlan_APatch_TagsOnlyWhatIsPublishedAndNotYetTagged ()
        {
            TagPlan plan = TagPlan.Build(
                [Package("AJut.Core", "2.4.0", true), Package("AJut.UX", "2.4.1", true), Package("AJut.UX.Wpf", "2.4.1", false)],
                wholeSetVersion: null,
                new HashSet<string> { "AJut.Core/v2.4.0" }
            );

            CollectionAssert.AreEqual(new[] { "AJut.Core/v2.4.0" }, Names(plan.AlreadyMade));
            CollectionAssert.AreEqual(new[] { "AJut.UX/v2.4.1" }, Names(plan.ToMake));
            CollectionAssert.AreEqual(new[] { "AJut.UX.Wpf/v2.4.1" }, Names(plan.Waiting));
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Everything is published")]
        [DataRow(false, DisplayName = "One package isn't yet")]
        public void TagPlan_AWholeSetRelease_WaitsForEveryPackageBeforeItsOwnTag (bool isLastPublished)
        {
            TagPlan plan = TagPlan.Build(
                [Package("AJut.Core", "2.5.0", true), Package("AJut.UX", "2.5.0", isLastPublished)],
                Version("2.5.0"),
                new HashSet<string>()
            );

            Assert.AreEqual(isLastPublished, Names(plan.ToMake).Contains("v2.5.0"));
            Assert.AreEqual(!isLastPublished, Names(plan.Waiting).Contains("v2.5.0"));
        }

        // ===========[ Helper Methods ]===================================
        private static PackageVersion Version (string text)
        {
            Assert.IsTrue(PackageVersion.TryParse(text, out PackageVersion version), text);
            return version;
        }

        private static PackageOnNuGet Package (string name, string version, bool isPublished) => new PackageOnNuGet(name, Version(version), isPublished);

        private static string[] Names (IEnumerable<Tag> tags) => tags.Select(t => t.Name).ToArray();

        private static string Props (string majorMinor, params (string Name, int Patch)[] packages)
        {
            return $"<AJutVersionMajorMinor>{majorMinor}</AJutVersionMajorMinor>"
                + String.Concat(packages.Select(p => $"<AJutVersionPatch Condition=\"'$(AJutVersionedAs)' == '{p.Name}'\">{p.Patch}</AJutVersionPatch>"));
        }
    }
}
