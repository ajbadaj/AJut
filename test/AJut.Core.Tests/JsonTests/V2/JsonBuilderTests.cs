namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class V2JsonBuilderTests
    {
        // ===========================[ Test Models ]===========================
        public class Size
        {
            public string Text { get; set; }
        }

        public class NamedSize : Size
        {
        }

        public class SizeHolder
        {
            public Size Plain { get; set; }
            public Size Named { get; set; }
        }

        private sealed class SizeConverter : JsonScalarConverter
        {
            public SizeConverter (Type type, bool isUsuallyQuoted) : base(type, isUsuallyQuoted)
            {
            }

            public override string ToJsonText (object instance) => ((Size)instance).Text;

            public override bool TryReadJsonText (string text, Type fullTarget, JsonInterpreterSettings settings, out object value)
            {
                value = null;
                return false;
            }
        }

        private sealed class HexConverter : JsonScalarConverter
        {
            public HexConverter () : base(typeof(ushort), isUsuallyQuoted: true)
            {
            }

            public override string ToJsonText (object instance) => $"x{(ushort)instance:X}";

            public override bool TryReadJsonText (string text, Type fullTarget, JsonInterpreterSettings settings, out object value)
            {
                value = null;
                return false;
            }
        }

        // ===========================[ Tests ]===========================
        [TestMethod]
        public void Builder_BuildSimpleDocument_RoundTrips ()
        {
            Json json = JsonHelper
                .MakeRootBuilder()
                .StartDocument()
                    .AddProperty("name", "AJ")
                    .AddProperty("count", 42)
                .End()
                .Finalize();

            Assert.IsFalse(json.HasErrors);
            JsonDocument doc = (JsonDocument)json.Data;
            Assert.AreEqual("AJ", doc.ValueFor("name").StringValue);
            Assert.AreEqual("42", doc.ValueFor("count").StringValue);
        }

        [TestMethod]
        public void Builder_AddProperty_IsUsuallyQuotedFalse_WritesTextBare ()
        {
            JsonBuilder root = JsonHelper.MakeRootBuilder(JsonBuilderSettings.BuildMinifiedSettings());
            root.StartDocument()
                .AddProperty("text", "1.5", isUsuallyQuoted: false)
                .AddProperty("id", Guid.Empty, isUsuallyQuoted: false)
                .AddProperty("number", 2, isUsuallyQuoted: false)
                .AddProperty("asIs", "1.5")
                .AddProperty("numberAsIs", 2);

            Assert.AreEqual(
                "{\"text\":1.5,\"id\":00000000-0000-0000-0000-000000000000,\"number\":2,\"asIs\":\"1.5\",\"numberAsIs\":2}",
                root.Finalize().Data.ToString(JsonBuilderSettings.BuildMinifiedSettings())
            );
        }

        // ushort is a number, so generated code passes isUsuallyQuoted: false for it, but as hex its text needs its quotes
        [TestMethod]
        public void Builder_AddProperty_IsUsuallyQuotedFalse_LeavesANumbersConverterItsQuotes ()
        {
            JsonHelper.RegisterConverter(new HexConverter());
            try
            {
                JsonBuilder root = JsonHelper.MakeRootBuilder(JsonBuilderSettings.BuildMinifiedSettings());
                root.StartDocument().AddProperty("port", (ushort)255, isUsuallyQuoted: false);
                Assert.AreEqual("{\"port\":\"xFF\"}", root.Finalize().Data.ToString(JsonBuilderSettings.BuildMinifiedSettings()));
            }
            finally
            {
                JsonHelper.UnregisterConverter(typeof(ushort));
            }
        }

        [TestMethod]
        public void Member_ValueOfASubclass_IsQuotedTheWayTheSubclassIs ()
        {
            JsonHelper.RegisterConverter(new SizeConverter(typeof(Size), isUsuallyQuoted: false));
            JsonHelper.RegisterConverter(new SizeConverter(typeof(NamedSize), isUsuallyQuoted: true));
            try
            {
                SizeHolder holder = new SizeHolder { Plain = new Size { Text = "5" }, Named = new NamedSize { Text = "big" } };
                Assert.AreEqual(
                    "{\"Plain\":5,\"Named\":\"big\"}",
                    JsonHelper.BuildJsonForObject(holder).Data.ToString(JsonBuilderSettings.BuildMinifiedSettings())
                );
            }
            finally
            {
                JsonHelper.UnregisterConverter(typeof(Size));
                JsonHelper.UnregisterConverter(typeof(NamedSize));
            }
        }

        [TestMethod]
        public void Doc_AppendNew_AddsEntry ()
        {
            JsonDocument doc = new JsonDocument();
            doc.AppendNew("a", 1);
            doc.AppendNew("b", "two");

            Assert.AreEqual(2, doc.Count);
            Assert.AreEqual("1", doc.ValueFor("a").StringValue);
            Assert.AreEqual("two", doc.ValueFor("b").StringValue);
        }

        [TestMethod]
        public void Doc_AppendNew_DuplicatesAreAppended ()
        {
            JsonDocument doc = new JsonDocument();
            doc.AppendNew("k", 1);
            doc.AppendNew("k", 2);

            Assert.AreEqual(2, doc.Count);
            Assert.AreEqual(2, doc.AllValuesForKey("k").Length);
        }

        [TestMethod]
        public void Doc_Set_UpsertsExistingKey ()
        {
            JsonDocument doc = new JsonDocument();
            doc.AppendNew("k", 1);
            doc.Set("k", 99);

            Assert.AreEqual(1, doc.Count);
            Assert.AreEqual("99", doc.ValueFor("k").StringValue);
        }

        [TestMethod]
        public void Doc_Set_AppendsWhenKeyMissing ()
        {
            JsonDocument doc = new JsonDocument();
            doc.Set("brand-new", "value");

            Assert.AreEqual(1, doc.Count);
            Assert.AreEqual("value", doc.ValueFor("brand-new").StringValue);
        }

        [TestMethod]
        public void Doc_AppendNew_RoundTripsAfterReserialize ()
        {
            Json json = JsonHelper.ParseText("{ a: 1 }");
            Assert.IsFalse(json.HasErrors);
            JsonDocument doc = (JsonDocument)json.Data;
            doc.AppendNew("b", 2);

            string serialized = json.ToString();
            Json reparsed = JsonHelper.ParseText(serialized);
            Assert.IsFalse(reparsed.HasErrors, "Reparse errors:\n  " + String.Join("\n  ", reparsed.Errors));

            JsonDocument round = (JsonDocument)reparsed.Data;
            Assert.AreEqual("1", round.ValueFor("a").StringValue);
            Assert.AreEqual("2", round.ValueFor("b").StringValue);
        }

        [TestMethod]
        public void Array_AppendNew_RoundTrips ()
        {
            JsonArray arr = new JsonArray();
            arr.AppendNew(1);
            arr.AppendNew("two");
            arr.AppendNew(3.5);

            Assert.AreEqual(3, arr.Count);

            string serialized = arr.ToString();
            Json reparsed = JsonHelper.ParseText(serialized);
            Assert.IsFalse(reparsed.HasErrors, "Reparse errors:\n  " + String.Join("\n  ", reparsed.Errors));

            JsonArray round = (JsonArray)reparsed.Data;
            Assert.AreEqual(3, round.Count);
        }
    }
}
