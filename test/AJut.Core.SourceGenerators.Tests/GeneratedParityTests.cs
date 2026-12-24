namespace AJut.Text.AJson.SourceGenerators.Tests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using AJut.Text.AJson;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The generated serializers have to write and read exactly what the reflection path does, since a consumer can opt a type
    /// in or out at any time and has data on disk and on the wire from both. Each test compiles one fixture twice, once with the
    /// generator and once without, fills both instances the same way, and compares the json they write and what they read back.
    /// </summary>
    [TestClass]
    public class GeneratedParityTests
    {
        private const string kTypeIdKey = "__type";

        private const string kFixture = @"
using System;
using System.Collections.Generic;
using AJut.Text.AJson;
namespace ParityNs
{
    public enum eMood { Calm, Busy, Loud }

    public class Inner
    {
        public string Tag { get; set; }
        public int Weight { get; set; }
    }

    [OptimizeAJson]
    public class Everything
    {
        public int Count { get; set; }
        public string Name { get; set; }
        public bool Active { get; set; }
        public double Ratio { get; set; }
        public eMood Mood { get; set; }
        public int? MaybeSet { get; set; }
        public int? MaybeNull { get; set; }
        public eMood? MaybeMood { get; set; }
        public DateTime When { get; set; }
        public Guid Id { get; set; }
        public List<string> Tags { get; set; }
        public Dictionary<string, int> Scores { get; set; }
        public Inner Child { get; set; }
        [JsonPropertyAlias(""renamed"")] public string Aliased { get; set; }
        [JsonOmitIfDefault] public int OmittedWhenZero { get; set; }
        [JsonOmitIfDefault(5)] public int OmittedWhenFive { get; set; }
        [JsonOmitIfDefault(5)] public int KeptWhenNotFive { get; set; }
        [JsonPropertyAlias(""both"")] [JsonOmitIfDefault(3)] public int AliasedAndOmitted { get; set; }
        [JsonPropertyAlias(""bothKept"")] [JsonOmitIfDefault(3)] public int AliasedAndKept { get; set; }
        [JsonOmitIfDefault(2.5)] public float FloatAtDoubleOmitValue { get; set; }
        [JsonOmitIfDefault(2.5)] public decimal DecimalAtDoubleOmitValue { get; set; }
        [JsonRuntimeTypeEval] public object BoxedNumber { get; set; }
        [JsonRuntimeTypeEval] public object BoxedText { get; set; }
        [JsonIgnore] public string Ignored { get; set; }
        public int InitOnly { get; init; }
    }

    [OptimizeAJson]
    [JsonPropertyAsSelf(""Value"")]
    public class Elevated { public int Value { get; set; } }

    [OptimizeAJson]
    public class ElevatedHolder { public Elevated Lifted { get; set; } }
}";

        // Types built through a constructor route, and types with init-only properties, which the generated reader sets through
        //  UnsafeAccessors and the reflection path through PropertyInfo.SetValue
        private const string kRouteFixture = @"
using AJut.Text.AJson;
namespace ParityRouteNs
{
    public enum eMode { Calm, Busy, Loud }

    [OptimizeAJson]
    public class Routed
    {
        [AJsonConstructor]
        public Routed (string name, int size, eMode mode, int declared = 7)
        {
            Name = name;
            Size = size;
            Mode = mode;
            Declared = declared;
        }

        public string Name { get; }
        [JsonPropertyAlias(""sz"")] public int Size { get; }
        [JsonOmitIfDefault(eMode.Busy)] public eMode Mode { get; }
        [JsonOmitIfDefault] public int Declared { get; }
        public string Label { get; init; } = ""unset"";
        public double Ratio { get; set; }
    }

    [OptimizeAJson]
    public record PositionalPair (int Left, string Right)
    {
        public string Note { get; init; } = ""unset"";
    }

    [OptimizeAJson]
    public struct InitStruct
    {
        public int X { get; init; }
        public string Label { get; init; }
    }

    [OptimizeAJson]
    public class RouteHolder
    {
        public Routed First { get; set; }
        public PositionalPair Second { get; set; }
        public InitStruct Third { get; set; }
    }
}";

        // A dictionary whose keys are each one value is written as a document of its entries, and any other as an array of Key and
        //  Value documents, which is also what a key matching one of AJson's own markers, or a KeyValuePair type id asked for,
        //  makes of a dictionary of string keys
        private const string kDictionaryFixture = @"
using System.Collections.Generic;
using AJut.Text.AJson;
namespace ParityDictionaryNs
{
    public enum eShade { Light, Dark }

    public struct Cell
    {
        public int Row { get; set; }
        public int Column { get; set; }
    }

    [OptimizeAJson]
    public class Dictionaries
    {
        public Dictionary<Cell, string> ByCell { get; set; }
        public Dictionary<string, Cell> ByName { get; set; }
        public SortedDictionary<int, eShade> ByNumber { get; set; }
        public Dictionary<string, int> WithMarkerKey { get; set; }
        public IDictionary<Cell, int> ThroughInterface { get; set; }
        public IReadOnlyDictionary<Cell, int> ReadOnlyView { get; set; }
        public Dictionary<Cell, int> GetOnly { get; } = new Dictionary<Cell, int>();
        public Dictionary<Cell, int> LeftNull { get; set; }
    }
}";

        [TestMethod]
        public void Generated_Dictionaries_WriteAndReadTheSameTextAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kDictionaryFixture, "Parity_Generated_Dictionaries");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kDictionaryFixture, "Parity_Reflection_Dictionaries");

            object fromGenerated = _BuildDictionaries(generated);
            object fromReflection = _BuildDictionaries(reflection);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");

            JsonBuilderSettings withPairTypeIds = new JsonBuilderSettings
            {
                KeyValuePairKeyTypeIdToWrite = eTypeIdInfo.SystemTypeName,
                KeyValuePairValueTypeIdToWrite = eTypeIdInfo.SystemTypeName,
            };

            foreach (JsonBuilderSettings settings in new[] { new JsonBuilderSettings(), withPairTypeIds })
            {
                string reflectionText = JsonHelper.BuildJsonForObject(fromReflection, settings).ToString();
                Assert.AreEqual(reflectionText, JsonHelper.BuildJsonForObject(fromGenerated, settings).ToString());

                // Each reads the reflection path's text back into something that writes the same text again
                foreach (object source in new[] { fromGenerated, fromReflection })
                {
                    Json reparsed = JsonHelper.ParseText(reflectionText);
                    object readBack = JsonHelper.BuildObjectForJson(source.GetType(), reparsed);
                    Assert.IsFalse(reparsed.HasErrors, reparsed.GetErrorReport());
                    Assert.AreEqual(reflectionText, JsonHelper.BuildJsonForObject(readBack, settings).ToString(), $"Read back by {source.GetType().Assembly.GetName().Name}");
                }
            }

            static object _BuildDictionaries (Assembly _fixture)
            {
                Type cellType = _fixture.GetType("ParityDictionaryNs.Cell", throwOnError: true)!;
                Type shadeType = _fixture.GetType("ParityDictionaryNs.eShade", throwOnError: true)!;
                object _Cell (int _row, int _column)
                {
                    object cell = Activator.CreateInstance(cellType)!;
                    SetProperty(cell, "Row", _row);
                    SetProperty(cell, "Column", _column);
                    return cell;
                }

                IDictionary _MakeDictionary (Type _definition, Type _key, Type _value, params object[] _keysAndValues)
                {
                    IDictionary dictionary = (IDictionary)Activator.CreateInstance(_definition.MakeGenericType(_key, _value))!;
                    for (int index = 0; index < _keysAndValues.Length; index += 2)
                    {
                        dictionary.Add(_keysAndValues[index], _keysAndValues[index + 1]);
                    }

                    return dictionary;
                }

                object dictionaries = Activator.CreateInstance(_fixture.GetType("ParityDictionaryNs.Dictionaries", throwOnError: true)!)!;
                SetProperty(dictionaries, "ByCell", _MakeDictionary(typeof(Dictionary<,>), cellType, typeof(string), _Cell(1, 2), "one-two", _Cell(3, 4), "three-four"));
                SetProperty(dictionaries, "ByName", _MakeDictionary(typeof(Dictionary<,>), typeof(string), cellType, "first", _Cell(5, 6)));
                SetProperty(dictionaries, "ByNumber", _MakeDictionary(typeof(SortedDictionary<,>), typeof(int), shadeType, 2, Enum.ToObject(shadeType, 1), 1, Enum.ToObject(shadeType, 0)));
                SetProperty(dictionaries, "WithMarkerKey", new Dictionary<string, int> { { "__type", 1 }, { "plain", 2 } });
                SetProperty(dictionaries, "ThroughInterface", _MakeDictionary(typeof(Dictionary<,>), cellType, typeof(int), _Cell(7, 8), 78));
                SetProperty(dictionaries, "ReadOnlyView", _MakeDictionary(typeof(Dictionary<,>), cellType, typeof(int), _Cell(9, 10), 910));
                IDictionary getOnly = (IDictionary)dictionaries.GetType().GetProperty("GetOnly")!.GetValue(dictionaries)!;
                getOnly.Add(_Cell(11, 12), 1112);
                return dictionaries;
            }
        }

        [TestMethod]
        public void Generated_WritesAndReadsTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kFixture, "Parity_Generated_Everything");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kFixture, "Parity_Reflection_Everything");

            object fromGenerated = _BuildEverything(generated);
            object fromReflection = _BuildEverything(reflection);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");
            Assert.IsFalse(AJsonGeneratedDispatch.TryGet(fromReflection.GetType(), out _), "the reflection fixture has no generated serializer");

            AssertSameJsonAndReadBack(fromGenerated, fromReflection);

            static object _BuildEverything (Assembly _fixture)
            {
                Type everythingType = _fixture.GetType("ParityNs.Everything", throwOnError: true)!;
                Type moodType = _fixture.GetType("ParityNs.eMood", throwOnError: true)!;
                object inner = Activator.CreateInstance(_fixture.GetType("ParityNs.Inner", throwOnError: true)!)!;
                SetProperty(inner, "Tag", "child");
                SetProperty(inner, "Weight", 12);

                object everything = Activator.CreateInstance(everythingType)!;
                SetProperty(everything, "Count", 3);
                SetProperty(everything, "Name", "everything");
                SetProperty(everything, "Active", true);
                SetProperty(everything, "Ratio", 0.125);
                SetProperty(everything, "Mood", Enum.ToObject(moodType, 1));
                SetProperty(everything, "MaybeSet", 8);
                SetProperty(everything, "MaybeNull", null);
                SetProperty(everything, "MaybeMood", Enum.ToObject(moodType, 2));
                SetProperty(everything, "When", new DateTime(2026, 10, 5, 4, 30, 15, DateTimeKind.Utc));
                SetProperty(everything, "Id", new Guid("6f1c2d3e-4b5a-4c6d-8e7f-9a0b1c2d3e4f"));
                SetProperty(everything, "Tags", new List<string> { "a", "b" });
                SetProperty(everything, "Scores", new Dictionary<string, int> { { "x", 1 }, { "y", 2 } });
                SetProperty(everything, "Child", inner);
                SetProperty(everything, "Aliased", "under another key");
                SetProperty(everything, "OmittedWhenZero", 0);
                SetProperty(everything, "OmittedWhenFive", 5);
                SetProperty(everything, "KeptWhenNotFive", 6);
                SetProperty(everything, "AliasedAndOmitted", 3);
                SetProperty(everything, "AliasedAndKept", 4);
                SetProperty(everything, "FloatAtDoubleOmitValue", 2.5f);
                SetProperty(everything, "DecimalAtDoubleOmitValue", 2.5m);
                SetProperty(everything, "BoxedNumber", 42);
                SetProperty(everything, "BoxedText", "boxed");
                SetProperty(everything, "Ignored", "never written");
                SetProperty(everything, "InitOnly", 99);
                return everything;
            }
        }

        [TestMethod]
        public void Generated_PropertyAsSelf_WritesAndReadsTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kFixture, "Parity_Generated_AsSelf");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kFixture, "Parity_Reflection_AsSelf");

            AssertSameJsonAndReadBack(_BuildHolder(generated), _BuildHolder(reflection));

            static object _BuildHolder (Assembly _fixture)
            {
                object elevated = Activator.CreateInstance(_fixture.GetType("ParityNs.Elevated", throwOnError: true)!)!;
                SetProperty(elevated, "Value", 17);
                object holder = Activator.CreateInstance(_fixture.GetType("ParityNs.ElevatedHolder", throwOnError: true)!)!;
                SetProperty(holder, "Lifted", elevated);
                return holder;
            }
        }

        [TestMethod]
        public void Generated_ConstructorRouteAndInitOnly_WritesAndReadsTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kRouteFixture, "Parity_Generated_Route");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kRouteFixture, "Parity_Reflection_Route");

            object fromGenerated = _BuildHolder(generated);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");
            object readBack = AssertSameJsonAndReadBack(fromGenerated, _BuildHolder(reflection));

            object first = readBack.GetType().GetProperty("First")!.GetValue(readBack)!;
            Assert.AreEqual(0, first.GetType().GetProperty("Declared")!.GetValue(first), "zero comes back as zero, not the declared default of 7");

            static object _BuildHolder (Assembly _fixture)
            {
                // Mode sits at its omit value and Declared at zero, so the writer leaves both out and they read back through the
                //  missing-key rule: Mode as its omit value, and Declared, whose [JsonOmitIfDefault] is bare, as the type's default
                //  rather than the parameter's declared default of 7.
                Type modeType = _fixture.GetType("ParityRouteNs.eMode", throwOnError: true)!;
                object routed = Activator.CreateInstance(_fixture.GetType("ParityRouteNs.Routed", throwOnError: true)!, "routed", 12, Enum.ToObject(modeType, 1), 0)!;
                SetProperty(routed, "Label", "labeled");
                SetProperty(routed, "Ratio", 0.75);

                object pair = Activator.CreateInstance(_fixture.GetType("ParityRouteNs.PositionalPair", throwOnError: true)!, 4, "four")!;
                SetProperty(pair, "Note", "noted");

                object initStruct = Activator.CreateInstance(_fixture.GetType("ParityRouteNs.InitStruct", throwOnError: true)!)!;
                SetProperty(initStruct, "X", 9);
                SetProperty(initStruct, "Label", "nine");

                object holder = Activator.CreateInstance(_fixture.GetType("ParityRouteNs.RouteHolder", throwOnError: true)!)!;
                SetProperty(holder, "First", routed);
                SetProperty(holder, "Second", pair);
                SetProperty(holder, "Third", initStruct);
                return holder;
            }
        }

        [TestMethod]
        public void Generated_ConstructorRouteAndInitOnly_MissingKeysReadTheSameAsReflection ()
        {
            // Keys left out of hand-written json: constructor parameters take their missing-key values, and init-only and settable
            //  properties stay as construction left them
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kRouteFixture, "Parity_Generated_RouteMissing");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kRouteFixture, "Parity_Reflection_RouteMissing");
            const string kSparse = "{ \"First\": { \"Name\": \"sparse\" }, \"Second\": { \"Right\": \"right only\" }, \"Third\": { \"Label\": \"label only\" } }";

            Type generatedType = generated.GetType("ParityRouteNs.RouteHolder", throwOnError: true)!;
            Type reflectionType = reflection.GetType("ParityRouteNs.RouteHolder", throwOnError: true)!;
            Json forGenerated = JsonHelper.ParseText(kSparse);
            Json forReflection = JsonHelper.ParseText(kSparse);
            object generatedRead = JsonHelper.BuildObjectForJson(generatedType, forGenerated);
            object reflectionRead = JsonHelper.BuildObjectForJson(reflectionType, forReflection);
            Assert.IsFalse(forGenerated.HasErrors, forGenerated.GetErrorReport());
            Assert.IsFalse(forReflection.HasErrors, forReflection.GetErrorReport());

            AssertSameValue(reflectionRead, generatedRead, "$");
        }

        private const string kGenericBaseFixture = @"
