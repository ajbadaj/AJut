namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;
    using System.Reflection;
    using System.Runtime.Loader;
    using AJut.Text.AJson;
    using AJut.TypeManagement;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// <see cref="JsonInterpreterSettings.BuildOnlyKnownTypes"/>: json can name the type a value is built as, and with the
    /// setting on only a known type that fits the place it is named for is built. The types that should not be built count every
    /// time they are, so each way in is shown building one with the setting off and building none with it on.
    /// </summary>
    [TestClass]
    public class JsonKnownTypesTests
    {
        private const string kCircleId = "known-types-tests-circle";
        private const string kHolderId = "known-types-tests-holder";
        private const string kOpenGenericId = "known-types-tests-open-generic";
        private const string kStrangerId = "known-types-tests-stranger";
        private const string kGeneratedStrangerId = "known-types-tests-generated-stranger";
        private const string kNumbersId = "known-types-tests-numbers";

        // ===========================[ Setup ]===========================

        [ClassInitialize]
        public static void RegisterKnownTypes (TestContext context)
        {
            TypeIdRegistrar.RegisterTypeId<Circle>(kCircleId);
            TypeIdRegistrar.RegisterTypeId<Holder>(kHolderId);
            TypeIdRegistrar.RegisterTypeId(kOpenGenericId, typeof(List<>));
            TypeIdRegistrar.RegisterTypeId<Stranger>(kStrangerId);
            TypeIdRegistrar.RegisterTypeId<GeneratedStranger>(kGeneratedStrangerId);
            TypeIdRegistrar.RegisterTypeId<LinkedList<int>>(kNumbersId);
            TypeIdRegistrar.RegisterAllTypeIds(typeof(JsonKnownTypesTests).Assembly);
        }

        // ===========================[ Types nothing registers ]===========================

        /// <summary>
        /// Every way json can name a type. Each names <see cref="UnwantedShape"/>, which fits its place and is not registered.
        /// </summary>
        private static readonly Dictionary<string, Func<JsonInterpreterSettings, Json>> kWaysIn = new Dictionary<string, Func<JsonInterpreterSettings, Json>>
        {
            ["the root, read as object"] = Read<object>(Unwanted()),
            ["the root, read as its base type"] = Read<Shape>(Unwanted()),
            ["the root of a type with a generated reader"] = Read<object>(Named<UnwantedGenerated>("'Size': 1")),
            ["an object already made, filled"] = Fill<Holder>($"{{ 'Plain': {Unwanted()} }}"),
            ["a member inside a root read by its type id"] = _settings =>
            {
                Json json = JsonHelper.ParseText(Quote($"{{ '__type': '{kHolderId}', 'Plain': {Unwanted()} }}"));
                JsonHelper.BuildObjectForTypedJson(json, _settings);
                return json;
            },

            ["a member"] = Read<Holder>($"{{ 'Plain': {Unwanted()} }}"),
            ["a public field"] = Read<Holder>($"{{ 'Field': {Unwanted()} }}"),
            ["a member inside a member"] = Read<Holder>($"{{ 'Deeper': {{ 'Plain': {Unwanted()} }} }}"),
            ["a runtime typed member"] = Read<Holder>($"{{ 'Evaluated': {Wrapped()} }}"),
            ["a runtime typed object member"] = Read<Holder>($"{{ 'EvaluatedObject': {Wrapped()} }}"),
            ["a runtime typed member with no value"] = Read<Holder>($"{{ 'Evaluated': {Unwanted()} }}"),
            ["a type named inside a runtime typed value"] = Read<Holder>($"{{ 'EvaluatedObject': {{ '__type': '{kCircleId}', '__value': {Unwanted()} }} }}"),
            ["the member a type is written as"] = Read<WrittenAsItsShape>(Unwanted()),
            ["a list"] = Read<Holder>($"{{ 'List': [ {Unwanted()} ] }}"),
            ["an array"] = Read<Holder>($"{{ 'Array': [ {Unwanted()} ] }}"),
            ["an array with two dimensions"] = Read<Holder>($"{{ 'Grid': [ [ {Unwanted()} ] ] }}"),
            ["a set"] = Read<Holder>($"{{ 'Set': [ {Unwanted()} ] }}"),
            ["a get-only list"] = Read<Holder>($"{{ 'GetOnlyList': [ {Unwanted()} ] }}"),
            ["a dictionary's value"] = Read<Holder>($"{{ 'ByName': {{ 'a': {Unwanted()} }} }}"),
            ["a dictionary's value, in a pair"] = Read<Holder>($"{{ 'ByName': [ {{ 'Key': 'a', 'Value': {Unwanted()} }} ] }}"),
            ["the type of a pair's value"] = Read<Holder>($"{{ 'ByName': [ {{ 'Key': 'a', {ValueNamed()} }} ] }}"),
            ["the type of a pair's key"] = Read<Holder>($"{{ 'ByShape': [ {{ {KeyNamed()}, 'Value': 1 }} ] }}"),
            ["the type of a pair's value that is not there"] = Read<Holder>($"{{ 'ObjectByName': [ {{ 'Key': 'a', '__value-type': '{typeof(UnwantedStruct).AssemblyQualifiedName}' }} ] }}"),
            ["a pair on its own"] = Read<KeyValuePair<string, Shape>>($"{{ 'Key': 'a', {ValueNamed()} }}"),
            ["a tuple's item"] = Read<Tuple<int, Shape>>($"{{ 'Item1': 1, 'Item2': {Unwanted()} }}"),

            ["a constructor's parameter"] = Read<Constructed>($"{{ 'Plain': {Unwanted()} }}"),
            ["a constructor's runtime typed parameter"] = Read<Constructed>($"{{ 'Evaluated': {Wrapped()} }}"),

            ["a generated reader's member"] = Read<GeneratedHolder>($"{{ 'Plain': {Unwanted()} }}"),
            ["a generated reader's runtime typed member"] = Read<GeneratedHolder>($"{{ 'Evaluated': {Wrapped()} }}"),
            ["a generated reader's runtime typed object member"] = Read<GeneratedHolder>($"{{ 'EvaluatedObject': {Wrapped()} }}"),
            ["a generated reader's runtime typed member with no value"] = Read<GeneratedHolder>($"{{ 'Evaluated': {Unwanted()} }}"),
            ["a generated reader's list"] = Read<GeneratedHolder>($"{{ 'List': [ {Unwanted()} ] }}"),
            ["a generated reader's get-only list"] = Read<GeneratedHolder>($"{{ 'GetOnlyList': [ {Unwanted()} ] }}"),
            ["a generated reader's dictionary value"] = Read<GeneratedHolder>($"{{ 'ByName': {{ 'a': {Unwanted()} }} }}"),
            ["the type of a pair's value, in a generated reader"] = Read<GeneratedHolder>($"{{ 'ByName': [ {{ 'Key': 'a', {ValueNamed()} }} ] }}"),
            ["the type of a pair's key, in a generated reader"] = Read<GeneratedHolder>($"{{ 'ByShape': [ {{ {KeyNamed()}, 'Value': 1 }} ] }}"),
            ["the type of a pair's value, in a generated reader's get-only dictionary"] = Read<GeneratedHolder>($"{{ 'GetOnlyByName': [ {{ 'Key': 'a', {ValueNamed()} }} ] }}"),
            ["a generated reader's constructor parameter"] = Read<GeneratedConstructed>($"{{ 'Plain': {Unwanted()} }}"),
            ["a generated reader's runtime typed constructor parameter"] = Read<GeneratedConstructed>($"{{ 'Evaluated': {Wrapped()} }}"),
            ["a member read by a reader generated before members passed their type"] = _settings =>
            {
                Json json = JsonHelper.ParseText(Quote(Wrapped()));
                AJsonGenerationSupport.ReadRuntimeTypeEvalProperty(json.Data, _settings, json);
                return json;
            },

            ["an array of it"] = Read<Holder>($"{{ 'EvaluatedObject': {{ '__type': '{typeof(UnwantedShape[]).AssemblyQualifiedName}', '__value': [ {{ 'Size': 1 }} ] }} }}"),
            ["a list of it"] = Read<Holder>($"{{ 'EvaluatedObject': {{ '__type': '{typeof(List<UnwantedShape>).AssemblyQualifiedName}', '__value': [ {{ 'Size': 1 }} ] }} }}"),
            ["a dictionary of it"] = Read<Holder>($"{{ 'EvaluatedObject': {{ '__type': '{typeof(Dictionary<string, UnwantedShape>).AssemblyQualifiedName}', '__value': {{ 'a': {{ 'Size': 1 }} }} }} }}"),
        };

        public static IEnumerable<object[]> WaysIn => kWaysIn.Keys.Select(_name => new object[] { _name });

        [TestMethod]
        [DynamicData(nameof(WaysIn))]
        public void TypeNothingRegistered_IsBuiltOnlyWithTheSettingOff (string wayIn)
        {
            BuildCount.Reset();
            kWaysIn[wayIn](new JsonInterpreterSettings());
            Assert.IsGreaterThan(0, BuildCount.Current, "The way in has to be a real one: with the setting off, the type the json names is built");

            BuildCount.Reset();
            Json json = kWaysIn[wayIn](OnlyKnownTypes());
            Assert.AreEqual(0, BuildCount.Current, "With the setting on, it is never built");
            Assert.IsTrue(json.HasErrors, "What was refused is reported");
            StringAssert.Contains(json.GetErrorReport(), "Unwanted", "The report names the type that was refused");
        }

        [TestMethod]
        public void DefaultSettings_WithTheSettingOn_AreFollowed_ByAReadGivenNone ()
        {
            JsonInterpreterSettings before = JsonInterpreterSettings.Default;
            try
            {
                JsonInterpreterSettings.Default = OnlyKnownTypes();
                foreach (string wayIn in kWaysIn.Keys)
                {
                    BuildCount.Reset();
                    kWaysIn[wayIn](null);
                    Assert.AreEqual(0, BuildCount.Current, wayIn);
                }
            }
            finally
            {
                JsonInterpreterSettings.Default = before;
            }
        }

        [TestMethod]
        [DataRow("AJut.Never.Built, {0}")]
        [DataRow("AJut.Never.Built[], {0}")]
        [DataRow("System.Collections.Generic.List`1[[AJut.Never.Built, {0}]]")]
        public void NameFromTheText_NeverLooksForAnAssembly_WithTheSettingOn (string nameFormat)
        {
            int timesLookedFor = 0;
            string assemblyName = null;
            Assembly _CountLookups (AssemblyLoadContext _context, AssemblyName _sought)
            {
                if (_sought.Name == assemblyName)
                {
                    ++timesLookedFor;
                }

                return null;
            }

            // A failed bind is remembered, so each read asks for an assembly nothing has asked for before
            string _TextNamingANewAssembly ()
            {
                assemblyName = $"AJut.Never.Loaded.{Guid.NewGuid():N}";
                return $"{{ 'EvaluatedObject': {{ '__type': '{String.Format(nameFormat, assemblyName)}', '__value': {{ }} }} }}";
            }

            AssemblyLoadContext.Default.Resolving += _CountLookups;
            try
            {
                Read<Holder>(_TextNamingANewAssembly())(new JsonInterpreterSettings());
                Assert.IsGreaterThan(0, timesLookedFor, "With the setting off, the assembly the text names is looked for");

                timesLookedFor = 0;
                Read<Holder>(_TextNamingANewAssembly())(OnlyKnownTypes());
                Assert.AreEqual(0, timesLookedFor);
            }
            finally
            {
                AssemblyLoadContext.Default.Resolving -= _CountLookups;
            }
        }

        // ===========================[ Known types that don't fit ]===========================

        /// <summary>
        /// Every way json can name a type for a place that says what it holds. Each names a registered type that is not a
        /// <see cref="Shape"/>.
        /// </summary>
        private static readonly Dictionary<string, Func<JsonInterpreterSettings, Json>> kMisfits = new Dictionary<string, Func<JsonInterpreterSettings, Json>>
        {
            ["the root"] = Read<Shape>(Misfit()),
            ["a type with a generated reader"] = Read<Holder>($"{{ 'Plain': {Misfit(kGeneratedStrangerId)} }}"),
            ["a type named by its full name"] = Read<Holder>($"{{ 'Plain': {Misfit(typeof(Stranger).AssemblyQualifiedName)} }}"),
            ["a member"] = Read<Holder>($"{{ 'Plain': {Misfit()} }}"),
            ["a runtime typed member"] = Read<Holder>($"{{ 'Evaluated': {WrappedMisfit()} }}"),
            ["a list"] = Read<Holder>($"{{ 'List': [ {Misfit()} ] }}"),
            ["the type of a pair's value"] = Read<Holder>($"{{ 'ByName': [ {{ 'Key': 'a', '__value-type': '{kStrangerId}', 'Value': {{ 'Size': 1 }} }} ] }}"),
            ["the type of a pair's key"] = Read<Holder>($"{{ 'ByShape': [ {{ '__key-type': '{kStrangerId}', 'Key': {{ 'Size': 1 }}, 'Value': 1 }} ] }}"),
            ["a constructor's runtime typed parameter"] = Read<Constructed>($"{{ 'Evaluated': {WrappedMisfit()} }}"),
            ["a generated reader's runtime typed member"] = Read<GeneratedHolder>($"{{ 'Evaluated': {WrappedMisfit()} }}"),
            ["a generated reader's runtime typed constructor parameter"] = Read<GeneratedConstructed>($"{{ 'Evaluated': {WrappedMisfit()} }}"),
            ["the type of a pair's value, in a generated reader"] = Read<GeneratedHolder>($"{{ 'ByName': [ {{ 'Key': 'a', '__value-type': '{kStrangerId}', 'Value': {{ 'Size': 1 }} }} ] }}"),
            ["the type of a pair's key, in a generated reader"] = Read<GeneratedHolder>($"{{ 'ByShape': [ {{ '__key-type': '{kStrangerId}', 'Key': {{ 'Size': 1 }}, 'Value': 1 }} ] }}"),
        };

        public static IEnumerable<object[]> Misfits => kMisfits.Keys.Select(_name => new object[] { _name });

        [TestMethod]
        [DynamicData(nameof(Misfits))]
        public void RegisteredTypeThatDoesNotFit_IsBuiltOnlyWithTheSettingOff (string wayIn)
        {
            // Built and then found not to fit, which some places throw over
            BuildCount.Reset();
            try
            {
                kMisfits[wayIn](new JsonInterpreterSettings());
            }
            catch (Exception problem) when (problem is InvalidCastException || problem is ArgumentException)
            {
            }

            Assert.IsGreaterThan(0, BuildCount.Current, "The way in has to be a real one: with the setting off, the type the json names is built");

            BuildCount.Reset();
            Json json = kMisfits[wayIn](OnlyKnownTypes());
            Assert.AreEqual(0, BuildCount.Current, "With the setting on, it is never built");
            Assert.IsTrue(json.HasErrors, "What was refused is reported");
        }

        // ===========================[ What a refused value leaves ]===========================

        [TestMethod]
        [DataRow(typeof(Holder))]
        [DataRow(typeof(GeneratedHolder))]
        public void RefusedValue_LeavesItsPlace_AndTheRestLoads (Type holderType)
        {
            Json json = JsonHelper.ParseText(Quote($@"{{
                'Evaluated': {Wrapped()},
                'EvaluatedObject': {Wrapped()},
                'Plain': {Unwanted()},
                'List': [ {{ '__type': '{kCircleId}', 'Size': 2 }}, {Unwanted()}, {{ '__type': '{kCircleId}', 'Size': 3 }} ],
                'ByName': [ {{ 'Key': 'a', {ValueNamed()} }}, {{ 'Key': 'b', '__value-type': '{kCircleId}', 'Value': {{ 'Size': 4 }} }} ],
                'ByShape': [ {{ {KeyNamed()}, 'Value': 1 }}, {{ '__key-type': '{kCircleId}', 'Key': {{ 'Size': 5 }}, 'Value': 2 }} ],
                'After': 'after'
            }}"));

            IHolder read = (IHolder)JsonHelper.BuildObjectForJson(holderType, json, OnlyKnownTypes());

            Assert.IsTrue(json.HasErrors);
            Assert.AreEqual(Holder.kSizeBefore, read.Evaluated.Size, "A member is left as construction left it");
            Assert.AreEqual(Holder.kSizeBefore, read.Plain.Size, "A member is left as construction left it");
            Assert.IsNull(read.EvaluatedObject);
            CollectionAssert.AreEqual(new int?[] { 2, null, 3 }, read.List.Select(_shape => _shape?.Size).ToArray(), "A list item holds its place");
            Assert.IsNull(read.ByName["a"], "The entry is kept, with no value");
            Assert.AreEqual(4, read.ByName["b"].Size);
            Assert.AreEqual(5, read.ByShape.Single().Key.Size, "An entry whose key is refused is left out");
            Assert.AreEqual("after", read.After);
        }

        [TestMethod]
        public void RefusedRoot_IsNull ()
        {
            Json json = JsonHelper.ParseText(Quote(Unwanted()));
            Assert.IsNull(JsonHelper.BuildObjectForJson<object>(json, OnlyKnownTypes()));
            Assert.IsTrue(json.HasErrors);
        }

        [TestMethod]
        [DataRow("", DisplayName = "nothing")]
        [DataRow("[", DisplayName = "half an array")]
        [DataRow("System.Single*", DisplayName = "a pointer")]
        [DataRow("System.Single&", DisplayName = "a reference")]
        [DataRow("System.Single[,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,]", DisplayName = "more dimensions than an array can have")]
        [DataRow("System.Single[][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][][]", DisplayName = "arrays in arrays past any use")]
        [DataRow("System.Collections.Generic.List`1", DisplayName = "a generic type with no type arguments")]
        [DataRow(kOpenGenericId, DisplayName = "a generic type registered with no type arguments")]
        [DataRow("System.Collections.Generic.List`1[]", DisplayName = "an array of a generic type with no type arguments")]
        public void NameThatNoTypeCanBeBuiltFrom_IsReported (string typeName)
        {
            Json json = JsonHelper.ParseText(Quote($"{{ 'EvaluatedObject': {{ '__type': '{typeName}', '__value': [ 1 ] }}, 'After': 'after' }}"));
            Holder read = JsonHelper.BuildObjectForJson<Holder>(json, OnlyKnownTypes());
            Assert.IsTrue(json.HasErrors);
            Assert.IsNull(read.EvaluatedObject);
            Assert.AreEqual("after", read.After);
        }

        [TestMethod]
        public void RefusedValue_InJsonWithNowhereToReport_CostsOnlyItself ()
        {
            JsonValue holder = JsonHelper.ParseText(Quote($"{{ 'Evaluated': {Wrapped()}, 'Plain': {Unwanted()}, 'After': 'after' }}")).Data;
            JsonArray shapes = (JsonArray)JsonHelper.ParseText(Quote($"[ {Unwanted()}, {{ '__type': '{kCircleId}', 'Size': 2 }} ]")).Data;

            BuildCount.Reset();
            JsonHelper.BuildObjectForJson<Holder>(holder, new JsonInterpreterSettings());
            JsonHelper.BuildObjectListForJson<Shape>(shapes, new JsonInterpreterSettings());
            Assert.IsGreaterThan(0, BuildCount.Current);

            BuildCount.Reset();
            Holder read = JsonHelper.BuildObjectForJson<Holder>(holder, OnlyKnownTypes());
            Assert.AreEqual(Holder.kSizeBefore, read.Evaluated.Size);
            Assert.AreEqual(Holder.kSizeBefore, read.Plain.Size);
            Assert.AreEqual("after", read.After);

            object filled = new Holder();
            JsonHelper.FillOutObjectWithJson(ref filled, typeof(Holder), holder, OnlyKnownTypes());
            Assert.AreEqual("after", ((Holder)filled).After);

            List<Shape> list = JsonHelper.BuildObjectListForJson<Shape>(shapes, OnlyKnownTypes());
            CollectionAssert.AreEqual(new int?[] { null, 2 }, list.Select(_shape => _shape?.Size).ToArray());
            Assert.AreEqual(0, BuildCount.Current);
        }

        [TestMethod]
        public void RefusedType_IsReportedAsUnknown_OrAsNotFitting ()
        {
            Json unknown = kWaysIn["a member"](OnlyKnownTypes());
            StringAssert.Contains(unknown.GetErrorReport(), "is not a known type");

            Json misfit = kMisfits["a member"](OnlyKnownTypes());
            StringAssert.Contains(misfit.GetErrorReport(), "does not fit a Shape");
        }

        [TestMethod]
        public void RootThatDoesNotFit_IsNull_NotTheTypeAskedFor ()
        {
            Json json = JsonHelper.ParseText(Quote(Misfit()));
            Assert.IsNull(JsonHelper.BuildObjectForJson<Shape>(json, OnlyKnownTypes()));
            Assert.IsNull(JsonHelper.BuildObjectForJson<Shape>(json.Data, OnlyKnownTypes()));
        }

        [TestMethod]
        public void ConstructorRegisteredForObject_StillReadsWhatNamesNoType_WithTheSettingOn ()
        {
            JsonInterpreterSettings settings = OnlyKnownTypes();
            settings.RegisterCustomConstructor<object>(_json => _json.StringValue);

            Json json = JsonHelper.ParseText(Quote($"{{ 'ObjectByName': {{ 'a': 5, 'b': {{ '__type': '{kCircleId}', 'Size': 2 }}, 'c': {Unwanted()} }} }}"));
            BuildCount.Reset();
            Holder read = JsonHelper.BuildObjectForJson<Holder>(json, settings);
            Assert.AreEqual("5", read.ObjectByName["a"]);
            Assert.AreEqual(2, ((Circle)read.ObjectByName["b"]).Size);
            Assert.IsNull(read.ObjectByName["c"]);
            Assert.AreEqual(0, BuildCount.Current);
        }

        // ===========================[ Known types ]===========================

        public static IEnumerable<object[]> KnownValues
        {
            get
            {
                // Plain values
                yield return new object[] { "text" };
                yield return new object[] { true };
                yield return new object[] { 'c' };
                yield return new object[] { (sbyte)-1 };
                yield return new object[] { (byte)1 };
                yield return new object[] { (short)-2 };
                yield return new object[] { (ushort)2 };
                yield return new object[] { -3 };
                yield return new object[] { 3u };
                yield return new object[] { -4L };
                yield return new object[] { 4UL };
                yield return new object[] { 0.5f };
                yield return new object[] { 0.25 };
                yield return new object[] { 1.5m };
                yield return new object[] { new Guid("6f1f0c0e-5a51-4b7c-9f0a-3f5f0a3a9b11") };
                yield return new object[] { new DateTime(2026, 12, 23, 21, 27, 0, DateTimeKind.Utc) };
                yield return new object[] { new DateTimeOffset(2026, 12, 23, 21, 27, 0, TimeSpan.FromHours(-5)) };
                yield return new object[] { new DateOnly(2026, 12, 23) };
                yield return new object[] { new TimeOnly(21, 27) };
                yield return new object[] { TimeSpan.FromMinutes(90) };
                yield return new object[] { new Vector2(1, 2) };
                yield return new object[] { new Vector3(1, 2, 3) };
                yield return new object[] { new Vector4(1, 2, 3, 4) };
                yield return new object[] { new Quaternion(1, 2, 3, 4) };

                // A public enum of an assembly the registrar scanned
                yield return new object[] { eKnownMode.Second };

                // Arrays of known types
                yield return new object[] { new[] { 0.5f, 1.5f } };
                yield return new object[] { new[] { new Vector2(1, 2), new Vector2(3, 4) } };
                yield return new object[] { new[] { eKnownMode.Second, eKnownMode.First } };
                yield return new object[] { new[] { new[] { 1, 2 }, new[] { 3 } } };
                yield return new object[] { new[,] { { 1, 2 }, { 3, 4 } } };
                yield return new object[] { new[] { new Circle { Size = 7 } } };

                // Registered types, written by their full name since the id is not an attribute on them
                yield return new object[] { new Circle { Size = 6 } };
                yield return new object[] { new LinkedList<int>(new[] { 1, 2 }) };
            }
        }

        [TestMethod]
        [DynamicData(nameof(KnownValues))]
        public void KnownValue_ReadsTheSame_WithTheSettingOn (object value)
        {
            string text = JsonHelper.BuildJsonForObject(new Holder { EvaluatedObject = value }).ToString();
            string generatedText = JsonHelper.BuildJsonForObject(new GeneratedHolder { EvaluatedObject = value }).ToString();

            object expected = _Read<Holder>(text, new JsonInterpreterSettings());
            Assert.AreEqual(value.GetType(), expected?.GetType());

            _AssertSame(expected, _Read<Holder>(text, OnlyKnownTypes()));
            _AssertSame(expected, _Read<GeneratedHolder>(generatedText, OnlyKnownTypes()));

            object _Read<T> (string _text, JsonInterpreterSettings _settings) where T : IHolder
            {
                Json _json = JsonHelper.ParseText(_text);
                T _holder = JsonHelper.BuildObjectForJson<T>(_json, _settings);
                Assert.IsFalse(_json.HasErrors, _json.GetErrorReport());
                return _holder.EvaluatedObject;
            }

            static void _AssertSame (object _expected, object _actual)
            {
                Assert.AreEqual(_expected.GetType(), _actual?.GetType());
                Assert.AreEqual(JsonHelper.BuildJsonForObject(_expected).ToString(), JsonHelper.BuildJsonForObject(_actual).ToString());
            }
        }

        [TestMethod]
        [DataRow("System.Single, mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", "0.5", typeof(float), DisplayName = "a plain value from .NET Framework")]
        [DataRow("System.Single, System.Private.CoreLib, Version=99.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e", "0.5", typeof(float), DisplayName = "a plain value from another .NET")]
        [DataRow("System.Single", "0.5", typeof(float), DisplayName = "a plain value with no assembly")]
        [DataRow("System.Single[], System.Private.CoreLib, Version=99.0.0.0", "[ 0.5 ]", typeof(float[]), DisplayName = "an array from another .NET")]
        [DataRow("System.Object, System.Private.CoreLib, Version=99.0.0.0", "{ }", typeof(object), DisplayName = "an object, in a place declared as one")]
        [DataRow("AJut.Core.UnitTests.AJsonV2.JsonKnownTypesTests+Circle, An.Earlier.Home, Version=1.0.0.0", "{ 'Size': 1 }", typeof(Circle), DisplayName = "a registered type from an earlier version")]
        [DataRow("AJut.Core.UnitTests.AJsonV2.JsonKnownTypesTests+eKnownMode, An.Earlier.Home, Version=1.0.0.0", "'Second'", typeof(eKnownMode), DisplayName = "an enum from an earlier version")]
        [DataRow("System.Collections.Generic.LinkedList`1[[System.Int32, System.Private.CoreLib, Version=99.0.0.0]], System.Collections, Version=99.0.0.0", "[ 1 ]", typeof(LinkedList<int>), DisplayName = "a registered generic type from another .NET")]
        public void KnownType_NamedByAnotherVersion_IsRead (string typeName, string value, Type expected)
        {
            Json json = JsonHelper.ParseText(Quote($"{{ 'EvaluatedObject': {{ '__type': '{typeName}', '__value': {value} }} }}"));
            Holder read = JsonHelper.BuildObjectForJson<Holder>(json, OnlyKnownTypes());
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual(expected, read.EvaluatedObject?.GetType());
        }

        [TestMethod]
        [DataRow(eTypeIdInfo.FullyQualifiedSystemType)]
        [DataRow(eTypeIdInfo.SystemTypeName)]
        public void PlaceNamingItsOwnType_IsRead_ThoughNothingRegisteredIt (eTypeIdInfo typeIdToWrite)
        {
            JsonBuilderSettings namesEveryType = new JsonBuilderSettings { TypeIdToWrite = typeIdToWrite, KeyValuePairValueTypeIdToWrite = typeIdToWrite };
            OwnTypes source = new OwnTypes { Inner = new OwnTypes.Part { Size = 3 }, Parts = new Dictionary<string, OwnTypes.Part> { ["a"] = new OwnTypes.Part { Size = 4 } } };

            Json json = JsonHelper.ParseText(JsonHelper.BuildJsonForObject(source, namesEveryType).ToString());
            OwnTypes read = JsonHelper.BuildObjectForJson<OwnTypes>(json, OnlyKnownTypes());
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual(3, read.Inner.Size);
            Assert.AreEqual(4, read.Parts["a"].Size);
        }

        [TestMethod]
        public void RegisteringAType_DoesNotChangeWhatIsWritten ()
        {
            // Never registered before this test, so the first text is from before it was
            Holder source = new Holder { EvaluatedObject = new RegisteredLate { Size = 2 } };
            string before = JsonHelper.BuildJsonForObject(source).ToString();
            TypeIdRegistrar.RegisterTypeId<RegisteredLate>("known-types-tests-registered-late");
            Assert.AreEqual(before, JsonHelper.BuildJsonForObject(source).ToString());

            Json json = JsonHelper.ParseText(before);
            Holder read = JsonHelper.BuildObjectForJson<Holder>(json, OnlyKnownTypes());
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual(2, ((RegisteredLate)read.EvaluatedObject).Size);
        }

        // ===========================[ Helper Methods ]===========================

        private static JsonInterpreterSettings OnlyKnownTypes () => new JsonInterpreterSettings { BuildOnlyKnownTypes = true };

        // Written with single quotes to stay readable, and read as json
        private static string Quote (string text) => text.Replace('\'', '"');

        private static string Named<T> (string members) => $"{{ '__type': '{typeof(T).AssemblyQualifiedName}', {members} }}";
        private static string Unwanted () => Named<UnwantedShape>("'Size': 1");
        private static string Wrapped () => Named<UnwantedShape>("'__value': { 'Size': 1 }");
        private static string ValueNamed () => $"'__value-type': '{typeof(UnwantedShape).AssemblyQualifiedName}', 'Value': {{ 'Size': 1 }}";
        private static string KeyNamed () => $"'__key-type': '{typeof(UnwantedShape).AssemblyQualifiedName}', 'Key': {{ 'Size': 1 }}";
        private static string Misfit (string typeId = kStrangerId) => $"{{ '__type': '{typeId}', 'Size': 1 }}";
        private static string WrappedMisfit () => $"{{ '__type': '{kStrangerId}', '__value': {{ 'Size': 1 }} }}";

        private static Func<JsonInterpreterSettings, Json> Read<T> (string text)
        {
            return _settings =>
            {
                Json json = JsonHelper.ParseText(Quote(text));
                JsonHelper.BuildObjectForJson<T>(json, _settings);
                return json;
            };
        }

        private static Func<JsonInterpreterSettings, Json> Fill<T> (string text) where T : new()
        {
            return _settings =>
            {
                Json json = JsonHelper.ParseText(Quote(text));
                object target = new T();
                JsonHelper.FillOutObjectWithJson(ref target, typeof(T), json, _settings);
                return json;
            };
        }

        // ===========================[ Subclasses/structs ]===========================

        /// <summary>
        /// How many times a type that should not be built was, or had a member set
        /// </summary>
        private static class BuildCount
        {
            public static int Current { get; private set; }
            public static void Reset () => Current = 0;
            public static void Add () => ++Current;
        }

        public enum eKnownMode { First, Second }

        public class Shape
        {
            public virtual int Size { get; set; }
        }

        public class Circle : Shape { }

        public class UnwantedShape : Shape
        {
            public UnwantedShape () { BuildCount.Add(); }
        }

        [OptimizeAJson]
        public class UnwantedGenerated
        {
            public UnwantedGenerated () { BuildCount.Add(); }
            public int Size { get; set; }
        }

        public struct UnwantedStruct
        {
            public UnwantedStruct () { BuildCount.Add(); }
            public int Size { get; set; }
        }

        public class Stranger
        {
            public Stranger () { BuildCount.Add(); }
            public int Size { get; set; }
        }

        [OptimizeAJson]
        public class GeneratedStranger
        {
            public GeneratedStranger () { BuildCount.Add(); }
            public int Size { get; set; }
        }

        public class RegisteredLate
        {
            public int Size { get; set; }
        }

        public class OwnTypes
        {
            public Part Inner { get; set; }
            public Dictionary<string, Part> Parts { get; set; }

            public class Part
            {
                public int Size { get; set; }
            }
        }

        [JsonPropertyAsSelf(nameof(Inner))]
        public class WrittenAsItsShape
        {
            public Shape Inner { get; set; }
        }

        public interface IHolder
        {
            Shape Plain { get; }
            Shape Evaluated { get; }
            object EvaluatedObject { get; }
            List<Shape> List { get; }
            Dictionary<string, Shape> ByName { get; }
            Dictionary<Shape, int> ByShape { get; }
            string After { get; }
        }

        public class Holder : IHolder
        {
            public const int kSizeBefore = 100;

            public Shape Field;
            public Shape Plain { get; set; } = new Circle { Size = kSizeBefore };
            [JsonRuntimeTypeEval] public Shape Evaluated { get; set; } = new Circle { Size = kSizeBefore };
            [JsonRuntimeTypeEval] public object EvaluatedObject { get; set; }
            public Holder Deeper { get; set; }
            public List<Shape> List { get; set; }
            public Shape[] Array { get; set; }
            public Shape[,] Grid { get; set; }
            public HashSet<Shape> Set { get; set; }
            public List<Shape> GetOnlyList { get; } = new List<Shape>();
            public Dictionary<string, Shape> ByName { get; set; }
            public Dictionary<Shape, int> ByShape { get; set; }
            public Dictionary<string, object> ObjectByName { get; set; }
            public string After { get; set; }
        }

        [OptimizeAJson]
        public class GeneratedHolder : IHolder
        {
            [JsonRuntimeTypeEval] public Shape Evaluated { get; set; } = new Circle { Size = Holder.kSizeBefore };
            [JsonRuntimeTypeEval] public object EvaluatedObject { get; set; }
            public Shape Plain { get; set; } = new Circle { Size = Holder.kSizeBefore };
            public List<Shape> List { get; set; }
            public List<Shape> GetOnlyList { get; } = new List<Shape>();
            public Dictionary<string, Shape> ByName { get; set; }
            public Dictionary<Shape, int> ByShape { get; set; }
            public Dictionary<string, Shape> GetOnlyByName { get; } = new Dictionary<string, Shape>();
            public string After { get; set; }
        }

        public class Constructed
        {
            [AJsonConstructor]
            public Constructed (Shape plain, Shape evaluated)
            {
                this.Plain = plain;
                this.Evaluated = evaluated;
            }

            public Shape Plain { get; }
            [JsonRuntimeTypeEval] public Shape Evaluated { get; }
        }

        [OptimizeAJson]
        public class GeneratedConstructed
        {
            [AJsonConstructor]
            public GeneratedConstructed (Shape plain, Shape evaluated)
            {
                this.Plain = plain;
                this.Evaluated = evaluated;
            }

            public Shape Plain { get; }
            [JsonRuntimeTypeEval] public Shape Evaluated { get; }
        }
    }
}
