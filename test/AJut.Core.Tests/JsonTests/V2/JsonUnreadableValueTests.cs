namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.Text;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// One value that can't be read (a renamed enum member, a fraction where a whole number goes) costs only itself: every
    /// other value loads, and the caller is told, through the Json's errors or, when it gave no Json, an exception. The reflection
    /// path and generated serializers are held to the same.
    /// </summary>
    [TestClass]
    public class JsonUnreadableValueTests
    {
        // ===========================[ Test Models ]===========================
        public enum eMode { One, Two, Three }

        public interface IScalars
        {
            eMode Mode { get; }
            int Count { get; }
            int? Maybe { get; }
            string Name { get; }
        }

        public class Scalars : IScalars
        {
            public eMode Mode { get; set; } = eMode.Two;
            public int Count { get; set; } = 7;
            public int? Maybe { get; set; } = 8;
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class ScalarsGen : IScalars
        {
            public eMode Mode { get; set; } = eMode.Two;
            public int Count { get; set; } = 7;
            public int? Maybe { get; set; } = 8;
            public string Name { get; set; }
        }

        // An init-only property makes the generated reader hold every value in a local until the instance is built
        [OptimizeAJson]
        public class ScalarsInitGen : IScalars
        {
            public eMode Mode { get; init; } = eMode.Two;
            public int Count { get; set; } = 7;
            public int? Maybe { get; set; } = 8;
            public string Name { get; set; }
        }

        public class RunTimeTyped
        {
            [JsonRuntimeTypeEval] public object Payload { get; set; } = "unset";
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class RunTimeTypedGen
        {
            [JsonRuntimeTypeEval] public object Payload { get; set; } = "unset";
            public string Name { get; set; }
        }

        public class Collections
        {
            public List<int> Numbers { get; set; }
            public eMode[] Modes { get; set; }
            public List<int?> Maybes { get; set; }
            public HashSet<int> Set { get; set; }
            public Dictionary<string, int> Scores { get; set; }
            public Dictionary<eMode, int> ByMode { get; set; }
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class CollectionsGen
        {
            public List<int> Numbers { get; set; }
            public eMode[] Modes { get; set; }
            public List<int?> Maybes { get; set; }
            public HashSet<int> Set { get; set; }
            public Dictionary<string, int> Scores { get; set; }
            public Dictionary<eMode, int> ByMode { get; set; }
            public string Name { get; set; }
        }

        public class ObjectValues
        {
            public Dictionary<string, object> Values { get; set; }
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class ObjectValuesGen
        {
            public Dictionary<string, object> Values { get; set; }
            public string Name { get; set; }
        }

        public class Routed
        {
            [AJsonConstructor]
            public Routed (string name, int size = 5)
            {
                this.Name = name;
                this.Size = size;
            }

            public string Name { get; }
            public int Size { get; }
        }

        [OptimizeAJson]
        public class RoutedGen
        {
            [AJsonConstructor]
            public RoutedGen (string name, int size = 5)
            {
                this.Name = name;
                this.Size = size;
            }

            public string Name { get; }
            public int Size { get; }
        }

        [JsonPropertyAsSelf("Inner")]
        public class NumberId { public int Inner { get; set; } }

        public class NumberIdHolder
        {
            public NumberId Id { get; set; }
            public string Name { get; set; }
        }

        public class Temperature { public double Degrees { get; set; } }

        public class TemperatureHolder
        {
            public Temperature Outside { get; set; }
            public string Name { get; set; }
        }

        [AJut.TypeManagement.TypeId("unreadable-value-tests-typed")]
        public class TypedRoot
        {
            public int Count { get; set; }
            public string Name { get; set; }
        }

        // ===========================[ Members ]===========================
        [TestMethod]
        [DataRow(typeof(Scalars), "Mode", "\"Gone\"", DisplayName = "an enum member that no longer exists, by reflection")]
        [DataRow(typeof(Scalars), "Count", "1.5", DisplayName = "a fraction into an int, by reflection")]
        [DataRow(typeof(Scalars), "Count", "1.0", DisplayName = "a whole number written with a fraction into an int, by reflection")]
        [DataRow(typeof(Scalars), "Count", "1e3", DisplayName = "an exponent into an int, by reflection")]
        [DataRow(typeof(Scalars), "Count", "99999999999", DisplayName = "a number past an int's range, by reflection")]
        [DataRow(typeof(Scalars), "Count", "\"\"", DisplayName = "empty text into an int, by reflection")]
        [DataRow(typeof(Scalars), "Maybe", "1.5", DisplayName = "a fraction into a nullable int, by reflection")]
        [DataRow(typeof(ScalarsGen), "Mode", "\"Gone\"", DisplayName = "an enum member that no longer exists, generated")]
        [DataRow(typeof(ScalarsGen), "Count", "1.5", DisplayName = "a fraction into an int, generated")]
        [DataRow(typeof(ScalarsGen), "Maybe", "1.5", DisplayName = "a fraction into a nullable int, generated")]
        [DataRow(typeof(ScalarsInitGen), "Mode", "\"Gone\"", DisplayName = "an enum member that no longer exists, generated init-only")]
        [DataRow(typeof(ScalarsInitGen), "Count", "1.5", DisplayName = "a fraction into an int, generated init-only")]
        public void OneUnreadableMember_KeepsItsStartingValue_AndTheRestLoads (Type type, string key, string unreadable)
        {
            string mode = key == "Mode" ? unreadable : "\"Three\"";
            string count = key == "Count" ? unreadable : "1";
            string maybe = key == "Maybe" ? unreadable : "2";
            Json json = JsonHelper.ParseText($"{{ \"Mode\": {mode}, \"Count\": {count}, \"Maybe\": {maybe}, \"Name\": \"kept\" }}");

            IScalars read = (IScalars)JsonHelper.BuildObjectForJson(type, json);

            Assert.IsTrue(json.HasErrors, "the caller is told");
            StringAssert.Contains(json.GetErrorReport(), $"'{unreadable.Trim('"')}'");
            Assert.AreEqual("kept", read.Name);
            Assert.AreEqual(key == "Mode" ? eMode.Two : eMode.Three, read.Mode);
            Assert.AreEqual(key == "Count" ? 7 : 1, read.Count);
            Assert.AreEqual(key == "Maybe" ? 8 : 2, read.Maybe);
        }

        [TestMethod]
        [DataRow(typeof(Scalars), DisplayName = "by reflection")]
        [DataRow(typeof(ScalarsGen), DisplayName = "generated")]
        public void ArrayWhereANumberGoes_IsReported_AndTheRestLoads (Type type)
        {
            Json json = JsonHelper.ParseText("{ \"Count\": [ 1 ], \"Name\": \"kept\" }");
            IScalars read = (IScalars)JsonHelper.BuildObjectForJson(type, json);
            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual("kept", read.Name);
        }

        [TestMethod]
        [DataRow(typeof(RunTimeTyped), DisplayName = "by reflection")]
        [DataRow(typeof(RunTimeTypedGen), DisplayName = "generated")]
        public void UnreadableEnum_InARunTimeTypedValue_IsReported_AndTheRestLoads (Type type)
        {
            JsonHelper.RegisterTypeId<eMode>("unreadable-value-tests-mode");
            Json json = JsonHelper.ParseText("{ \"Payload\": { \"__type\": \"unreadable-value-tests-mode\", \"__value\": \"Gone\" }, \"Name\": \"kept\" }");

            object read = JsonHelper.BuildObjectForJson(type, json);

            Assert.IsTrue(json.HasErrors, "the caller is told");
            StringAssert.Contains(json.GetErrorReport(), "'Gone'");
            Assert.AreEqual("kept", type.GetProperty("Name").GetValue(read));
            Assert.AreEqual("unset", type.GetProperty("Payload").GetValue(read));
        }

        [TestMethod]
        public void UnreadableConstructorArgument_TakesItsMissingKeyValue_AndTheRestLoads ()
        {
            const string kText = "{ \"Name\": \"kept\", \"Size\": 1.5 }";
            Json forReflection = JsonHelper.ParseText(kText);
            Routed routed = JsonHelper.BuildObjectForJson<Routed>(forReflection);
            Assert.IsTrue(forReflection.HasErrors);
            Assert.AreEqual("kept", routed.Name);
            Assert.AreEqual(5, routed.Size);

            Json forGenerated = JsonHelper.ParseText(kText);
            RoutedGen routedGen = JsonHelper.BuildObjectForJson<RoutedGen>(forGenerated);
            Assert.IsTrue(forGenerated.HasErrors);
            Assert.AreEqual("kept", routedGen.Name);
            Assert.AreEqual(5, routedGen.Size);
        }

        [TestMethod]
        public void UnreadableElevatedValue_IsReported_AndTheRestLoads ()
        {
            Json json = JsonHelper.ParseText("{ \"Id\": \"not a number\", \"Name\": \"kept\" }");
            NumberIdHolder read = JsonHelper.BuildObjectForJson<NumberIdHolder>(json);
            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual("kept", read.Name);
        }

        [TestMethod]
        public void ParserRegisteredByTheApp_ThatThrows_IsReported_AndTheRestLoads ()
        {
            StringParser parser = new StringParser();
            parser.Register(text => text.EndsWith("C") ? new Temperature() : throw new InvalidOperationException("no unit"));
            Json json = JsonHelper.ParseText("{ \"Outside\": \"twenty\", \"Name\": \"kept\" }");

            TemperatureHolder read = JsonHelper.BuildObjectForJson<TemperatureHolder>(json, new JsonInterpreterSettings(parser));

            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual("kept", read.Name);
        }

        // ===========================[ Collections ]===========================
        [TestMethod]
        [DataRow(typeof(Collections), DisplayName = "by reflection")]
        [DataRow(typeof(CollectionsGen), DisplayName = "generated")]
        public void UnreadableItems_HoldTheirPlace_AndTheRestLoads (Type type)
        {
            Json json = JsonHelper.ParseText(@"{
                ""Numbers"": [ 1, 2.5, [ 9 ], 3 ],
                ""Modes"": [ ""Three"", ""Gone"", ""Two"" ],
                ""Maybes"": [ 4, ""x"", 5 ],
                ""Set"": [ 6, 7.5 ],
                ""Scores"": { ""low"": 1.5, ""high"": 9 },
                ""Name"": ""kept""
            }");

            object read = JsonHelper.BuildObjectForJson(type, json);

            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual("kept", _Get("Name"));
            CollectionAssert.AreEqual(new[] { 1, 0, 0, 3 }, (List<int>)_Get("Numbers"));
            CollectionAssert.AreEqual(new[] { eMode.Three, eMode.One, eMode.Two }, (eMode[])_Get("Modes"));
            CollectionAssert.AreEqual(new int?[] { 4, null, 5 }, (List<int?>)_Get("Maybes"));

            // A set has no places to hold, so an item that can't be read is left out of it
            CollectionAssert.AreEqual(new[] { 6 }, ((HashSet<int>)_Get("Set")).ToArray());

            Dictionary<string, int> scores = (Dictionary<string, int>)_Get("Scores");
            Assert.AreEqual(0, scores["low"]);
            Assert.AreEqual(9, scores["high"]);

            object _Get (string _name) => type.GetProperty(_name).GetValue(read);
        }

        [TestMethod]
        [DataRow(typeof(Collections), false, DisplayName = "a document of entries, by reflection")]
        [DataRow(typeof(CollectionsGen), false, DisplayName = "a document of entries, generated")]
        [DataRow(typeof(Collections), true, DisplayName = "Key and Value pairs, by reflection")]
        [DataRow(typeof(CollectionsGen), true, DisplayName = "Key and Value pairs, generated")]
        public void UnreadableKeys_NeverReplaceAGoodEntry (Type type, bool asPairs)
        {
            // The enum's default is One, so a key read as its default would land on the good entry
            string byMode = asPairs
                ? "[ { \"Key\": \"One\", \"Value\": 1 }, { \"Key\": \"Gone\", \"Value\": 2 }, { \"Key\": \"Lost\", \"Value\": 3 } ]"
                : "{ \"One\": 1, \"Gone\": 2, \"Lost\": 3 }";
            Json json = JsonHelper.ParseText($"{{ \"ByMode\": {byMode}, \"Name\": \"kept\" }}");

            object read = JsonHelper.BuildObjectForJson(type, json);

            Assert.IsTrue(json.HasErrors);
            StringAssert.Contains(json.GetErrorReport(), "'Gone'");
            StringAssert.Contains(json.GetErrorReport(), "'Lost'");
            Assert.AreEqual("kept", type.GetProperty("Name").GetValue(read));
            Dictionary<eMode, int> modes = (Dictionary<eMode, int>)type.GetProperty("ByMode").GetValue(read);
            Assert.AreEqual(1, modes.Count);
            Assert.AreEqual(1, modes[eMode.One]);
        }

        [TestMethod]
        [DataRow(typeof(ObjectValues), DisplayName = "by reflection")]
        [DataRow(typeof(ObjectValuesGen), DisplayName = "generated")]
        public void UnreadableEnum_InADictionaryOfRunTimeTypedValues_IsReported_AndTheRestLoads (Type type)
        {
            JsonHelper.RegisterTypeId<eMode>("unreadable-value-tests-mode");
            Json json = JsonHelper.ParseText(@"{
                ""Values"": [
                    { ""__value-type"": ""unreadable-value-tests-mode"", ""Key"": ""good"", ""Value"": ""Two"" },
                    { ""__value-type"": ""unreadable-value-tests-mode"", ""Key"": ""bad"", ""Value"": ""Gone"" }
                ],
                ""Name"": ""kept""
            }");

            object read = JsonHelper.BuildObjectForJson(type, json);

            StringAssert.Contains(json.GetErrorReport(), "'Gone'");
            Assert.AreEqual("kept", type.GetProperty("Name").GetValue(read));
            Dictionary<string, object> values = (Dictionary<string, object>)type.GetProperty("Values").GetValue(read);
            Assert.AreEqual(eMode.Two, values["good"]);
            Assert.IsTrue(values.ContainsKey("bad"));
            Assert.IsNull(values["bad"]);
        }

        [TestMethod]
        public void PairsWithARepeatedOrMissingKey_AreReported_AndTheRestLoads ()
        {
            Json json = JsonHelper.ParseText(@"{
                ""Values"": [
                    { ""Key"": ""twice"", ""Value"": 1 },
                    { ""Key"": ""twice"", ""Value"": 2 },
                    { ""Value"": 3 },
                    { ""Key"": ""once"", ""Value"": 4 }
                ],
                ""Name"": ""kept""
            }");

            ObjectValues read = JsonHelper.BuildObjectForJson<ObjectValues>(json);

            Assert.IsTrue(json.HasErrors);
            StringAssert.Contains(json.GetErrorReport(), "'twice'");
            Assert.AreEqual("kept", read.Name);
            Assert.AreEqual(2, read.Values.Count);
            Assert.AreEqual(2L, read.Values["twice"]);
            Assert.AreEqual(4L, read.Values["once"]);
        }

        // ===========================[ How the caller is told ]===========================
        [TestMethod]
        public void SameJson_ReadAgainAfterAnUnreadableValue_StillReads ()
        {
            // An app that reads a file as its newest type first, sees errors, and tries an older type
            Json json = JsonHelper.ParseText("{ \"Mode\": \"Gone\", \"Name\": \"kept\" }");
            JsonHelper.BuildObjectForJson<Scalars>(json);
            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual("kept", JsonHelper.BuildObjectForJson<TypedRoot>(json)?.Name);
        }

        [TestMethod]
        public void TypedJson_ReportsAnUnreadableValueOnItsJson ()
        {
            JsonHelper.RegisterTypeId<TypedRoot>("unreadable-value-tests-typed");
            Json json = JsonHelper.ParseText("{ \"__type\": \"unreadable-value-tests-typed\", \"Count\": 1.5, \"Name\": \"kept\" }");
            TypedRoot read = (TypedRoot)JsonHelper.BuildObjectForTypedJson(json);
            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual("kept", read.Name);
        }

        [TestMethod]
        public void FillOutExisting_GivenItsJson_FillsEveryGoodValue_AndReportsEachBadOne ()
        {
            Json json = JsonHelper.ParseText("{ \"Mode\": \"Gone\", \"Count\": 1.5, \"Maybe\": 3, \"Name\": \"new\" }");
            Scalars existing = new Scalars { Mode = eMode.Three, Count = 12, Name = "old" };
            object target = existing;

            JsonHelper.FillOutObjectWithJson(ref target, typeof(Scalars), json);

            StringAssert.Contains(json.GetErrorReport(), "'Gone'");
            StringAssert.Contains(json.GetErrorReport(), "'1.5'");
            Assert.AreSame(existing, target);
            Assert.AreEqual("new", existing.Name);
            Assert.AreEqual(3, existing.Maybe);
            Assert.AreEqual(eMode.Three, existing.Mode, "what was there stays");
            Assert.AreEqual(12, existing.Count, "what was there stays");
        }

        [TestMethod]
        public void FillOutExisting_GivenJsonThatDidNotParse_LeavesItAsItWas ()
        {
            Json json = JsonHelper.ParseText(null);
            Scalars existing = new Scalars { Name = "old" };
            object target = existing;

            JsonHelper.FillOutObjectWithJson(ref target, typeof(Scalars), json);

            Assert.IsTrue(json.HasErrors);
            Assert.AreSame(existing, target);
            Assert.AreEqual("old", existing.Name);
        }

        [TestMethod]
        public void FillOutExisting_WithNoJsonToReportTo_FillsEveryGoodValue_ThenThrowsNamingEachBadOne ()
        {
            Json json = JsonHelper.ParseText("{ \"Mode\": \"Gone\", \"Count\": 1.5, \"Maybe\": 3, \"Name\": \"new\" }");
            Scalars existing = new Scalars { Mode = eMode.Three, Count = 12, Name = "old" };
            object target = existing;

            FormatException thrown = Assert.ThrowsExactly<FormatException>(() => JsonHelper.FillOutObjectWithJson(ref target, typeof(Scalars), json.Data));

            StringAssert.Contains(thrown.Message, "'Gone'");
            StringAssert.Contains(thrown.Message, "'1.5'");
            Assert.AreSame(existing, target);
            Assert.AreEqual("new", existing.Name);
            Assert.AreEqual(3, existing.Maybe);
            Assert.AreEqual(eMode.Three, existing.Mode, "what was there stays");
            Assert.AreEqual(12, existing.Count, "what was there stays");
        }

        [TestMethod]
        [DataRow(typeof(Scalars), DisplayName = "by reflection")]
        [DataRow(typeof(ScalarsGen), DisplayName = "generated")]
        public void BuildFromAJsonValue_WithNoJsonToReportTo_ThrowsNamingEachBadValue (Type type)
        {
            Json json = JsonHelper.ParseText("{ \"Mode\": \"Gone\", \"Count\": 1.5 }");
            FormatException thrown = Assert.ThrowsExactly<FormatException>(() => JsonHelper.BuildObjectForJson(type, json.Data));
            StringAssert.Contains(thrown.Message, "'Gone'");
            StringAssert.Contains(thrown.Message, "'1.5'");
        }

        [TestMethod]
        public void BuildListFromAJsonArray_WithNoJsonToReportTo_ThrowsNamingEachBadValue ()
        {
            Json json = JsonHelper.ParseText("[ 1, 2.5, \"x\" ]");
            FormatException thrown = Assert.ThrowsExactly<FormatException>(() => JsonHelper.BuildObjectListForJson<int>((JsonArray)json.Data));
            StringAssert.Contains(thrown.Message, "'2.5'");
            StringAssert.Contains(thrown.Message, "'x'");
        }
    }
}
