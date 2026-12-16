namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// A lone scalar built as the root of a json, with no document or array around it. It writes as the bare json value,
    /// and reads back as the value it was built from.
    /// </summary>
    [TestClass]
    public class JsonScalarRootTests
    {
        private const int kNumber = 5;
        private const string kText = "Lone text";
        private static readonly Guid kId = new Guid("0aa8db63-5d15-4434-8a7a-9abc1a828c2e");
        private static readonly DateTimeOffset kWhen = new DateTimeOffset(2026, 12, 17, 9, 30, 0, TimeSpan.FromHours(-8));

        [TestMethod]
        public void BuildJsonForObject_IntAtTheRoot_WritesTheBareNumber_AndReadsBack ()
        {
            string text = BuildText(kNumber);
            Assert.AreEqual(kNumber.ToString(), text);
            Assert.AreEqual(kNumber, ReadBack<int>(text), text);
        }

        [TestMethod]
        public void BuildJsonForObject_StringAtTheRoot_WritesTheQuotedString_AndReadsBack ()
        {
            string text = BuildText(kText);
            Assert.AreEqual($"\"{kText}\"", text);
            Assert.AreEqual(kText, ReadBack<string>(text), text);
        }

        [TestMethod]
        public void BuildJsonForObject_GuidAtTheRoot_WritesAValue_AndReadsBack ()
        {
            string text = BuildText(kId);
            StringAssert.Contains(text, kId.ToString());
            Assert.AreEqual(kId, ReadBack<Guid>(text), text);
        }

        [TestMethod]
        public void BuildJsonForObject_DateTimeOffsetAtTheRoot_WritesAValue_AndReadsBack ()
        {
            string text = BuildText(kWhen);
            Assert.AreNotEqual(String.Empty, text, "A DateTimeOffset at the root wrote empty text");
            Assert.AreEqual(kWhen, ReadBack<DateTimeOffset>(text), text);
        }

        // ===========================[ Helpers ]===========================
        private static string BuildText (object value)
        {
            Json json = JsonHelper.BuildJsonForObject(value);
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            return json.ToString().Trim();
        }

        private static T ReadBack<T> (string text)
        {
            Json reparsed = JsonHelper.ParseText(text);
            Assert.IsFalse(reparsed.HasErrors, reparsed.GetErrorReport() + "\nText:\n" + text);

            T read = JsonHelper.BuildObjectForJson<T>(reparsed);
            Assert.IsFalse(reparsed.HasErrors, reparsed.GetErrorReport() + "\nText:\n" + text);
            return read;
        }
    }
}