using AJut.Text.AJson;
namespace ParityGenericNs
{
    public class Box<T>
    {
        public T Value { get; init; }
        public string Label { get; init; } = ""unset"";
    }

    [OptimizeAJson]
    public class IntBox : Box<int> { public int Count { get; set; } }
}";

        [TestMethod]
        public void Generated_InitOnlyFromAGenericBase_WritesAndReadsTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kGenericBaseFixture, "Parity_Generated_GenericBase");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kGenericBaseFixture, "Parity_Reflection_GenericBase");

            object fromGenerated = _BuildBox(generated);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");
            object readBack = AssertSameJsonAndReadBack(fromGenerated, _BuildBox(reflection));

            Assert.AreEqual(12, readBack.GetType().GetProperty("Value")!.GetValue(readBack));

            static object _BuildBox (Assembly _fixture)
            {
                object box = Activator.CreateInstance(_fixture.GetType("ParityGenericNs.IntBox", throwOnError: true)!)!;
                SetProperty(box, "Value", 12);
                SetProperty(box, "Label", "labeled");
                SetProperty(box, "Count", 2);
                return box;
            }
        }

        private const string kOmittedNullableFixture = @"
using AJut.Text.AJson;
namespace ParityNullableNs
{
    [OptimizeAJson]
    public class Nullables
    {
        [JsonOmitIfDefault] public int? MaybeZero { get; set; }
        [JsonOmitIfDefault] public bool? MaybeFalse { get; set; }
        [JsonOmitIfDefault] public int? MaybeNull { get; set; }
        [JsonOmitIfDefault(3)] public int? MaybeThree { get; set; }
    }
}";

        [TestMethod]
        public void Generated_OmittedNullables_WriteAndReadTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kOmittedNullableFixture, "Parity_Generated_Nullables");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kOmittedNullableFixture, "Parity_Reflection_Nullables");

            object fromGenerated = _BuildNullables(generated);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");

            object readBack = AssertSameJsonAndReadBack(fromGenerated, _BuildNullables(reflection));
            Assert.AreEqual(0, readBack.GetType().GetProperty("MaybeZero")!.GetValue(readBack), "zero is a value, not a missing one");
            Assert.AreEqual(false, readBack.GetType().GetProperty("MaybeFalse")!.GetValue(readBack), "false is a value, not a missing one");

            static object _BuildNullables (Assembly _fixture)
            {
                object nullables = Activator.CreateInstance(_fixture.GetType("ParityNullableNs.Nullables", throwOnError: true)!)!;
                SetProperty(nullables, "MaybeZero", 0);
                SetProperty(nullables, "MaybeFalse", false);
                SetProperty(nullables, "MaybeNull", null);
                SetProperty(nullables, "MaybeThree", 3);
                return nullables;
            }
        }

        // Every member here is one the reflection path has its own answer for, and generated code once failed to compile over: an
        //  accessor only a derived class can call, a member the compiler wants set when the type is built, and a property declared
        //  again over one whose type is nothing like it
        private const string kUnreachableAccessorFixture = @"
