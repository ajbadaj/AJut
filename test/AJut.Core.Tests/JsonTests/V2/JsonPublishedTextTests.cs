namespace AJut.Core.UnitTests.AJsonV2
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using AJut.Text.AJson;
    using AJut.TypeManagement;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Text the published AJut.Core 2.4.0 package wrote, kept exactly as it came out, so a change to AJson can't quietly stop
    /// reading what apps already have on disk. Never regenerate these from the current writer: that would prove nothing.
    /// </summary>
    [TestClass]
    public class JsonPublishedTextTests
    {
        // ===========================[ Text written by 2.4.0 ]===========================
        // The two lists of [JsonPropertyAsSelf] items hold { } because 2.4.0 lost their values
        private const string kEverything = @"{""__ajson"":2,""Count"":12,""Negative"":-5,""Big"":-9223372036854775808,""Small"":200,""Ratio"":-0.25,""Price"":12.5,""Letter"":""q"",""Active"":true,""Mode"":""Two"",""MaybeSet"":-7,""MaybeMode"":""Three"",""OmitZero"":0,""When"":""2026-12-23T10:30:15.0000000Z"",""Id"":""7a56769a-33b6-44fd-853a-2c268eba6244"",""Address"":""10.0.0.7"",""Name"":""back\\slash \""quoted\"""",""Child"":{""Depth"":-1,""Tag"":""leaf""},""Lifted"":""lifted"",""Numbers"":[1,-2,3],""Modes"":[""Three"",""One""],""Slots"":[4,null,-6],""Set"":[8,-9],""Children"":[{""Depth"":2,""Tag"":""a""},null],""LostTexts"":[{}],""LostNumbers"":[{}],""Scores"":{""low"":-1,""high"":9},""ByMode"":{""Two"":2},""ByNumber"":{""-3"":""minus three""},""ByCell"":[{""Key"":{""Row"":1,""Column"":-2},""Value"":""cell""}],""LiftedByName"":{""k"":""v""},""BoxedMode"":{""__type"":""Saved.eMode, saver, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"",""__value"":""Three""},""BoxedNumber"":{""__type"":""System.Int32, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e"",""__value"":-11},""Slot"":""text""}";

        // A generated serializer wrote an overridden property once for each class that declares it
        private const string kGeneratedOverrides = @"{""__ajson"":2,""Title"":""t"",""Secret"":""s"",""Mode"":""Two"",""View"":-1,""Title"":""t"",""Password"":""p"",""Plain"":4}";

        // Integers were written invariant, but the undefined enum value with the writing culture's own negative sign
        private const string kIntegersHebrew = "{\"__ajson\":2,\"Value\":-5,\"Undefined\":\"\u200E-1\",\"Tiny\":-3,\"Keys\":{\"-1\":-2}}";
        private const string kIntegersPersian = "{\"__ajson\":2,\"Value\":-5,\"Undefined\":\"\u200E\u22121\",\"Tiny\":-3,\"Keys\":{\"-1\":-2}}";
        private const string kIntegersArabic = "{\"__ajson\":2,\"Value\":-5,\"Undefined\":\"\u061C-1\",\"Tiny\":-3,\"Keys\":{\"-1\":-2}}";
        private const string kIntegersSwedish = "{\"__ajson\":2,\"Value\":-5,\"Undefined\":\"\u22121\",\"Tiny\":-3,\"Keys\":{\"-1\":-2}}";
        private const string kIntegersEnglish = "{\"__ajson\":2,\"Value\":-5,\"Undefined\":\"-1\",\"Tiny\":-3,\"Keys\":{\"-1\":-2}}";

        // A field behind a get-only property was saved nowhere, unless the type had nothing settable, whose property was written
        private const string kFieldBehind = @"{""__ajson"":2,""Name"":""n""}";
        private const string kOnlyGetOnly = @"{""__ajson"":2,""X"":3}";

        // A property declared again as another type was written for each class that declares it, the base's value first by
        //  reflection and the derived one twice by a generated serializer. A null one was left out.
        private const string kNumberThenText = @"{""__ajson"":2,""Id"":5,""Id"":""x""}";
        private const string kTextThenNumber = @"{""__ajson"":2,""Id"":""x"",""Id"":3}";
        private const string kTextThenNumberDerivedFirst = @"{""__ajson"":2,""Id"":""x"",""Id"":5}";
        private const string kNumberThenTextDerivedFirst = @"{""__ajson"":2,""Id"":3,""Id"":""x""}";
        private const string kGeneratedTextTwice = @"{""__ajson"":2,""Id"":""x"",""Id"":""x""}";
        private const string kGeneratedNumberTwice = @"{""__ajson"":2,""Id"":3,""Id"":3}";
        private const string kOnlyTheBasesNumber = @"{""__ajson"":2,""Id"":5}";
        private const string kDerivedPet = @"{""__ajson"":2,""Pet"":{""Name"":""rex"",""Tricks"":2},""Pet"":{""Name"":""rex"",""Tricks"":2}}";

        // A member holding json was written as the members of the JsonValue, and an int[2, 2] as one flat array
        private const string kNodeMembers = @"{""__ajson"":2,""One"":{""StringValue"":""5"",""IsQuoted"":false},""Doc"":[{""Key"":""n"",""Value"":{""StringValue"":""5"",""IsQuoted"":false}}],""List"":[{""StringValue"":""1"",""IsQuoted"":false}],""After"":""after""}";
        private const string kFlatGrid = @"{""__ajson"":2,""Numbers"":[1,2,3,4],""After"":""after""}";

        // ===========================[ Test Models ]===========================
        public enum eMode { One, Two, Three }

        public class Child
        {
            public int Depth { get; set; }
            public string Tag { get; set; }
        }

        [JsonPropertyAsSelf("Inner")]
        public class TextId { public string Inner { get; set; } }

        [JsonPropertyAsSelf("Inner")]
        public class NumberId { public int Inner { get; set; } }

        public struct Cell
        {
            public int Row { get; set; }
            public int Column { get; set; }
        }

        public class Everything
        {
            public int Count { get; set; }
            public int Negative { get; set; }
            public long Big { get; set; }
            public byte Small { get; set; }
            public double Ratio { get; set; }
            public decimal Price { get; set; }
            public char Letter { get; set; }
            public bool Active { get; set; }
            public eMode Mode { get; set; }
            public int? MaybeSet { get; set; }
            public int? MaybeNull { get; set; }
            public eMode? MaybeMode { get; set; }
            [JsonOmitIfDefault] public int? OmitZero { get; set; }
            public DateTime When { get; set; }
            public Guid Id { get; set; }
            public IPAddress Address { get; set; }
            public string Name { get; set; }
            public Child Child { get; set; }
            public TextId Lifted { get; set; }
            public List<int> Numbers { get; set; }
            public List<eMode> Modes { get; set; }
            public int?[] Slots { get; set; }
            public HashSet<int> Set { get; set; }
            public List<Child> Children { get; set; }
            public List<TextId> LostTexts { get; set; }
            public List<NumberId> LostNumbers { get; set; }
            public Dictionary<string, int> Scores { get; set; }
            public Dictionary<eMode, int> ByMode { get; set; }
            public Dictionary<int, string> ByNumber { get; set; }
            public Dictionary<Cell, string> ByCell { get; set; }
            public Dictionary<string, TextId> LiftedByName { get; set; }
            [JsonRuntimeTypeEval] public object BoxedMode { get; set; }
            [JsonRuntimeTypeEval] public object BoxedNumber { get; set; }
            public object Slot { get; set; }
        }

        public class GeneratedBase
        {
            public virtual string Title { get; set; }
            public virtual string Password { get; set; }
            [JsonIgnore] public virtual string Secret { get; set; }
            public int Plain { get; set; }
        }

        [OptimizeAJson]
        public class GeneratedOverrides : GeneratedBase
        {
            public override string Title { get; set; }
            [JsonIgnore] public override string Password { get; set; }
            public override string Secret { get; set; }
            [JsonOmitIfDefault] public int? MaybeZero { get; set; }
            [JsonOmitIfDefault] public bool? MaybeFalse { get; set; }
            public eMode Mode { get; set; }
            public int View { get; set; }
        }

        public class IntHolder
        {
            public int Value { get; set; }
            public eMode Undefined { get; set; }
            public sbyte Tiny { get; set; }
            public Dictionary<int, int> Keys { get; set; }
        }

        // ===========================[ Tests ]===========================
        [TestMethod]
        public void Everything_StillLoads ()
        {
            // The boxed enum's type id names the app that wrote it, which reaches this enum by its registered full name
            JsonHelper.RegisterTypeId("Saved.eMode", typeof(eMode));
            Json json = JsonHelper.ParseText(kEverything);
            Everything read = JsonHelper.BuildObjectForJson<Everything>(json);

            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual(12, read.Count);
            Assert.AreEqual(-5, read.Negative);
            Assert.AreEqual(Int64.MinValue, read.Big);
            Assert.AreEqual((byte)200, read.Small);
            Assert.AreEqual(-0.25, read.Ratio);
            Assert.AreEqual(12.5m, read.Price);
            Assert.AreEqual('q', read.Letter);
            Assert.IsTrue(read.Active);
            Assert.AreEqual(eMode.Two, read.Mode);
            Assert.AreEqual(-7, read.MaybeSet);
            Assert.IsNull(read.MaybeNull);
            Assert.AreEqual(eMode.Three, read.MaybeMode);
            Assert.AreEqual(0, read.OmitZero);
            Assert.AreEqual(new DateTime(2026, 12, 23, 10, 30, 15, DateTimeKind.Utc), read.When);
            Assert.AreEqual(new Guid("7a56769a-33b6-44fd-853a-2c268eba6244"), read.Id);
            Assert.AreEqual(IPAddress.Parse("10.0.0.7"), read.Address);
            Assert.AreEqual("back\\slash \"quoted\"", read.Name);
            Assert.AreEqual(-1, read.Child.Depth);
            Assert.AreEqual("leaf", read.Child.Tag);
            Assert.AreEqual("lifted", read.Lifted.Inner);
            CollectionAssert.AreEqual(new[] { 1, -2, 3 }, read.Numbers);
            CollectionAssert.AreEqual(new[] { eMode.Three, eMode.One }, read.Modes);
            CollectionAssert.AreEqual(new int?[] { 4, null, -6 }, read.Slots);
            CollectionAssert.AreEquivalent(new[] { 8, -9 }, read.Set.ToArray());
            Assert.AreEqual(2, read.Children.Count);
            Assert.AreEqual("a", read.Children[0].Tag);
            Assert.IsNull(read.Children[1]);
            Assert.AreEqual(1, read.LostTexts.Count);
            Assert.AreEqual(String.Empty, read.LostTexts[0].Inner);
            Assert.AreEqual(1, read.LostNumbers.Count);
            Assert.AreEqual(0, read.LostNumbers[0].Inner);
            Assert.AreEqual(-1, read.Scores["low"]);
            Assert.AreEqual(9, read.Scores["high"]);
            Assert.AreEqual(2, read.ByMode[eMode.Two]);
            Assert.AreEqual("minus three", read.ByNumber[-3]);
            Assert.AreEqual("cell", read.ByCell[new Cell { Row = 1, Column = -2 }]);
            Assert.AreEqual("v", read.LiftedByName["k"].Inner);
            Assert.AreEqual(eMode.Three, read.BoxedMode);
            Assert.AreEqual(-11, read.BoxedNumber);
            Assert.AreEqual("text", read.Slot);
        }

        [TestMethod]
        public void GeneratedOverrides_StillLoad ()
        {
            Json json = JsonHelper.ParseText(kGeneratedOverrides);
            GeneratedOverrides read = JsonHelper.BuildObjectForJson<GeneratedOverrides>(json);

            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            Assert.AreEqual("t", read.Title);
            Assert.AreEqual("p", read.Password, "marked [JsonIgnore] on the override, and saved all the same");
            Assert.AreEqual("s", read.Secret, "marked [JsonIgnore] on the base, and saved all the same");
            Assert.AreEqual(4, read.Plain);
            Assert.AreEqual(eMode.Two, read.Mode);
            Assert.AreEqual(-1, read.View);
        }

        [TestMethod]
        [DataRow("en-US", kIntegersEnglish)]
        [DataRow("he-IL", kIntegersHebrew)]
        [DataRow("fa-IR", kIntegersPersian)]
        [DataRow("ar-SA", kIntegersArabic)]
        [DataRow("sv-SE", kIntegersSwedish)]
        public void NegativeIntegers_LoadUnderTheCultureThatWroteThem (string cultureName, string text)
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
                Json json = JsonHelper.ParseText(text);
                IntHolder read = JsonHelper.BuildObjectForJson<IntHolder>(json);

                Assert.IsFalse(json.HasErrors, json.GetErrorReport());
                Assert.AreEqual(-5, read.Value);
                Assert.AreEqual((eMode)(-1), read.Undefined);
                Assert.AreEqual((sbyte)-3, read.Tiny);
                Assert.AreEqual(-2, read.Keys[-1]);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [TestMethod]
        public void AFieldBehindAGetOnlyProperty_SavedNowhere_KeepsItsDefault ()
        {
            Assert.AreEqual("n", Load<JsonMemberStandInTests.Speedy>(kFieldBehind).Name);
            Assert.AreEqual("n", Load<JsonMemberStandInTests.SpeedyGen>(kFieldBehind).Name);
        }

        [TestMethod]
        public void AGetOnlyPropertyOfATypeWithNothingSettable_IsStillReportedAsUnread ()
        {
            Json json = JsonHelper.ParseText(kOnlyGetOnly);
            Assert.AreEqual(0f, JsonHelper.BuildObjectForJson<JsonMemberStandInTests.AllGetOnly>(json)._x);
            Assert.IsTrue(json.HasErrors, "the value in the text went nowhere");
        }

        [TestMethod]
        [DataRow(eMemberInheritanceOrdering.BaseFirst, kNumberThenText, kTextThenNumber)]
        [DataRow(eMemberInheritanceOrdering.DerivedFirst, kTextThenNumberDerivedFirst, kNumberThenTextDerivedFirst)]
        public void APropertyDeclaredAgain_LoadsEveryValueSavedForIt (eMemberInheritanceOrdering ordering, string namedText, string numberedText)
        {
            // The app that reads the text back is the one that wrote it, in the member order it is set to
            eMemberInheritanceOrdering previous = TypeMetadataExtensionRegistrar.DefaultMemberOrdering;
            try
            {
                TypeMetadataExtensionRegistrar.DefaultMemberOrdering = ordering;
                JsonMemberStandInTests.Named named = Load<JsonMemberStandInTests.Named>(namedText);
                Assert.AreEqual("x", named.Id);
                Assert.AreEqual(5, ((JsonMemberStandInTests.NumberedBase)named).Id);

                JsonMemberStandInTests.Numbered numbered = Load<JsonMemberStandInTests.Numbered>(numberedText);
                Assert.AreEqual(3, numbered.Id);
                Assert.AreEqual("x", ((JsonMemberStandInTests.NamedBase)numbered).Id);
            }
            finally
            {
                TypeMetadataExtensionRegistrar.DefaultMemberOrdering = previous;
            }
        }

        [TestMethod]
        public void APropertyDeclaredAgain_SavedTwiceWithTheSameValue_Loads ()
        {
            Assert.AreEqual("x", Load<JsonMemberStandInTests.NamedGen>(kGeneratedTextTwice).Id);
            Assert.AreEqual(3, Load<JsonMemberStandInTests.NumberedGen>(kGeneratedNumberTwice).Id);
            Assert.AreEqual(2, Load<JsonMemberStandInTests.DogPen>(kDerivedPet).Pet.Tricks);
            Assert.AreEqual(2, Load<JsonMemberStandInTests.DogPenGen>(kDerivedPet).Pet.Tricks);
        }

        [TestMethod]
        [DataRow(eMemberInheritanceOrdering.BaseFirst)]
        [DataRow(eMemberInheritanceOrdering.DerivedFirst)]
        public void APropertyDeclaredAgain_SavedByAGeneratedSerializer_LoadsByReflection (eMemberInheritanceOrdering ordering)
        {
            // A type that was marked [OptimizeAJson] when it was saved, and no longer is. "x" is no number for the base's Id.
            eMemberInheritanceOrdering previous = TypeMetadataExtensionRegistrar.DefaultMemberOrdering;
            try
            {
                TypeMetadataExtensionRegistrar.DefaultMemberOrdering = ordering;
                Assert.AreEqual("x", Load<JsonMemberStandInTests.Named>(kGeneratedTextTwice).Id);
                Assert.AreEqual(3, Load<JsonMemberStandInTests.Numbered>(kGeneratedNumberTwice).Id);
                Assert.AreEqual(2, Load<JsonMemberStandInTests.DogPen>(kDerivedPet).Pet.Tricks);
            }
            finally
            {
                TypeMetadataExtensionRegistrar.DefaultMemberOrdering = previous;
            }
        }

        [TestMethod]
        public void APropertyDeclaredAgain_SavedWhileItWasNull_LoadsTheBasesValueIntoIt ()
        {
            // The one value left could be either's, and what is written now is the derived one's
            JsonMemberStandInTests.Named read = Load<JsonMemberStandInTests.Named>(kOnlyTheBasesNumber);
            Assert.AreEqual("5", read.Id);
            Assert.AreEqual(0, ((JsonMemberStandInTests.NumberedBase)read).Id);
        }

        [TestMethod]
        public void MembersHoldingJson_LoadWhatFits_AndReportTheRest ()
        {
            Json json = JsonHelper.ParseText(kNodeMembers);
            JsonNodeValueTests.NodeHolder read = JsonHelper.BuildObjectForJson<JsonNodeValueTests.NodeHolder>(json);
            Assert.AreEqual(1, json.Errors.Count, json.GetErrorReport());
            Assert.IsNull(read.Doc);
            Assert.AreEqual(1, read.List.Count);
            Assert.AreEqual("5", ((JsonDocument)read.One).ValueFor("StringValue").StringValue);
            Assert.AreEqual("after", read.After);
        }

        [TestMethod]
        public void AGridWrittenFlat_IsReported_AndTheRestLoads ()
        {
            Json json = JsonHelper.ParseText(kFlatGrid);
            JsonGridArrayTests.Grids read = JsonHelper.BuildObjectForJson<JsonGridArrayTests.Grids>(json);
            Assert.IsTrue(json.HasErrors);
            Assert.IsNull(read.Numbers);
            Assert.AreEqual("after", read.After);

            json = JsonHelper.ParseText(kFlatGrid);
            JsonGridArrayTests.GridsGen readGenerated = JsonHelper.BuildObjectForJson<JsonGridArrayTests.GridsGen>(json);
            Assert.IsTrue(json.HasErrors);
            Assert.IsNull(readGenerated.Numbers);
            Assert.AreEqual("after", readGenerated.After);
        }

        // ===========================[ Helper Methods ]===========================
        private static T Load<T> (string text)
        {
            Json json = JsonHelper.ParseText(text);
            T read = JsonHelper.BuildObjectForJson<T>(json);
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());
            return read;
        }
    }
}
