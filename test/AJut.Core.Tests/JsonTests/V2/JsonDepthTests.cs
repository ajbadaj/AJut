namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Json nested deeper than the stack can follow, and objects that hold themselves. Either one used to overflow the stack,
    /// which ends the process.
    /// </summary>
    [TestClass]
    public class JsonDepthTests
    {
        private const int kTooDeep = 100_000;
        private const int kDeepButFine = 200;

        // ===========================[ Test Models ]===========================
        public class Link
        {
            public string Name { get; set; }
            public Link Next { get; set; }
        }

        [OptimizeAJson]
        public class LinkGen
        {
            public string Name { get; set; }
            public LinkGen Next { get; set; }
        }

        public class TreeItem
        {
            public string Name { get; set; }
            public TreeItem Parent { get; set; }
            public List<TreeItem> Children { get; set; } = new List<TreeItem>();
            public Dictionary<string, TreeItem> ByName { get; set; } = new Dictionary<string, TreeItem>();
        }

        [OptimizeAJson]
        public class TreeItemGen
        {
            public string Name { get; set; }
            public TreeItemGen Parent { get; set; }
            public List<TreeItemGen> Children { get; set; } = new List<TreeItemGen>();
            public Dictionary<string, TreeItemGen> ByName { get; set; } = new Dictionary<string, TreeItemGen>();
        }

        [JsonPropertyAsSelf(nameof(Inner))]
        public class Elevated
        {
            public object Inner { get; set; }
        }

        public class Room
        {
            public int Number { get; set; }
            public List<Room> Neighbors { get; set; } = new List<Room>();
        }

        public class Owner
        {
            public string Name { get; set; }
            [JsonRuntimeTypeEval] public object Boxed { get; set; }
        }

        [OptimizeAJson]
        public class OwnerGen
        {
            public string Name { get; set; }
            [JsonRuntimeTypeEval] public object Boxed { get; set; }
        }

        public class Pairs
        {
            // Its keys are not single values, so it is written as an array of Key and Value documents
            public Dictionary<Link, object> ByLink { get; set; } = new Dictionary<Link, object>();
        }

        public class Shared
        {
            public Link First { get; set; }
            public Link Second { get; set; }
        }

        // ===========================[ Text ]===========================
        [TestMethod]
        [DataRow("[", "]")]
        [DataRow("{\"a\":", "}")]
        public void TextNestedTooDeep_IsReported (string open, string close)
        {
            string text = Repeat(open, kTooDeep) + (open.StartsWith("{") ? "1" : String.Empty) + Repeat(close, kTooDeep);
            Json json = JsonHelper.ParseText(text);
            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual(1, json.Errors.Count, "one error, not one for each level");
            StringAssert.Contains(json.GetErrorReport(), "nested too deep");
            Assert.IsNull(json.Data);

            // Never closed, as a truncated or hostile file would be
            Assert.IsTrue(JsonHelper.ParseText(Repeat(open, kTooDeep)).HasErrors);
        }

        [TestMethod]
        public void DeepText_LoadsAndSaves ()
        {
            string text = DeepLinks(kDeepButFine);
            Json json = JsonHelper.ParseText(text);
            Link read = JsonHelper.BuildObjectForJson<Link>(json);
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual(kDeepButFine, CountLinks(read));

            LinkGen readGenerated = JsonHelper.BuildObjectForJson<LinkGen>(JsonHelper.ParseText(text));
            Assert.AreEqual(kDeepButFine, CountLinks(JsonHelper.BuildObjectForJson<Link>(JsonHelper.ParseText(JsonHelper.BuildJsonForObject(readGenerated).ToString()))));
        }

        [TestMethod]
        [DataRow(typeof(Link))]
        [DataRow(typeof(LinkGen))]
        public void JsonTooDeepToBuildObjectsFrom_IsReported (Type type)
        {
            // Parsed with room to spare, then read with little, which is what a file near the limit comes to
            Json json = null;
            OnAThreadWithAStackOf(256, () => json = JsonHelper.ParseText(DeepLinks(20_000)));
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());

            object read = null;
            OnAThreadWithAStackOf(1, () => read = JsonHelper.BuildObjectForJson(type, json));
            Assert.IsNotNull(read, "what fit was loaded");
            StringAssert.Contains(json.GetErrorReport(), "nested too deep");
        }

        // ===========================[ Objects that hold themselves ]===========================
        [TestMethod]
        public void AnObjectThatHoldsItself_IsWrittenOnce_AndReported ()
        {
            Link link = new Link { Name = "a" };
            link.Next = new Link { Name = "b", Next = link };
            AssertWrittenWithout(link, "{\"Name\":\"a\",\"Next\":{\"Name\":\"b\"}}");

            LinkGen generated = new LinkGen { Name = "a" };
            generated.Next = new LinkGen { Name = "b", Next = generated };
            AssertWrittenWithout(generated, "{\"Name\":\"a\",\"Next\":{\"Name\":\"b\"}}");
        }

        [TestMethod]
        public void ATreeWithParents_IsWrittenWithoutThem_AndReportedOnce ()
        {
            TreeItem root = new TreeItem { Name = "root" };
            root.Children.Add(new TreeItem { Name = "a", Parent = root });
            root.Children.Add(new TreeItem { Name = "b", Parent = root });
            root.ByName.Add("c", new TreeItem { Name = "c", Parent = root });

            const string kExpected = "{\"Name\":\"root\",\"Children\":[{\"Name\":\"a\",\"Children\":[],\"ByName\":{}},{\"Name\":\"b\",\"Children\":[],\"ByName\":{}}],\"ByName\":{\"c\":{\"Name\":\"c\",\"Children\":[],\"ByName\":{}}}}";
            AssertWrittenWithout(root, kExpected);

            TreeItemGen generated = new TreeItemGen { Name = "root" };
            generated.Children.Add(new TreeItemGen { Name = "a", Parent = generated });
            generated.Children.Add(new TreeItemGen { Name = "b", Parent = generated });
            generated.ByName.Add("c", new TreeItemGen { Name = "c", Parent = generated });
            AssertWrittenWithout(generated, kExpected);
        }

        [TestMethod]
        public void ACollectionThatHoldsItself_KeepsItsPlaces ()
        {
            List<object> list = new List<object> { 1 };
            list.Add(list);
            list.Add(3);
            AssertWrittenWithout(list, "[1,null,3]");

            Dictionary<string, object> dictionary = new Dictionary<string, object> { { "a", 1 } };
            dictionary.Add("self", dictionary);
            AssertWrittenWithout(dictionary, "{\"a\":1,\"self\":null}");

            // An item that is still being written further up, in a list of its own type
            TreeItem root = new TreeItem { Name = "root" };
            root.Children.Add(root);
            root.Children.Add(new TreeItem { Name = "a" });
            AssertWrittenWithout(root, "{\"Name\":\"root\",\"Children\":[null,{\"Name\":\"a\",\"Children\":[],\"ByName\":{}}],\"ByName\":{}}");
        }

        [TestMethod]
        public void ARuntimeTypedMemberThatHoldsItself_IsLeftOutWhole ()
        {
            // A wrapper with a type id and no value would read back as an empty instance
            Owner owner = new Owner { Name = "a" };
            owner.Boxed = owner;
            AssertWrittenWithout(owner, "{\"Name\":\"a\"}");

            OwnerGen generated = new OwnerGen { Name = "a" };
            generated.Boxed = generated;
            AssertWrittenWithout(generated, "{\"Name\":\"a\"}");
        }

        [TestMethod]
        public void ADictionaryPairThatHoldsItself_KeepsItsKey_AndIsLeftOutWithoutOne ()
        {
            Pairs pairs = new Pairs();
            pairs.ByLink.Add(new Link { Name = "value" }, pairs);
            AssertWrittenWithout(pairs, "{\"ByLink\":[{\"Key\":{\"Name\":\"value\"},\"Value\":null}]}");

            // Two keys that can't be written whole, reported once for their type, and neither goes in
            pairs = new Pairs();
            foreach (string name in new[] { "a", "b" })
            {
                Link link = new Link { Name = name };
                link.Next = link;
                pairs.ByLink.Add(link, 1);
            }

            pairs.ByLink.Add(new Link { Name = "whole" }, 2);
            AssertWrittenWithout(pairs, "{\"ByLink\":[{\"Key\":{\"Name\":\"whole\"},\"Value\":2}]}");
        }

        [TestMethod]
        public void AnElevatedPropertyThatHoldsItself_IsReported ()
        {
            Elevated elevated = new Elevated();
            elevated.Inner = elevated;
            Assert.IsTrue(JsonHelper.BuildJsonForObject(elevated).HasErrors);
        }

        [TestMethod]
        public void ObjectsThatAllHoldEachOther_AreGivenUpOn ()
        {
            // Every path through these is a different one, so following each to its end would never finish
            List<Room> rooms = Enumerable.Range(0, 40).Select(number => new Room { Number = number }).ToList();
            foreach (Room room in rooms)
            {
                room.Neighbors.AddRange(rooms.Where(other => other != room));
            }

            Json json = JsonHelper.BuildJsonForObject(rooms[0]);
            Assert.IsTrue(json.HasErrors);
        }

        [TestMethod]
        public void ObjectsNestedTooDeep_AreReported ()
        {
            Link first = new Link { Name = "link" };
            Link last = first;
            for (int index = 0; index < kTooDeep; ++index)
            {
                last.Next = new Link { Name = "link" };
                last = last.Next;
            }

            Json json = JsonHelper.BuildJsonForObject(first);
            StringAssert.Contains(json.GetErrorReport(), "nested too deep");
        }

        [TestMethod]
        public void AnObjectHeldTwice_IsWrittenTwice ()
        {
            Link link = new Link { Name = "a" };
            Json json = JsonHelper.BuildJsonForObject(new Shared { First = link, Second = link });
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual("{\"First\":{\"Name\":\"a\"},\"Second\":{\"Name\":\"a\"}}", Minified(json));
        }

        // ===========================[ Helper Methods ]===========================
        private static void AssertWrittenWithout (object source, string expected)
        {
            Json json = JsonHelper.BuildJsonForObject(source);
            Assert.AreEqual(expected, Minified(json));
            Assert.AreEqual(1, json.Errors.Count, json.GetErrorReport());
            StringAssert.Contains(json.GetErrorReport(), "holds itself");
        }

        private static string Minified (Json json) => json.Data.ToString(JsonBuilderSettings.BuildMinifiedSettings());

        private static string Repeat (string text, int count) => new StringBuilder(text.Length * count).Insert(0, text, count).ToString();

        private static string DeepLinks (int count)
        {
            return Repeat("{\"Name\":\"link\",\"Next\":", count - 1) + "{\"Name\":\"link\"}" + Repeat("}", count - 1);
        }

        private static int CountLinks (Link link)
        {
            int count = 0;
            for (; link != null; link = link.Next)
            {
                ++count;
            }

            return count;
        }

        private static void OnAThreadWithAStackOf (int megabytes, Action action)
        {
            Exception thrown = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exc)
                {
                    thrown = exc;
                }
            }, megabytes * 1024 * 1024);
            thread.Start();
            thread.Join();
            Assert.IsNull(thrown, thrown?.ToString());
        }
    }
}