using AJut.Text.AJson;
using System.Diagnostics.CodeAnalysis;
namespace ParityAccessorNs
{
    [OptimizeAJson]
    public class Guarded
    {
        public int Open { get; set; }
        public int SetByDerived { get; protected set; } = 1;
        public int SetByNear { get; private protected set; } = 2;
        public int ReadByDerived { protected get; set; } = 4;
        public static Guarded Make () => new Guarded { Open = 5, SetByDerived = 6, SetByNear = 7, ReadByDerived = 9 };
    }

    [OptimizeAJson]
    [JsonPropertyAsSelf(""Value"")]
    public class Lifted { public string Value { get; protected set; } public static Lifted Make () => new Lifted { Value = ""v"" }; }

    [OptimizeAJson]
    [JsonPropertyAsSelf(""Value"")]
    public class LiftedInit { public string Value { get; protected init; } public static LiftedInit Make () => new LiftedInit { Value = ""v"" }; }

    [OptimizeAJson]
    public class InitGuarded
    {
        public int InitByDerived { get; protected init; } = 3;
        public static InitGuarded Make () => new InitGuarded { InitByDerived = 8 };
    }
}";

        [TestMethod]
        public void Generated_AccessorsOnlyADerivedClassCanCall_AreLeftOut_AsReflectionLeavesThem ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kUnreachableAccessorFixture, "Parity_Generated_Accessors");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kUnreachableAccessorFixture, "Parity_Reflection_Accessors");

            object fromGenerated = _Make(generated);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");
            object readBack = AssertSameJsonAndReadBack(fromGenerated, _Make(reflection));
            Assert.AreEqual(5, readBack.GetType().GetProperty("Open")!.GetValue(readBack));
            Assert.AreEqual(1, readBack.GetType().GetProperty("SetByDerived")!.GetValue(readBack), "not written, so it stays as it was built");

            static object _Make (Assembly _fixture) => _fixture.GetType("ParityAccessorNs.Guarded", throwOnError: true)!.GetMethod("Make")!.Invoke(null, null)!;
        }

        [TestMethod]
        [DataRow("Lifted", "\"v\"")]
        [DataRow("LiftedInit", "\"v\"")]
        public void Generated_PropertyAsSelf_WithASetterOnlyADerivedClassCanCall_ReadsAsReflectionReadsIt (string typeName, string text)
        {
            foreach (Assembly fixture in new[]
            {
                FixtureAssemblies.LoadWithGeneratedSerializers(kUnreachableAccessorFixture, $"Parity_Generated_AsSelf_{typeName}"),
                FixtureAssemblies.LoadWithoutGenerator(kUnreachableAccessorFixture, $"Parity_Reflection_AsSelf_{typeName}"),
            })
            {
                Type type = fixture.GetType($"ParityAccessorNs.{typeName}", throwOnError: true)!;
                Json json = JsonHelper.BuildJsonForObject(type.GetMethod("Make")!.Invoke(null, null)!);
                Assert.AreEqual(text, json.Data.ToString(JsonBuilderSettings.BuildMinifiedSettings()));
                object read = JsonHelper.BuildObjectForJson(type, json);
                Assert.AreEqual("v", type.GetProperty("Value")!.GetValue(read), fixture.GetName().Name);
            }
        }

        [TestMethod]
        public void Generated_AnInitAccessorOnlyADerivedClassCanCall_IsStillWrittenAndRead ()
        {
            // Reflection leaves this one out. Generated code has always reached it through an accessor, so text it wrote has the key.
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kUnreachableAccessorFixture, "Parity_Generated_ProtectedInit");
            Type type = generated.GetType("ParityAccessorNs.InitGuarded", throwOnError: true)!;
            Json json = JsonHelper.BuildJsonForObject(type.GetMethod("Make")!.Invoke(null, null)!);
            object read = JsonHelper.BuildObjectForJson(type, json);
            Assert.AreEqual(8, type.GetProperty("InitByDerived")!.GetValue(read), json.ToString());
        }

        private const string kRequiredFixture = @"
