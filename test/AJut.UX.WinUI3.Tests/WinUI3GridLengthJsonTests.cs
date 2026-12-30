namespace AJut.UX.Tests
{
    using Microsoft.UI.Xaml;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// A GridLength saved by an app that ran <see cref="ApplicationUtilities.RunOnetimeSetup"/>, which registers GridLength as a
    /// number and with that decides how AJson writes one
    /// </summary>
    [TestClass]
    public class WinUI3GridLengthJsonTests
    {
        public class Layout
        {
            public GridLength Fixed { get; set; } = new GridLength(1);
            public GridLength Star { get; set; } = new GridLength(1);
            public GridLength OneStar { get; set; } = new GridLength(1);
            public GridLength Auto { get; set; } = new GridLength(1);
            public string After { get; set; }
        }

        [TestInitialize]
        public void Setup ()
        {
            TypeXT.RegisterSpecialDouble<GridLength>(gl => gl.Value);
            GridLengthJsonConverter.Register();
        }

        [TestMethod]
        public void GridLength_RoundTrips ()
        {
            string text = JsonHelper.BuildJsonForObject(new Layout
            {
                Fixed = new GridLength(120.5),
                Star = new GridLength(2.5, GridUnitType.Star),
                OneStar = new GridLength(1, GridUnitType.Star),
                Auto = GridLength.Auto,
                After = "after",
            }).ToString();

            AssertLoads(JsonHelper.ParseText(text));
        }

        [TestMethod]
        public void GridLength_IsWrittenAsValidJson ()
        {
            Json strict = JsonHelper.ParseText(
                JsonHelper.BuildJsonForObject(new Layout { Star = new GridLength(1, GridUnitType.Star), Auto = GridLength.Auto }).ToString(),
                new ParserRules { StrictMode = true }
            );
            Assert.IsFalse(strict.HasErrors, strict.GetErrorReport());
        }

        [TestMethod]
        public void GridLength_WrittenBare_ByOlderVersions_Loads ()
        {
            AssertLoads(JsonHelper.ParseText("{ \"Fixed\": 120.5, \"Star\": 2.5*, \"OneStar\": *, \"Auto\": Auto, \"After\": \"after\" }"));
        }

        [TestMethod]
        [DataRow("\"-5\"")]
        [DataRow("\"NaN\"")]
        [DataRow("\"wide\"")]
        [DataRow("\"wide*\"")]
        [DataRow("\"\"")]
        public void GridLength_ThatIsNotOne_IsReported_AndTheRestLoads (string text)
        {
            Json json = JsonHelper.ParseText($"{{ \"Fixed\": {text}, \"After\": \"after\" }}");
            Layout read = JsonHelper.BuildObjectForJson<Layout>(json);
            Assert.AreEqual(1, json.Errors.Count, json.GetErrorReport());
            Assert.AreEqual("after", read.After);
        }

        private static void AssertLoads (Json json)
        {
            Layout read = JsonHelper.BuildObjectForJson<Layout>(json);
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual(new GridLength(120.5), read.Fixed);
            Assert.AreEqual(new GridLength(2.5, GridUnitType.Star), read.Star);
            Assert.AreEqual(new GridLength(1, GridUnitType.Star), read.OneStar);
            Assert.AreEqual(GridLength.Auto, read.Auto);
            Assert.AreEqual("after", read.After);
        }
    }
}
