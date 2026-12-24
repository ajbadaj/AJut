namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using System.Linq;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class JsonReaderTests
    {
        // ===============================[ Basic Shape Detection ]===========================
        [TestMethod]
        public void Read_BareValue_ProducesJsonValue ()
        {
            Json json = JsonHelper.ParseText("dude");
            AssertNoErrors(json);
            Assert.IsTrue(json.Data.IsValue);
            Assert.AreEqual("dude", json.Data.StringValue);
            Assert.IsFalse(json.Data.IsQuoted);
        }

        [TestMethod]
        public void Read_SimpleDocument_ProducesJsonDocument ()
        {
            Json json = JsonHelper.ParseText("{ dude: ' sweet' }");
            AssertNoErrors(json);
            Assert.IsTrue(json.Data.IsDocument);
        }

        [TestMethod]
        public void Read_SimpleArray_ProducesJsonArray ()
        {
            Json json = JsonHelper.ParseText("[ {dude: sweet}, item ]");
            AssertNoErrors(json);
            Assert.IsTrue(json.Data.IsArray);
            Assert.AreEqual(2, ((JsonArray)json.Data).Count);
        }

        [TestMethod]
        public void Read_QuotedKeyAndValue_PreservesContents ()
        {
            Json json = JsonHelper.ParseText("{ \"key\" : \"value\" }");
            AssertNoErrors(json);
            JsonDocument doc = (JsonDocument)json.Data;
            JsonValue v = doc.ValueFor("key");
            Assert.AreEqual("value", v.StringValue);
            Assert.IsTrue(v.IsQuoted);
        }

        [TestMethod]
        public void Read_DuplicateKeys_AreAllPreserved ()
        {
            Json json = JsonHelper.ParseText("{ \"Test\" : 0, \"Test\" : 1 }");
            AssertNoErrors(json);
            JsonDocument doc = (JsonDocument)json.Data;
            Assert.AreEqual(2, doc.Count);
            Assert.AreEqual(2, doc.AllValuesForKey("Test").Length);
        }

        [TestMethod]
        public void Read_MixedTypes_ParseAsExpected ()
        {
            Json json = JsonHelper.ParseText("{ name: \"AJ\", count: 42, active: true }");
            AssertNoErrors(json);
            JsonDocument doc = (JsonDocument)json.Data;
            Assert.AreEqual("AJ", doc.ValueFor("name").StringValue);
            Assert.AreEqual("42", doc.ValueFor("count").StringValue);
            Assert.AreEqual("true", doc.ValueFor("active").StringValue);
        }

        // ===============================[ Lenient vs Strict ]===========================
        [TestMethod]
        public void Read_UnquotedKey_OkInLenient ()
        {
            Json json = JsonHelper.ParseText("{ thing: \"a\" }");
            AssertNoErrors(json);
        }

        [TestMethod]
        public void Read_UnquotedKey_ErroredInStrict ()
        {
            ParserRules rules = new ParserRules { StrictMode = true };
            Json json = JsonHelper.ParseText("{ thing: \"a\" }", rules);
            Assert.IsTrue(json.HasErrors, "Strict mode should reject unquoted keys");
        }

        [TestMethod]
        public void Read_UnquotedStringValue_ErroredInStrict ()
        {
            ParserRules rules = new ParserRules { StrictMode = true };
            Json json = JsonHelper.ParseText("{ \"thing\": some-value }", rules);
            Assert.IsTrue(json.HasErrors, "Strict mode should reject unquoted string values");
        }

        // ===============================[ Strict Mode ]===========================
        // ParserRules.StrictMode documents strict JSON: quoted keys, no comments, no trailing
        //  commas, no unquoted string values.
        [TestMethod]
        public void Read_Strict_ValidJson_NoErrors ()
        {
            const string kValidJson = "{ \"a\": 1, \"b\": [1, \"two\", { \"c\": null }], \"d\": { \"e\": true } }";
            Json json = JsonHelper.ParseText(kValidJson, new ParserRules { StrictMode = true });
            AssertNoErrors(json);
        }

        [TestMethod]
        public void Read_Strict_TrailingCommaInDocument_Errors ()
        {
            Json json = JsonHelper.ParseText("{ \"a\": 1, }", new ParserRules { StrictMode = true });
            Assert.IsTrue(json.HasErrors, "Strict mode should reject a trailing comma in a document");
        }

        [TestMethod]
        public void Read_Strict_TrailingCommaAfterNestedDocument_Errors ()
        {
            Json json = JsonHelper.ParseText("{ \"a\": { \"b\": 1 }, }", new ParserRules { StrictMode = true });
            Assert.IsTrue(json.HasErrors, "Strict mode should reject a trailing comma after a nested document");
        }

        [TestMethod]
        public void Read_Strict_TrailingCommaInArray_Errors ()
        {
            Json json = JsonHelper.ParseText("[ 1, 2, ]", new ParserRules { StrictMode = true });
            Assert.IsTrue(json.HasErrors, "Strict mode should reject a trailing comma in an array");
        }

        [TestMethod]
        public void Read_Strict_TrailingCommaAfterQuotedArrayItem_Errors ()
        {
            Json json = JsonHelper.ParseText("[ \"a\", \"b\", ]", new ParserRules { StrictMode = true });
            Assert.IsTrue(json.HasErrors, "Strict mode should reject a trailing comma after a quoted array item");
        }

        [TestMethod]
        public void Read_Strict_ConfiguredBlockComment_Errors ()
        {
            ParserRules rules = ParserRules.WithDefaultComments();
            rules.StrictMode = true;
            Json json = JsonHelper.ParseText("{ \"a\": 1 /* note */ }", rules);
            Assert.IsTrue(json.HasErrors, "Strict mode should reject a comment even with comment indicators configured");
        }

        [TestMethod]
        public void Read_Strict_ConfiguredLineComment_Errors ()
        {
            ParserRules rules = ParserRules.WithDefaultComments();
            rules.StrictMode = true;
            Json json = JsonHelper.ParseText("{\n\"a\": 1 // note\n}", rules);
            Assert.IsTrue(json.HasErrors, "Strict mode should reject a comment even with comment indicators configured");
        }

        [TestMethod]
        public void Read_Strict_UnconfiguredCommentBeforeQuotedKey_Errors ()
        {
            // With no comment indicators the comment is just stray text, which strict JSON rejects
            //  as surely as a comment.
            Json json = JsonHelper.ParseText("{ \"a\": 1, /* note */ \"b\": 2 }", new ParserRules { StrictMode = true });
            Assert.IsTrue(json.HasErrors, "Strict mode should reject stray text before a key");
        }

        [TestMethod]
        public void Read_Lenient_TrailingCommasAndComments_StillAccepted ()
        {
            Json json = JsonHelper.ParseText("{ \"a\": [1, 2,], /* note */ \"b\": 2, }", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
        }

        // ===============================[ Comments Inside Unquoted Text ]===========================
        // The indexer drops comments from the separator stream, but unquoted keys and values are
        //  sliced from the original text, so a comment sitting inside one must not end up in it.
        [TestMethod]
        public void Read_LineCommentAfterUnquotedValue_NotInValue ()
        {
            Json json = JsonHelper.ParseText("{ count: 42 // the count\n}", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            Assert.AreEqual("42", ((JsonDocument)json.Data).ValueFor("count")?.StringValue);
        }

        [TestMethod]
        public void Read_BlockCommentBeforeUnquotedValue_NotInValue ()
        {
            Json json = JsonHelper.ParseText("{ a: /* note */ 1 }", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            Assert.AreEqual("1", ((JsonDocument)json.Data).ValueFor("a")?.StringValue);
        }

        [TestMethod]
        public void Read_BlockCommentBeforeUnquotedKey_NotInKey ()
        {
            Json json = JsonHelper.ParseText("{ a: 1, /* note */ b: 2 }", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            JsonDocument doc = (JsonDocument)json.Data;
            string[] keys = doc.Select(kvp => kvp.Key).ToArray();
            CollectionAssert.AreEqual(new[] { "a", "b" }, keys, "Keys: " + String.Join(", ", keys));
            Assert.AreEqual("2", doc.ValueFor("b")?.StringValue);
        }

        [TestMethod]
        public void Read_LineCommentAfterUnquotedArrayItem_NotInItem ()
        {
            Json json = JsonHelper.ParseText("[ 1, 2 // the last one\n]", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            JsonArray array = (JsonArray)json.Data;
            Assert.AreEqual(2, array.Count);
            Assert.AreEqual("2", array[1].StringValue);
        }

        [TestMethod]
        public void Read_LineCommentAfterBareValue_NotInValue ()
        {
            Json json = JsonHelper.ParseText("dude // a bare value", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            Assert.AreEqual("dude", json.Data.StringValue);
        }

        [TestMethod]
        public void Read_BlockCommentInsideUnquotedValue_ActsAsWhitespace ()
        {
            // A comment separates the text either side of it, as it would in C or JSON5, rather than
            //  gluing the two halves together.
            Json json = JsonHelper.ParseText("{ a: left/* note */right }", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            Assert.AreEqual("left right", ((JsonDocument)json.Data).ValueFor("a")?.StringValue);
        }

        /// <summary>
        /// A comment marker the caller adds is stripped the same way the default ones are, here a '#' line comment
        /// standing between members and on lines of its own.
        /// </summary>
        [TestMethod]
        public void Read_CustomLineCommentIndicator_StrippedLikeTheDefaults ()
        {
            const string kText = "{\n    #==========\n    # Settings\n    #==========\n    prop : \"Yay\",\n\n    # Common\n    afterComment : true\n}";
            var rules = new ParserRules();
            rules.CommentIndicators.Add(new Tuple<string, string>("#", "\n"));

            Json json = JsonHelper.ParseText(kText, rules);
            AssertNoErrors(json);
            JsonDocument doc = (JsonDocument)json.Data;
            string[] keys = doc.Select(kvp => kvp.Key).ToArray();
            CollectionAssert.AreEqual(new[] { "prop", "afterComment" }, keys, "Keys: " + String.Join(", ", keys));
            Assert.AreEqual("Yay", doc.ValueFor("prop")?.StringValue);
            Assert.AreEqual("true", doc.ValueFor("afterComment")?.StringValue);
        }

        // ===============================[ Keys Inside an Array ]===========================
        // An array holds no keys. A key written in one is read as a document holding that one entry, so none of its text is
        //  lost, and it is reported in lenient mode as well as strict: lenient forgives loose syntax, not broken structure.
        [TestMethod]
        public void Read_Lenient_KeyInsideAnArray_ReadsAsADocumentOfThatEntry ()
        {
            Json json = JsonHelper.ParseText("{ list: [ a: 1, b: \"two\" ] }");

            JsonArray list = (JsonArray)((JsonDocument)json.Data).ValueFor("list");
            Assert.AreEqual(2, list.Count, json.GetErrorReport());

            JsonDocument first = list[0] as JsonDocument;
            Assert.IsNotNull(first, "A key and its unquoted value should read as a document");
            Assert.AreEqual(1, first.Count);
            Assert.AreEqual("1", first.ValueFor("a")?.StringValue);

            JsonDocument second = list[1] as JsonDocument;
            Assert.IsNotNull(second, "A key and its quoted value should read as a document");
            Assert.AreEqual(1, second.Count);
            Assert.AreEqual("two", second.ValueFor("b")?.StringValue);
            Assert.IsTrue(second.ValueFor("b").IsQuoted);
        }

        [TestMethod]
        public void Read_Lenient_QuotedKeyInsideAnArray_ReadsAsADocumentOfThatEntry ()
        {
            Json json = JsonHelper.ParseText("[ \"a\" : 1 ]");

            JsonArray array = (JsonArray)json.Data;
            Assert.AreEqual(1, array.Count, json.GetErrorReport());

            JsonDocument entry = array[0] as JsonDocument;
            Assert.IsNotNull(entry, "A quoted key should read as a document the same as an unquoted one");
            Assert.AreEqual("1", entry.ValueFor("a")?.StringValue);
        }

        [TestMethod]
        public void Read_Lenient_KeyBeforeANestedArray_InsideAnArray_KeepsTheKey ()
        {
            Json json = JsonHelper.ParseText("[ Id: 5, Paragraphs: [ \"x\", \"y\" ] ]");

            JsonArray array = (JsonArray)json.Data;
            Assert.AreEqual(2, array.Count, json.GetErrorReport());

            JsonDocument entry = array[1] as JsonDocument;
            Assert.IsNotNull(entry, "The key in front of the nested array should not be dropped");
            JsonArray paragraphs = entry.ValueFor("Paragraphs") as JsonArray;
            Assert.IsNotNull(paragraphs);
            Assert.AreEqual(2, paragraphs.Count);
            Assert.AreEqual("y", paragraphs[1].StringValue);
        }

        [TestMethod]
        public void Read_Lenient_KeyBeforeANestedDocument_InsideAnArray_KeepsTheKey ()
        {
            Json json = JsonHelper.ParseText("[ Info: { a: 1 } ]");

            JsonArray array = (JsonArray)json.Data;
            Assert.AreEqual(1, array.Count, json.GetErrorReport());

            JsonDocument entry = array[0] as JsonDocument;
            Assert.IsNotNull(entry);
            JsonDocument info = entry.ValueFor("Info") as JsonDocument;
            Assert.IsNotNull(info, "The key in front of the nested document should not be dropped");
            Assert.AreEqual("1", info.ValueFor("a")?.StringValue);
        }

        [TestMethod]
        public void Read_Lenient_KeyInsideAnArray_IsReported_ByName ()
        {
            Json json = JsonHelper.ParseText("[ a: 1 ]");

            Assert.IsTrue(json.HasErrors, "A key inside an array is broken structure, which lenient mode reports");
            StringAssert.Contains(json.GetErrorReport(), "'a'");
        }

        [TestMethod]
        public void Read_Strict_KeyInsideAnArray_IsReported_ByName ()
        {
            Json json = JsonHelper.ParseText("[ \"a\" : 1 ]", new ParserRules { StrictMode = true });

            Assert.IsTrue(json.HasErrors, "Strict mode should reject a key inside an array");
            StringAssert.Contains(json.GetErrorReport(), "'a'");
        }

        [TestMethod]
        public void Read_Lenient_KeyInsideAnArray_ReadingCarriesOnPastTheArray ()
        {
            Json json = JsonHelper.ParseText("{ list: [ a: 1 ], after: 2 }");

            JsonDocument root = (JsonDocument)json.Data;
            Assert.AreEqual(2, root.Count, json.GetErrorReport());
            Assert.AreEqual("2", root.ValueFor("after")?.StringValue);
        }

        [TestMethod]
        public void Read_ColonInsideAQuotedArrayItem_StaysInTheString ()
        {
            Json json = JsonHelper.ParseText("[ \"12:30\", \"a: b\" ]", new ParserRules { StrictMode = true });
            AssertNoErrors(json);

            JsonArray array = (JsonArray)json.Data;
            Assert.AreEqual(2, array.Count);
            Assert.AreEqual("12:30", array[0].StringValue);
            Assert.AreEqual("a: b", array[1].StringValue);
        }

        // ===============================[ Errors-or-Value Contract ]===========================
        [TestMethod]
        public void Read_NullText_ProducesError_NoThrow ()
        {
            Json json = JsonHelper.ParseText((string)null);
            Assert.IsTrue(json.HasErrors);
            Assert.IsNotNull(json);
        }

        [TestMethod]
        public void Read_UnterminatedDocument_ProducesError_NoThrow ()
        {
            Json json = JsonHelper.ParseText("{ a: 1");
            Assert.IsTrue(json.HasErrors);
        }

        [TestMethod]
        public void Read_UnterminatedArray_ProducesError_NoThrow ()
        {
            Json json = JsonHelper.ParseText("[ 1, 2");
            Assert.IsTrue(json.HasErrors);
        }

        // ===============================[ Round-Trip ]===========================
        [TestMethod]
        public void Read_DocumentRoundTrip_StructuralEquality ()
        {
            string input = "{ name: \"AJ\", count: 42, active: true }";
            Json json1 = JsonHelper.ParseText(input);
            AssertNoErrors(json1);

            string serialized = json1.ToString();
            Json json2 = JsonHelper.ParseText(serialized);
            AssertNoErrors(json2);

            JsonDocument d1 = (JsonDocument)json1.Data;
            JsonDocument d2 = (JsonDocument)json2.Data;
            Assert.AreEqual(d1.Count, d2.Count);
            Assert.AreEqual(d1.ValueFor("name").StringValue, d2.ValueFor("name").StringValue);
            Assert.AreEqual(d1.ValueFor("count").StringValue, d2.ValueFor("count").StringValue);
            Assert.AreEqual(d1.ValueFor("active").StringValue, d2.ValueFor("active").StringValue);
        }

        [TestMethod]
        public void Read_NestedDocumentRoundTrip ()
        {
            string input = "{ outer: { inner: \"v\" }, list: [1, 2, 3] }";
            Json json1 = JsonHelper.ParseText(input);
            AssertNoErrors(json1);

            string serialized = json1.ToString();
            Json json2 = JsonHelper.ParseText(serialized);
            AssertNoErrors(json2);

            JsonDocument d2 = (JsonDocument)json2.Data;
            JsonDocument inner = (JsonDocument)d2.ValueFor("outer");
            Assert.AreEqual("v", inner.ValueFor("inner").StringValue);

            JsonArray list = (JsonArray)d2.ValueFor("list");
            Assert.AreEqual(3, list.Count);
        }

        [TestMethod]
        [DataRow("{ \"a\"\n: 5 }", false)]
        [DataRow("{ \"a\"\r\n\r\n\t: 5 }", false)]
        [DataRow("{ \"a\"\n: 5 }", true)]
        public void Read_ANewlineBetweenAKeyAndItsColon_IsJustSpace (string text, bool strict)
        {
            Json json = JsonHelper.ParseText(text, new ParserRules { StrictMode = strict });
            AssertNoErrors(json);
            Assert.AreEqual("5", ((JsonDocument)json.Data).ValueFor("a").StringValue);
        }

        [TestMethod]
        public void Read_ACommentBetweenAKeyAndItsColon_IsJustSpace ()
        {
            Json json = JsonHelper.ParseText("{ \"a\" // the a\n: 5 }", ParserRules.WithDefaultComments());
            AssertNoErrors(json);
            Assert.AreEqual("5", ((JsonDocument)json.Data).ValueFor("a").StringValue);
        }

        [TestMethod]
        public void Read_ANewlineBetweenAKeyAndItsColon_InAnArray_IsStillAKey ()
        {
            Json json = JsonHelper.ParseText("[ \"a\"\n: 5 ]");
            StringAssert.Contains(json.GetErrorReport(), "Key 'a' inside an array");
            Assert.AreEqual("5", ((JsonDocument)((JsonArray)json.Data)[0]).ValueFor("a").StringValue);
        }

        [TestMethod]
        public void Read_AStringOnTheLineBeforeAnUnquotedKey_IsStillAValue ()
        {
            // The comma is missing, which a lenient read forgives. The string must not be taken for the key.
            Json json = JsonHelper.ParseText("{ \"a\": \"x\"\n b: 5 }");
            AssertNoErrors(json);
            JsonDocument document = (JsonDocument)json.Data;
            Assert.AreEqual("x", document.ValueFor("a").StringValue);
            Assert.AreEqual("5", document.ValueFor("b").StringValue);
        }

        // ===============================[ Helpers ]===========================
        private static void AssertNoErrors (Json json)
        {
            Assert.IsNotNull(json);
            Assert.IsFalse(json.HasErrors, "Json parse errors:\n  " + String.Join("\n  ", json.Errors));
            Assert.IsNotNull(json.Data);
        }
    }
}