using AJut.Text.AJson;
using System.Diagnostics.CodeAnalysis;
namespace ParityRequiredNs
{
    public class NamedBase { public required string Name { get; set; } }

    [OptimizeAJson] public class Derived : NamedBase { public int Count { get; set; } }
    [OptimizeAJson] public class WithField { public required int Count; public required string Label { get; init; } }
    [OptimizeAJson] public struct Sized { public required int Width { get; set; } public int Height { get; set; } }
    [OptimizeAJson] public struct SizedWithConstructor
    {
        public SizedWithConstructor () { this.Height = 9; }
        public required int Width { get; set; }
        public int Height { get; set; }
    }

    [OptimizeAJson]
    public class Routed
    {
        [AJsonConstructor] public Routed (int count) { this.Count = count; }
        public int Count { get; }
        public required string Label { get; set; }
    }

    [OptimizeAJson]
    public class SetsThemAll
    {
        [SetsRequiredMembers] public SetsThemAll () { this.Name = ""unset""; }
        public required string Name { get; set; }
    }

    [OptimizeAJson]
    [JsonPropertyAsSelf(""Value"")]
    public class Lifted
    {
        public required string Value { get; set; }
        public required int Other { get; set; }
    }

    [OptimizeAJson]
    [JsonPropertyAsSelf(""Value"")]
    public class LiftedInit
    {
        public required string Value { get; init; }
        public required int Other { get; set; }
    }

