namespace AJut.Core.UnitTests.AJsonV2
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Json that is already json: a <see cref="JsonValue"/> put into another document, held by a member, or edited in place
    /// </summary>
    [TestClass]
    public class JsonNodeValueTests
    {
        // ===========================[ Test Models ]===========================
        public class NodeHolder
        {
            public JsonValue One { get; set; }
            public JsonDocument Doc { get; set; }
            public JsonArray List { get; set; }
            public List<JsonValue> Many { get; set; }
            public Dictionary<string, JsonValue> Named { get; set; }
            public string After { get; set; }
        }

        [OptimizeAJson]
        public class NodeHolderGen
        {
            public JsonValue One { get; set; }
            public JsonDocument Doc { get; set; }
            public JsonArray List { get; set; }
            public List<JsonValue> Many { get; set; }
            public Dictionary<string, JsonValue> Named { get; set; }
            public string After { get; set; }
        }

        private const string kSource = "{\"doc\":{\"n\":5,\"s\":\"text\",\"none\":null,\"\":1},\"list\":[1,\"two\",null,[3],{\"d\":4}],\"number\":1.5,\"text\":\"5\",\"none\":null}";

        // ===========================[ A node given to Set, AppendNew or a builder ]===========================
        [TestMethod]
        [DataRow("doc")]
        [DataRow("list")]
        [DataRow("number")]
        [DataRow("text")]
        [DataRow("none")]
        public void ANode_PutIntoAnotherDocument_IsWrittenAsTheJsonItIs (string key)
        {
            JsonDocument source = Parse(kSource);
            JsonValue node = source.ValueFor(key);
            string expected = Minified(node);

            JsonDocument target = Parse("{\"old\":1}");
            target.Set("old", node);
            target.Set("set", node);
            target.AppendNew("appended", node);
            Assert.AreEqual($"{{\"old\":{expected},\"set\":{expected},\"appended\":{expected}}}", Minified(target));

            JsonArray array = new JsonArray();
            array.AppendNew(node);
            Assert.AreEqual($"[{expected}]", Minified(array));

            JsonBuilder root = JsonHelper.MakeRootBuilder(new JsonBuilderSettings { WriteAJsonVersion = false });
            root.StartDocument().AddProperty("added", node);
            root.StartProperty("items").StartArray().AddArrayItem(node).AddArrayItem(node);
            Assert.AreEqual($"{{\"added\":{expected},\"items\":[{expected},{expected}]}}", Minified(root.Finalize().Data));

            Assert.AreEqual(expected, Minified(JsonHelper.BuildJsonForObject(node).Data));
        }

        [TestMethod]
        public void ANode_PutIntoAnotherDocument_StaysInTheOneItCameFrom ()
        {
            JsonDocument source = Parse(kSource);
            JsonDocument original = (JsonDocument)source.ValueFor("doc");
            JsonDocument target = Parse("{}");
            JsonDocument copy = target.Set("doc", original) as JsonDocument;

            Assert.IsNotNull(copy, target.ToString());
            Assert.AreSame(source, original.Parent);
            Assert.AreSame(target, copy.Parent);

            copy.Set("n", 6);
            Assert.AreEqual("5", original.ValueFor("n").StringValue, "the two are separate");
        }

        [TestMethod]
        public void ADocument_SetIntoItself_HoldsACopyOfWhatItWas ()
        {
            JsonDocument document = Parse("{\"a\":1}");
            document.Set("self", document);
            Assert.AreEqual("{\"a\":1,\"self\":{\"a\":1}}", Minified(document));
        }

        [TestMethod]
        public void ANode_WithAStringMakerRegisteredForItsType_IsWrittenByThat ()
        {
            JsonBuilderSettings settings = JsonBuilderSettings.BuildMinifiedSettings();
            settings.SetCustomJsonManager(typeof(JsonDocument), document => $"{((JsonDocument)document).Count} entries");
            JsonDocument target = Parse("{}");
            target.Set("doc", Parse("{\"a\":1}"), settings);
            Assert.AreEqual("{\"doc\":\"1 entries\"}", Minified(target));
        }

        // ===========================[ A node held by a member ]===========================
        [TestMethod]
        public void NodeMembers_RoundTrip ()
        {
            JsonDocument source = Parse(kSource);
            NodeHolder holder = new NodeHolder
            {
                One = source.ValueFor("number"),
                Doc = (JsonDocument)source.ValueFor("doc"),
                List = (JsonArray)source.ValueFor("list"),
                Many = source.AllValues().ToList(),
                Named = new Dictionary<string, JsonValue> { { "a", source.ValueFor("doc") }, { "b", source.ValueFor("text") } },
                After = "after",
            };

            string text = JsonHelper.BuildJsonForObject(holder).ToString();
            Json json = JsonHelper.ParseText(text);
            NodeHolder read = JsonHelper.BuildObjectForJson<NodeHolder>(json);

            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual("1.5", Minified(read.One), text);
            Assert.AreEqual(Minified(holder.Doc), Minified(read.Doc), text);
            Assert.AreEqual(Minified(holder.List), Minified(read.List), text);
            Assert.AreEqual("\"5\"", Minified(read.Many[3]), text);
            Assert.AreEqual(Minified(holder.Doc), Minified(read.Named["a"]), text);
            Assert.AreEqual("after", read.After, text);
        }

        [TestMethod]
        public void NodeMembers_RoundTrip_ThroughAGeneratedSerializer ()
        {
            Assert.IsTrue(AJsonGeneratedDispatch.IsRegistered(typeof(NodeHolderGen)));
            JsonDocument source = Parse(kSource);
            NodeHolderGen holder = new NodeHolderGen
            {
                One = source.ValueFor("text"),
                Doc = (JsonDocument)source.ValueFor("doc"),
                List = (JsonArray)source.ValueFor("list"),
                Many = source.AllValues().ToList(),
                Named = new Dictionary<string, JsonValue> { { "a", source.ValueFor("doc") } },
                After = "after",
            };

            string text = JsonHelper.BuildJsonForObject(holder).ToString();
            Json json = JsonHelper.ParseText(text);
            NodeHolderGen read = JsonHelper.BuildObjectForJson<NodeHolderGen>(json);

            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual("\"5\"", Minified(read.One), text);
            Assert.AreEqual(Minified(holder.Doc), Minified(read.Doc), text);
            Assert.AreEqual(Minified(holder.List), Minified(read.List), text);
            Assert.AreEqual(5, read.Many.Count, text);
            Assert.AreEqual(Minified(holder.Doc), Minified(read.Named["a"]), text);
            Assert.AreEqual("after", read.After, text);
        }

        [TestMethod]
        public void AMemberThatTakesOneKindOfNode_GivenAnother_IsReported_AndTheRestLoads ()
        {
            const string kText = "{ \"Doc\": [1], \"List\": 5, \"After\": \"after\" }";
            Json json = JsonHelper.ParseText(kText);
            NodeHolder read = JsonHelper.BuildObjectForJson<NodeHolder>(json);
            Assert.AreEqual(2, json.Errors.Count, json.GetErrorReport());
            Assert.IsNull(read.Doc);
            Assert.IsNull(read.List);
            Assert.AreEqual("after", read.After);

            json = JsonHelper.ParseText(kText);
            NodeHolderGen readGenerated = JsonHelper.BuildObjectForJson<NodeHolderGen>(json);
            Assert.AreEqual(2, json.Errors.Count, json.GetErrorReport());
            Assert.IsNull(readGenerated.Doc);
            Assert.IsNull(readGenerated.List);
            Assert.AreEqual("after", readGenerated.After);
        }

        // ===========================[ A null edited in place ]===========================
        [TestMethod]
        [DataRow("Bob", "\"Bob\"")]
        [DataRow("a, b }", "\"a, b }\"")]
        [DataRow("", "\"\"")]
        [DataRow("NULL", "\"NULL\"")]
        public void ANull_GivenText_IsWrittenAsThatText (string text, string expected)
        {
            JsonDocument document = Parse("{\"name\":null,\"after\":1}");
            document.ValueFor("name").StringValue = text;

            Assert.IsFalse(document.ValueFor("name").IsNull);
            Assert.AreEqual($"{{\"name\":{expected},\"after\":1}}", Minified(document));
        }

        [TestMethod]
        public void ANull_GivenText_CanBeMadeANumber ()
        {
            JsonDocument document = Parse("{\"count\":null}");
            document.ValueFor("count").StringValue = "5";
            document.ValueFor("count").IsQuoted = false;
            Assert.AreEqual("{\"count\":5}", Minified(document));
        }

        [TestMethod]
        public void ANull_IsStillANull_AfterItsOwnTextIsSetOnIt ()
        {
            JsonDocument document = Parse("{\"a\":null,\"b\":null}");
            document.ValueFor("a").StringValue = document.ValueFor("a").StringValue;
            document.ValueFor("b").StringValue = null;
            Assert.AreEqual("{\"a\":null,\"b\":null}", Minified(document));
        }

        [TestMethod]
        public void Formatting_PassesNullsOver ()
        {
            const string kText = "{\"a\":null,\"b\":\"text\",\"c\":[null]}";
            const string kFormatted = "{\"a\":null,\"b\":\"text!\",\"c\":[null]}";

            JsonDocument values = Parse(kText);
            values.FormatAllValues(s => s + "!");
            Assert.AreEqual(kFormatted, Minified(values));

            JsonDocument all = Parse(kText);
            all.FormatAll(s => s == "text" || s == "null" ? s + "!" : s);
            Assert.AreEqual(kFormatted, Minified(all));

            Json json = JsonHelper.ParseText(kText);
            json.FormatAllValues(s => s + "!");
            Assert.AreEqual(kFormatted, Minified(json.Data));

            json = JsonHelper.ParseText(kText);
            json.FormatAll(s => s == "text" || s == "null" ? s + "!" : s);
            Assert.AreEqual(kFormatted, Minified(json.Data));
        }

        // ===========================[ Helper Methods ]===========================
        private static string Minified (JsonValue value) => value.ToString(JsonBuilderSettings.BuildMinifiedSettings());

        private static JsonDocument Parse (string text)
        {
            Json json = JsonHelper.ParseText(text);
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            return (JsonDocument)json.Data;
        }
    }
}
