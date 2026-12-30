namespace AJut.Core.UnitTests.AJsonV2
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.Text.AJson;
    using AJut.TypeManagement;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Two members for one value: a public field with a property in front of it, and a property a derived class declares again
    /// with new. Each case runs on the reflection path and through a generated serializer.
    /// </summary>
    [TestClass]
    public class JsonMemberStandInTests
    {
        // ===========================[ Test Models: fields behind properties ]===========================
        public class Speedy
        {
            public float _speed;
            public float Speed => _speed;
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class SpeedyGen
        {
            public float _speed;
            public float Speed => _speed;
            public string Name { get; set; }
        }

        public class PrivatelySet
        {
            public int count;
            public int Count { get => count; private set => count = value; }
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class PrivatelySetGen
        {
            public int count;
            public int Count { get => count; private set => count = value; }
            public string Name { get; set; }
        }

        public class ListBehind
        {
            public readonly List<int> _items = new List<int>();
            public int[] Items => _items.ToArray();
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class ListBehindGen
        {
            public readonly List<int> _items = new List<int>();
            public int[] Items => _items.ToArray();
            public string Name { get; set; }
        }

        public struct AllGetOnly
        {
            public float _x;
            public float X => _x;
        }

        [OptimizeAJson]
        public struct AllGetOnlyGen
        {
            public float _x;
            public float X => _x;
        }

        /// <summary>
        /// Every field here still stands behind its property: one comes back through the constructor, one is asked to be ignored,
        /// one can't be read back either, and one is a list that is filled through its property
        /// </summary>
        public class StillBehind
        {
            public int amount;
            public int _scratch;
            public readonly int _fixed = 7;
            public readonly List<int> _tags = new List<int>();

            [AJsonConstructor]
            public StillBehind (int amount)
            {
                this.amount = amount;
            }

            public int Amount => amount;
            [JsonIgnore] public int Scratch => _scratch;
            public int Fixed => _fixed;
            public List<int> Tags => _tags;
            public string Name { get; set; }
        }

        [OptimizeAJson]
        public class StillBehindGen
        {
            public int amount;
            public int _scratch;
            public readonly int _fixed = 7;
            public readonly List<int> _tags = new List<int>();

            [AJsonConstructor]
            public StillBehindGen (int amount)
            {
                this.amount = amount;
            }

            public int Amount => amount;
            [JsonIgnore] public int Scratch => _scratch;
            public int Fixed => _fixed;
            public List<int> Tags => _tags;
            public string Name { get; set; }
        }

        // ===========================[ Test Models: properties declared again ]===========================
        public class NumberedBase { public int Id { get; set; } }
        public class Named : NumberedBase { public new string Id { get; set; } }
        [OptimizeAJson] public class NamedGen : NumberedBase { public new string Id { get; set; } }

        public class NamedBase { public string Id { get; set; } }
        public class Numbered : NamedBase { public new int Id { get; set; } }
        [OptimizeAJson] public class NumberedGen : NamedBase { public new int Id { get; set; } }

        public class Animal { public string Name { get; set; } }
        public class Dog : Animal { public int Tricks { get; set; } }
        public class Pen { public Animal Pet { get; set; } }
        public class DogPen : Pen { public new Dog Pet { get => (Dog)base.Pet; set => base.Pet = value; } }
        [OptimizeAJson] public class DogPenGen : Pen { public new Dog Pet { get => (Dog)base.Pet; set => base.Pet = value; } }

        public class IgnoredAgain : NumberedBase { [JsonIgnore] public new string Id { get; set; } }

        public class AliasedBase { [JsonPropertyAlias("number")] public int Id { get; set; } }
        public class AliasedAgain : AliasedBase { public new string Id { get; set; } }

        public class FasterSpeedy : Speedy { public new string _speed; public new string Speed => _speed; }
        [OptimizeAJson] public class FasterSpeedyGen : Speedy { public new string _speed; public new string Speed => _speed; }

        public class ViewBase { public string Name { get; set; } public int Total => 5; }
        public class View : ViewBase { public new string Total => "derived"; }
        public class ViewHolder { [JsonIncludeReadOnlyInWrite("Total")] public View View { get; set; } }

        // ===========================[ Setup/Construction/Teardown ]===========================
        private eMemberInheritanceOrdering m_previousOrdering;

        [TestInitialize]
        public void Setup ()
        {
            m_previousOrdering = TypeMetadataExtensionRegistrar.DefaultMemberOrdering;
            TypeMetadataExtensionRegistrar.DefaultMemberOrdering = eMemberInheritanceOrdering.BaseFirst;
        }

        [TestCleanup]
        public void Teardown ()
        {
            TypeMetadataExtensionRegistrar.DefaultMemberOrdering = m_previousOrdering;
        }

        // ===========================[ Fields behind properties ]===========================
        [TestMethod]
        public void AFieldBehindAGetOnlyProperty_IsSaved ()
        {
            Speedy read = RoundTrip(new Speedy { _speed = 3, Name = "n" }, "_speed", "Name");
            Assert.AreEqual(3f, read._speed);

            SpeedyGen readGenerated = RoundTrip(new SpeedyGen { _speed = 3, Name = "n" }, "_speed", "Name");
            Assert.AreEqual(3f, readGenerated._speed);
        }

        [TestMethod]
        public void AFieldBehindAPrivatelySetProperty_IsSaved ()
        {
            PrivatelySet read = RoundTrip(new PrivatelySet { count = 4, Name = "n" }, "count", "Name");
            Assert.AreEqual(4, read.count);

            PrivatelySetGen readGenerated = RoundTrip(new PrivatelySetGen { count = 4, Name = "n" }, "count", "Name");
            Assert.AreEqual(4, readGenerated.count);
        }

        [TestMethod]
        public void AReadonlyList_BehindAPropertyThatCanNotFillIt_IsSaved ()
        {
            ListBehind source = new ListBehind { Name = "n" };
            source._items.AddRange(new[] { 1, 2 });
            CollectionAssert.AreEqual(source._items, RoundTrip(source, "_items", "Name")._items);

            ListBehindGen generated = new ListBehindGen { Name = "n" };
            generated._items.AddRange(new[] { 1, 2 });
            CollectionAssert.AreEqual(generated._items, RoundTrip(generated, "_items", "Name")._items);
        }

        [TestMethod]
        public void AFieldBehindAGetOnlyProperty_AddsToWhatWasWritten ()
        {
            // A type with nothing settable had its get-only property written, which a registered constructor may be reading
            Assert.AreEqual(3f, RoundTrip(new AllGetOnly { _x = 3 }, "_x", "X")._x);
            Assert.AreEqual(3f, RoundTrip(new AllGetOnlyGen { _x = 3 }, "_x", "X")._x);
        }

        [TestMethod]
        public void AFieldItsPropertyStandsFor_IsLeftOut ()
        {
            StillBehind source = new StillBehind(5) { _scratch = 6, Name = "n" };
            source._tags.Add(1);
            StillBehind read = RoundTrip(source, "Amount", "Tags", "Name");
            Assert.AreEqual(5, read.amount);
            CollectionAssert.AreEqual(source._tags, read._tags);

            StillBehindGen generated = new StillBehindGen(5) { _scratch = 6, Name = "n" };
            generated._tags.Add(1);
            StillBehindGen readGenerated = RoundTrip(generated, "Amount", "Tags", "Name");
            Assert.AreEqual(5, readGenerated.amount);
            CollectionAssert.AreEqual(generated._tags, readGenerated._tags);
        }

        // ===========================[ Properties declared again ]===========================
        [TestMethod]
        public void APropertyDeclaredAgain_IsWrittenOnce_AndReadBack ()
        {
            Named named = new Named { Id = "x" };
            ((NumberedBase)named).Id = 5;
            Assert.AreEqual("x", RoundTrip(named, "Id").Id);
            Assert.AreEqual("x", RoundTrip(new NamedGen { Id = "x" }, "Id").Id);

            Numbered numbered = new Numbered { Id = 3 };
            ((NamedBase)numbered).Id = "x";
            Assert.AreEqual(3, RoundTrip(numbered, "Id").Id);
            Assert.AreEqual(3, RoundTrip(new NumberedGen { Id = 3 }, "Id").Id);
        }

        [TestMethod]
        public void APropertyDeclaredAgainAsADerivedType_IsReadBackAsThatType ()
        {
            Assert.AreEqual(2, RoundTrip(new DogPen { Pet = new Dog { Name = "rex", Tricks = 2 } }, "Pet").Pet.Tricks);
            Assert.AreEqual(2, RoundTrip(new DogPenGen { Pet = new Dog { Name = "rex", Tricks = 2 } }, "Pet").Pet.Tricks);
        }

        [TestMethod]
        public void APropertyDeclaredAgain_LeavesTheBasesAlone_WhenItDoesNotTakeItsKey ()
        {
            IgnoredAgain ignored = new IgnoredAgain { Id = "x" };
            ((NumberedBase)ignored).Id = 5;
            Assert.AreEqual(5, ((NumberedBase)RoundTrip(ignored, "Id")).Id);

            AliasedAgain aliased = new AliasedAgain { Id = "x" };
            ((AliasedBase)aliased).Id = 5;
            AliasedAgain read = RoundTrip(aliased, "number", "Id");
            Assert.AreEqual("x", read.Id);
            Assert.AreEqual(5, ((AliasedBase)read).Id);
        }

        [TestMethod]
        public void AFieldDeclaredAgain_BehindAPropertyDeclaredAgain_IsWrittenOnce ()
        {
            FasterSpeedy source = new FasterSpeedy { _speed = "fast", Name = "n" };
            ((Speedy)source)._speed = 3;
            Assert.AreEqual("fast", RoundTrip(source, "Name", "_speed")._speed);
            Assert.AreEqual("fast", RoundTrip(new FasterSpeedyGen { _speed = "fast", Name = "n" }, "_speed", "Name")._speed);
        }

        [TestMethod]
        public void AReadOnlyInclude_NamingAPropertyDeclaredAgain_WritesTheDerivedOne ()
        {
            ViewHolder holder = new ViewHolder { View = new View() };
            JsonDocument written = (JsonDocument)JsonHelper.BuildJsonForObject(holder).Data;
            Assert.AreEqual("derived", ((JsonDocument)written.ValueFor("View")).ValueFor("Total").StringValue);
        }

        // ===========================[ Helper Methods ]===========================
        private static T RoundTrip<T> (T source, params string[] expectedKeys)
        {
            Assert.AreEqual(typeof(T).Name.EndsWith("Gen"), AJsonGeneratedDispatch.IsRegistered(typeof(T)), typeof(T).Name);
            string text = JsonHelper.BuildJsonForObject(source).ToString();
            Json json = JsonHelper.ParseText(text);
            CollectionAssert.AreEqual(expectedKeys, ((JsonDocument)json.Data).AllKeys().ToArray(), text);

            T read = JsonHelper.BuildObjectForJson<T>(json);
            Assert.IsFalse(json.HasErrors, $"{json.GetErrorReport()}\n{text}");
            return read;
        }
    }
}