    [OptimizeAJson]
    public class Holder
    {
        public Derived Derived { get; set; }
        public WithField WithField { get; set; }
        public Sized Sized { get; set; }
        public SizedWithConstructor SizedWithConstructor { get; set; }
        public Routed Routed { get; set; }
        public SetsThemAll SetsThemAll { get; set; }
        public Lifted Lifted { get; set; }
        public LiftedInit LiftedInit { get; set; }

        public static Holder Make () => new Holder
        {
            Derived = new Derived { Name = ""d"", Count = 1 },
            WithField = new WithField { Count = 2, Label = ""w"" },
            Sized = new Sized { Width = 3, Height = 4 },
            SizedWithConstructor = new SizedWithConstructor { Width = 5, Height = 6 },
            Routed = new Routed (7) { Label = ""r"" },
            SetsThemAll = new SetsThemAll { Name = ""s"" },
            Lifted = new Lifted { Value = ""l"", Other = 8 },
            LiftedInit = new LiftedInit { Value = ""i"", Other = 8 },
        };
    }
}";

        [TestMethod]
        public void Generated_RequiredMembers_WriteAndReadTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kRequiredFixture, "Parity_Generated_Required");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kRequiredFixture, "Parity_Reflection_Required");

            object fromGenerated = _Make(generated);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");
            AssertSameJsonAndReadBack(fromGenerated, _Make(reflection));

            static object _Make (Assembly _fixture) => _fixture.GetType("ParityRequiredNs.Holder", throwOnError: true)!.GetMethod("Make")!.Invoke(null, null)!;
        }

        [TestMethod]
        [DataRow("Derived")]
        [DataRow("WithField")]
        [DataRow("Sized")]
        [DataRow("SizedWithConstructor")]
        [DataRow("Routed")]
        [DataRow("SetsThemAll")]
        public void Generated_RequiredMembersMissingFromTheJson_ReadTheSameAsReflection (string typeName)
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kRequiredFixture, $"Parity_Generated_RequiredMissing_{typeName}");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kRequiredFixture, $"Parity_Reflection_RequiredMissing_{typeName}");
            AssertSameValue(_Read(reflection), _Read(generated), "$");

            object _Read (Assembly _fixture)
            {
                Json json = JsonHelper.ParseText("{ }");
                object read = JsonHelper.BuildObjectForJson(_fixture.GetType($"ParityRequiredNs.{typeName}", throwOnError: true)!, json);
                Assert.IsFalse(json.HasErrors, json.GetErrorReport());
                Assert.IsNotNull(read);
                return read;
            }
        }

        private const string kDeclaredAgainFixture = @"
