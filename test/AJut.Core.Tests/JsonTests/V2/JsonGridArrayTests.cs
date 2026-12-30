namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using System.Linq;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Arrays with more than one dimension, written as arrays in arrays
    /// </summary>
    [TestClass]
    public class JsonGridArrayTests
    {
        // ===========================[ Test Models ]===========================
        public class Cell { public string Name { get; set; } }

        public class Grids
        {
            public int[,] Numbers { get; set; }
            public string[,,] Texts { get; set; }
            public Cell[,] Cells { get; set; }
            public int[,][] Lists { get; set; }
            public string After { get; set; }
        }

        [OptimizeAJson]
        public class GridsGen
        {
            public int[,] Numbers { get; set; }
            public Cell[,] Cells { get; set; }
            public string After { get; set; }
        }

        // ===========================[ Tests ]===========================
        [TestMethod]
        public void Grids_RoundTrip ()
        {
            Grids read = RoundTrip(new Grids
            {
                Numbers = new int[2, 3] { { 1, 2, 3 }, { 4, 5, 6 } },
                Texts = new string[2, 1, 2] { { { "a", null } }, { { "c", "d" } } },
                Cells = new Cell[1, 2] { { new Cell { Name = "x" }, null } },
                Lists = new int[1, 2][] { { new[] { 1, 2 }, new[] { 3 } } },
                After = "after",
            }, out string text);

            Assert.AreEqual("{\"Numbers\":[[1,2,3],[4,5,6]],\"Texts\":[[[\"a\",null]],[[\"c\",\"d\"]]],\"Cells\":[[{\"Name\":\"x\"},null]],\"Lists\":[[[1,2],[3]]],\"After\":\"after\"}", text);
            AssertGrid(read.Numbers, "2x3", 1, 2, 3, 4, 5, 6);
            AssertGrid(read.Texts, "2x1x2", "a", null, "c", "d");
            Assert.AreEqual("x", read.Cells[0, 0].Name);
            Assert.IsNull(read.Cells[0, 1]);
            CollectionAssert.AreEqual(new[] { 3 }, read.Lists[0, 1]);
            Assert.AreEqual("after", read.After);
        }

        [TestMethod]
        public void Grids_RoundTrip_ThroughAGeneratedSerializer ()
        {
            Assert.IsTrue(AJsonGeneratedDispatch.IsRegistered(typeof(GridsGen)));
            GridsGen read = RoundTrip(new GridsGen
            {
                Numbers = new int[2, 2] { { 1, 2 }, { 3, 4 } },
                Cells = new Cell[1, 1] { { new Cell { Name = "x" } } },
                After = "after",
            }, out string text);

            Assert.AreEqual("{\"Numbers\":[[1,2],[3,4]],\"Cells\":[[{\"Name\":\"x\"}]],\"After\":\"after\"}", text);
            AssertGrid(read.Numbers, "2x2", 1, 2, 3, 4);
            Assert.AreEqual("x", read.Cells[0, 0].Name);
            Assert.AreEqual("after", read.After);
        }

        [TestMethod]
        public void EmptyGrids_RoundTrip ()
        {
            AssertGrid(RoundTrip(new Grids { Numbers = new int[0, 0] }, out _).Numbers, "0x0");
            AssertGrid(RoundTrip(new Grids { Numbers = new int[2, 0] }, out _).Numbers, "2x0");
        }

        [TestMethod]
        public void ARowShorterThanTheFirst_IsReported_AndTheRestLoads ()
        {
            Json json = JsonHelper.ParseText("{ \"Numbers\": [[1, 2], [3]], \"After\": \"after\" }");
            Grids read = JsonHelper.BuildObjectForJson<Grids>(json);
            Assert.IsTrue(json.HasErrors);
            Assert.IsNull(read.Numbers);
            Assert.AreEqual("after", read.After);
        }

        // ===========================[ Helper Methods ]===========================
        private static T RoundTrip<T> (T source, out string text)
        {
            text = JsonHelper.BuildJsonForObject(source).Data.ToString(JsonBuilderSettings.BuildMinifiedSettings());
            Json json = JsonHelper.ParseText(text);
            T read = JsonHelper.BuildObjectForJson<T>(json);
            Assert.IsFalse(json.HasErrors, $"{json.GetErrorReport()}\n{text}");
            return read;
        }

        private static void AssertGrid (Array grid, string size, params object[] items)
        {
            Assert.IsNotNull(grid);
            Assert.AreEqual(size, String.Join("x", Enumerable.Range(0, grid.Rank).Select(grid.GetLength)));
            CollectionAssert.AreEqual(items, grid.Cast<object>().ToArray());
        }
    }
}