using AJut.Text.AJson;
namespace ParityDeclaredAgainNs
{
    public class Base
    {
        [JsonOmitIfDefault] public int? Id { get; set; }
        [JsonPropertyAlias(""base-size"")] public int? Size { get; set; }
        public int same;
    }

    [OptimizeAJson]
    public class Derived : Base
    {
        public new string Id { get; set; }
        public new string Size { get; set; }
        public new string same;
        public static Derived Make ()
        {
            Derived made = new Derived { Id = ""x"", Size = ""big"", same = ""s"" };
            ((Base)made).Id = 5;
            ((Base)made).Size = 6;
            ((Base)made).same = 7;
            return made;
        }
        public string Describe () => $""{this.Id} {this.Size} {this.same} {((Base)this).Id} {((Base)this).Size} {((Base)this).same}"";
    }
}";

        [TestMethod]
        public void Generated_MembersDeclaredAgain_WriteAndReadTheSameAsReflection ()
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kDeclaredAgainFixture, "Parity_Generated_DeclaredAgain");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kDeclaredAgainFixture, "Parity_Reflection_DeclaredAgain");

            object fromGenerated = _Make(generated);
            Assert.IsTrue(AJsonGeneratedDispatch.TryGet(fromGenerated.GetType(), out _), "the generated fixture registered its serializer");
            object fromReflection = _Make(reflection);

            // Only the key the two share is written once. The base's under an alias of its own is a value of its own.
            Assert.AreEqual(_Describe(_RoundTrip(fromReflection)), _Describe(_RoundTrip(fromGenerated)));
            Assert.AreEqual("x big s  6 0", _Describe(_RoundTrip(fromGenerated)));

            static object _Make (Assembly _fixture) => _fixture.GetType("ParityDeclaredAgainNs.Derived", throwOnError: true)!.GetMethod("Make")!.Invoke(null, null)!;
            static object _Describe (object _instance) => _instance.GetType().GetMethod("Describe")!.Invoke(_instance, null)!;
            static object _RoundTrip (object _source)
            {
                Json json = JsonHelper.ParseText(JsonHelper.BuildJsonForObject(_source).ToString());
                object read = JsonHelper.BuildObjectForJson(_source.GetType(), json);
                Assert.IsFalse(json.HasErrors, json.GetErrorReport());
                Assert.AreEqual(4, ((JsonDocument)json.Data).Count, json.ToString());
                return read;
            }
        }

        private const string kDeclaredAgainShapesFixture = @"
using AJut.Text.AJson;
namespace ParityDeclaredAgainShapesNs
{
    public class Number { public int Id { get; set; } }
    public class AliasedNumber { [JsonPropertyAlias(""number"")] public int Id { get; set; } }

    // The constructor takes the derived one, and the base's own key is read into the base's
    [OptimizeAJson]
    public class TakenByConstructor : AliasedNumber
    {
        [AJsonConstructor] public TakenByConstructor (string id) { this.Id = id; }
        public new string Id { get; }
        public string Other { get; set; }
        public static object Make () { TakenByConstructor made = new TakenByConstructor(""x"") { Other = ""o"" }; ((AliasedNumber)made).Id = 5; return made; }
        public string Describe () => $""{this.Id} {this.Other} {((AliasedNumber)this).Id}"";
    }

    // The derived one is the constructor's and has no setter, and it still takes the base's place. Length is worked out from it,
    //  and is not written only because the reader could have set the base's.
    [OptimizeAJson]
    public class TakenInTheBasesPlace : Number
    {
        [AJsonConstructor] public TakenInTheBasesPlace (string id) { this.Id = id; }
        public new string Id { get; }
        public int Length => this.Id.Length;
        public static object Make () { TakenInTheBasesPlace made = new TakenInTheBasesPlace(""x""); ((Number)made).Id = 5; return made; }
        public string Describe () => $""{this.Id} {((Number)this).Id}"";
    }

    // The derived one is ignored, so the parameter of its name is the base's
    [OptimizeAJson]
    public class IgnoredInFront : Number
    {
        [AJsonConstructor] public IgnoredInFront (int id) { ((Number)this).Id = id; }
        [JsonIgnore] public new string Id { get; set; }
        public static object Make () => new IgnoredInFront(5) { Id = ""x"" };
        public string Describe () => $""{this.Id} {((Number)this).Id}"";
    }

    // Worked out from the base's, so it doesn't come back, and the base's is what is saved
    [OptimizeAJson]
    public class GetOnlyInFront : Number
    {
        public new string Id => ""#"" + base.Id;
        public static object Make () { GetOnlyInFront made = new GetOnlyInFront(); ((Number)made).Id = 5; return made; }
        public string Describe () => this.Id;
    }

    public class Text : Number { public new string Id { get; set; } }

    [OptimizeAJson]
    public class ThreeClasses : Text
    {
        public new double Id { get; set; }
        public static object Make () { ThreeClasses made = new ThreeClasses { Id = 0.5 }; ((Text)made).Id = ""x""; ((Number)made).Id = 5; return made; }
        public string Describe () => $""{this.Id == 0.5} {((Text)this).Id} {((Number)this).Id}"";
    }

    [OptimizeAJson]
    public class SameType : Number
    {
        public new int Id { get; set; }
        public static object Make () { SameType made = new SameType { Id = 3 }; ((Number)made).Id = 9; return made; }
        public string Describe () => $""{this.Id} {((Number)this).Id}"";
    }
}";

        [TestMethod]
        [DataRow("TakenByConstructor", "Id,Other,number", "x o 5")]
        [DataRow("TakenInTheBasesPlace", "Id", "x 0")]
        [DataRow("IgnoredInFront", "Id", " 5")]
        [DataRow("GetOnlyInFront", "Id", "#5")]
        [DataRow("ThreeClasses", "Id", "True  0")]
        [DataRow("SameType", "Id", "3 0")]
        public void Generated_MembersDeclaredAgain_InEveryShape_AreSavedOnceLikeReflection (string typeName, string expectedKeys, string expectedRead)
        {
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kDeclaredAgainShapesFixture, $"Parity_Generated_DeclaredAgain_{typeName}");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kDeclaredAgainShapesFixture, $"Parity_Reflection_DeclaredAgain_{typeName}");
            _AssertRoundTrip(reflection, "reflection");
            _AssertRoundTrip(generated, "generated");

            void _AssertRoundTrip (Assembly _fixture, string _path)
            {
                Type _type = _fixture.GetType($"ParityDeclaredAgainShapesNs.{typeName}", throwOnError: true)!;
                Json _json = JsonHelper.ParseText(JsonHelper.BuildJsonForObject(_type.GetMethod("Make")!.Invoke(null, null)!).ToString());
                string _keys = string.Join(",", ((JsonDocument)_json.Data).AllKeys().OrderBy(k => k, StringComparer.Ordinal));
                Assert.AreEqual(expectedKeys, _keys, _path);

                object _read = JsonHelper.BuildObjectForJson(_type, _json);
                Assert.IsFalse(_json.HasErrors, $"{_path}: {_json.GetErrorReport()}");
                Assert.AreEqual(expectedRead, _type.GetMethod("Describe")!.Invoke(_read, null), _path);
            }
        }

        // ===========================[ Helpers ]===========================

        /// <summary>
        /// Writes both, checks the json matches key for key, then reads that same json back with each and checks the results match
        /// </summary>
        /// <returns>What the generated reader read back, which the check has shown matches the reflection path's</returns>
        private static object AssertSameJsonAndReadBack (object fromGenerated, object fromReflection)
        {
            Json generatedJson = JsonHelper.BuildJsonForObject(fromGenerated);
            Json reflectionJson = JsonHelper.BuildJsonForObject(fromReflection);
            Assert.IsFalse(generatedJson.HasErrors, generatedJson.GetErrorReport());
            Assert.IsFalse(reflectionJson.HasErrors, reflectionJson.GetErrorReport());

            string context = $"\nGenerated:  {generatedJson}\nReflection: {reflectionJson}";
            AssertSameJson(reflectionJson.Data, generatedJson.Data, "$", context);

            // Both read the reflection path's json, which is what is already on disk and on the wire
            string text = reflectionJson.ToString();
            Json forGenerated = JsonHelper.ParseText(text);
            Json forReflection = JsonHelper.ParseText(text);
            object generatedReadBack = JsonHelper.BuildObjectForJson(fromGenerated.GetType(), forGenerated);
            object reflectionReadBack = JsonHelper.BuildObjectForJson(fromReflection.GetType(), forReflection);
            Assert.IsFalse(forGenerated.HasErrors, forGenerated.GetErrorReport());
            Assert.IsFalse(forReflection.HasErrors, forReflection.GetErrorReport());

            AssertSameValue(reflectionReadBack, generatedReadBack, "$");
            return generatedReadBack;
        }

        /// <summary>
        /// Key order is not compared, since the two paths walk properties independently. A type id is compared for presence only,
        /// since the two fixtures are different assemblies and their type names differ by assembly.
        /// </summary>
        private static void AssertSameJson (JsonValue expected, JsonValue actual, string path, string context)
        {
            Assert.IsNotNull(actual, $"{path}: missing from the generated json{context}");
            Assert.AreEqual(expected.IsDocument, actual.IsDocument, $"{path}: document on one side only{context}");
            Assert.AreEqual(expected.IsArray, actual.IsArray, $"{path}: array on one side only{context}");

            if (expected.IsDocument)
            {
                JsonDocument expectedDoc = (JsonDocument)expected;
                JsonDocument actualDoc = (JsonDocument)actual;
                CollectionAssert.AreEquivalent(expectedDoc.AllKeys().ToList(), actualDoc.AllKeys().ToList(), $"{path}: different keys{context}");
                foreach (string key in expectedDoc.AllKeys())
                {
                    if (key != kTypeIdKey)
                    {
                        AssertSameJson(expectedDoc.ValueFor(key), actualDoc.ValueFor(key), $"{path}.{key}", context);
                    }
                }
            }
            else if (expected.IsArray)
            {
                JsonArray expectedArray = (JsonArray)expected;
                JsonArray actualArray = (JsonArray)actual;
                Assert.AreEqual(expectedArray.Count, actualArray.Count, $"{path}: different lengths{context}");
                for (int index = 0; index < expectedArray.Count; ++index)
                {
                    AssertSameJson(expectedArray[index], actualArray[index], $"{path}[{index}]", context);
                }
            }
            else
            {
                Assert.AreEqual(expected.StringValue, actual.StringValue, $"{path}: different values{context}");
                Assert.AreEqual(expected.IsQuoted, actual.IsQuoted, $"{path}: quoted on one side only{context}");
            }
        }

        /// <summary>
        /// Compares two read-back objects whose types live in different fixture assemblies: enums by value, lists and dictionaries
        /// item by item, and anything else by its public properties
        /// </summary>
        private static void AssertSameValue (object? expected, object? actual, string path)
        {
            if (expected == null || actual == null)
            {
                Assert.AreEqual(expected == null, actual == null, $"{path}: null on one side only (reflection: {expected ?? "null"}, generated: {actual ?? "null"})");
                return;
            }

            Type expectedType = expected.GetType();
            if (expectedType.IsEnum)
            {
                Assert.IsTrue(actual.GetType().IsEnum, $"{path}: enum on one side only");
                Assert.AreEqual(Convert.ToInt64(expected), Convert.ToInt64(actual), $"{path}: different enum values");
                return;
            }

            if (expectedType.IsPrimitive || expected is string || expected is decimal || expected is DateTime || expected is Guid)
            {
                Assert.AreEqual(expected, actual, $"{path}: different values");
                return;
            }

            if (expected is IDictionary expectedDictionary)
            {
                IDictionary actualDictionary = (IDictionary)actual;
                Assert.AreEqual(expectedDictionary.Count, actualDictionary.Count, $"{path}: different counts");
                foreach (DictionaryEntry entry in expectedDictionary)
                {
                    Assert.IsTrue(actualDictionary.Contains(entry.Key), $"{path}: generated is missing key {entry.Key}");
                    AssertSameValue(entry.Value, actualDictionary[entry.Key], $"{path}[{entry.Key}]");
                }
                return;
            }

            if (expected is IList expectedList)
            {
                IList actualList = (IList)actual;
                Assert.AreEqual(expectedList.Count, actualList.Count, $"{path}: different counts");
                for (int index = 0; index < expectedList.Count; ++index)
                {
                    AssertSameValue(expectedList[index], actualList[index], $"{path}[{index}]");
                }
                return;
            }

            foreach (PropertyInfo property in expectedType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0)
                {
                    continue;
                }

                PropertyInfo? match = actual.GetType().GetProperty(property.Name);
                Assert.IsNotNull(match, $"{path}: generated type has no property {property.Name}");
                AssertSameValue(property.GetValue(expected), match!.GetValue(actual), $"{path}.{property.Name}");
            }
        }

        private static void SetProperty (object target, string property, object? value) => target.GetType().GetProperty(property)!.SetValue(target, value);
    }
}
