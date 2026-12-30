namespace AJut.Text.AJson.SourceGenerators.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using AJut.Text.AJson;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// [OptimizeAJson] on a generic type. There is no serializer for Box&lt;T&gt; itself, so the generator writes one for each
    /// closed use it finds: Box&lt;int&gt;, Box&lt;string&gt; and so on.
    /// </summary>
    [TestClass]
    public class GeneratedGenericTests
    {
        private const string kBoxSource = @"
using System;
using System.Collections.Generic;
using AJut.Text.AJson;
namespace GenericNs
{
    public enum eMood { Calm, Busy }
    public class Inner { public string Tag { get; set; } }

    [OptimizeAJson]
    public class Box<T>
    {
        public T Value { get; set; }
        public string Label { get; set; }
    }
";

        // ===========================[ Which closed uses are found ]===========================

        [TestMethod]
        public void Generator_FindsClosedUsesWrittenInCode ()
        {
            Assembly fixture = FixtureAssemblies.LoadWithGeneratedSerializers(kBoxSource + @"
    public class IntBox : Box<int> { }
    public static class Uses
    {
        public static Box<string> g_field;
        public static object MakeOne () => new Box<Guid>();
        public static Type NameOne () => typeof(Box<long>);
        public static List<Box<bool>> g_asAnArgument;
        public static Box<List<int>[]> g_ofAnotherGeneric;
        public static Box<T> StillOpen<T> () => null;
    }
}", "Generic_WrittenInCode");

            Type box = fixture.GetType("GenericNs.Box`1", throwOnError: true)!;
            foreach (Type argument in new[] { typeof(int), typeof(string), typeof(Guid), typeof(long), typeof(bool), typeof(List<int>[]) })
            {
                Assert.IsTrue(AJsonGeneratedDispatch.IsRegistered(box.MakeGenericType(argument)), $"Box<{argument}>");
            }

            Assert.IsFalse(AJsonGeneratedDispatch.IsRegistered(box.MakeGenericType(typeof(double))), "used nowhere");
        }

        [TestMethod]
        public void Generator_FindsAClosedUseOfATypeNestedInAGeneric ()
        {
            Assembly fixture = FixtureAssemblies.LoadWithGeneratedSerializers(@"
using AJut.Text.AJson;
namespace GenericNs
{
    public class Outer<T>
    {
        [OptimizeAJson] public class Inside { public T Value { get; set; } }
    }

    public static class Uses { public static Outer<int>.Inside g_field; }
}", "Generic_NestedInGeneric");

            object inside = Activator.CreateInstance(fixture.GetType("GenericNs.Outer`1+Inside", throwOnError: true)!.MakeGenericType(typeof(int)))!;
            Set(inside, "Value", 4);
            Assert.AreEqual(4, Get(RoundTrip(inside), "Value"));
        }

        [TestMethod]
        public void Generator_FindsClosedUsesInAReferencedAssembly_ThroughTheMembersOfOptedInTypes ()
        {
            // Nothing in the consumer names Box<Guid> or Box<int>. The first is a member of a type it opts in, and the second is a
            //  member of the plain type that member holds, once its own T is filled in.
            byte[] library = TestCompilation.EmitToImage(TestCompilation.Build(kBoxSource + @"
    public class Wrapper<T> { public List<Box<T>> Boxes { get; set; } }
    public class Holder
    {
        public Box<Guid> Id { get; set; }
        public Wrapper<int> Wrapped { get; set; }
        [JsonIgnore] public Box<long> Ignored { get; set; }
    }
}", "Generic_MembersLibrary"));
            CSharpCompilation consumer = TestCompilation.Build(@"
[assembly: AJut.Text.AJson.OptimizeAJson(typeof(GenericNs.Holder))]
namespace ConsumerNs { public class Unrelated { } }", "Generic_MembersConsumer", MetadataReference.CreateFromImage(library));

            string[] generated = GeneratedTypeNames(consumer);

            CollectionAssert.Contains(generated, "global::GenericNs.Box<global::System.Guid>");
            CollectionAssert.Contains(generated, "global::GenericNs.Box<int>");
            CollectionAssert.DoesNotContain(generated, "global::GenericNs.Box<long>");
        }

        [TestMethod]
        public void Generator_FindsClosedUsesOfAGenericTypeFromAReferencedAssembly ()
        {
            byte[] library = TestCompilation.EmitToImage(TestCompilation.Build(kBoxSource + "}", "Generic_DefinitionLibrary"));
            CSharpCompilation consumer = TestCompilation.Build(@"
namespace ConsumerNs
{
    public enum eOwn { One, Two }
    public class Uses { public GenericNs.Box<eOwn> Own { get; set; } }
}", "Generic_DefinitionConsumer", MetadataReference.CreateFromImage(library));

            CollectionAssert.AreEqual(new[] { "global::GenericNs.Box<global::ConsumerNs.eOwn>" }, GeneratedTypeNames(consumer));
        }

        [TestMethod]
        public void Generator_AGenericTypeThatHoldsALargerOneOfItself_Finishes ()
        {
            // Box<int> holds a Box<Box<int>>, which holds a Box<Box<Box<int>>>, and so on for ever
            string[] generated = GeneratedTypeNames(TestCompilation.Build(@"
using AJut.Text.AJson;
namespace GenericNs
{
    [OptimizeAJson] public class Growing<T> { public T Value { get; set; } public Growing<Growing<T>> Next { get; set; } }
    public class Uses { public Growing<int> Start { get; set; } }
}", "Generic_Growing"));

            CollectionAssert.Contains(generated, "global::GenericNs.Growing<int>");
            CollectionAssert.Contains(generated, "global::GenericNs.Growing<global::GenericNs.Growing<int>>");
        }

        // ===========================[ Closed uses left to reflection ]===========================

        [TestMethod]
        public void Generator_LeavesAClosedUseItCannotName ()
        {
            string[] generated = GeneratedTypeNames(TestCompilation.Build(kBoxSource + @"
    public class Uses
    {
        private class Hidden { public int A { get; set; } }
        private Box<Hidden> m_hidden;
        private Box<List<Hidden[]>> m_deeper;
        internal class Reachable { public int A { get; set; } }
        internal Box<Reachable> m_reachable;
    }

    file class FileOnly { public int A { get; set; } }
    file class FileUses { public Box<FileOnly> Own { get; set; } }

    [OptimizeAJson] public abstract class NeverMade<T> { public T Value { get; set; } }
    public class Made : NeverMade<int> { }
}", "Generic_CannotName"));

            CollectionAssert.AreEqual(new[] { "global::GenericNs.Box<global::GenericNs.Uses.Reachable>" }, generated);
        }

        [TestMethod]
        public void Generator_WarnsAboutAClosedUseItCannotGenerate_AndReflectionStillReadsIt ()
        {
            CSharpCompilation compilation = TestCompilation.Build(kBoxSource + @"
    public interface IThing { }
    public static class Uses
    {
        public static Box<IThing> g_thing;
        public static Box<int> g_number;
    }
}", "Generic_CannotGenerate");
            GeneratorDriverRunResult result = Run(compilation);

            Diagnostic reported = result.Diagnostics.Single();
            Assert.AreEqual("AJSON010", reported.Id);
            Assert.AreEqual(DiagnosticSeverity.Warning, reported.Severity);
            StringAssert.Contains(reported.GetMessage(), "Box<IThing>");
            Assert.AreEqual("Box<IThing>", reported.Location.SourceTree!.GetText().ToString(reported.Location.SourceSpan), "It points at the use");

            Assembly fixture = FixtureAssemblies.Load(FixtureAssemblies.CompileWithGeneratedSerializers(compilation));
            Type boxOfThing = fixture.GetType("GenericNs.Box`1", throwOnError: true)!.MakeGenericType(fixture.GetType("GenericNs.IThing", throwOnError: true)!);
            Assert.IsFalse(AJsonGeneratedDispatch.IsRegistered(boxOfThing));
            object read = JsonHelper.BuildObjectForJson(boxOfThing, JsonHelper.ParseText("{ \"Label\": \"kept\" }"));
            Assert.AreEqual("kept", Get(read, "Label"));
        }

        [TestMethod]
        public void Generator_ReportsAGenericTypeNothingCanBuild_OnceAndOnTheType ()
        {
            GeneratorDriverRunResult result = Run(TestCompilation.Build(@"
using AJut.Text.AJson;
namespace GenericNs
{
    [OptimizeAJson] public class NoWayIn<T> { public NoWayIn (T value) { Value = value; } public T Value { get; } }
    public static class Uses { public static NoWayIn<int> g_one; public static NoWayIn<string> g_two; }
}", "Generic_NoConstructor"));

            Diagnostic reported = result.Diagnostics.Single();
            Assert.AreEqual("AJSON001", reported.Id);
            Assert.AreEqual(0, result.GeneratedTrees.Length);
        }

        [TestMethod]
        public void Generator_AGenericTypeUsedNowhere_ReportsAndGeneratesNothing ()
        {
            GeneratorDriverRunResult result = Run(TestCompilation.Build(kBoxSource + "}", "Generic_Unused"));

            Assert.AreEqual(0, result.Diagnostics.Length, string.Join("\n", result.Diagnostics));
            Assert.AreEqual(0, result.GeneratedTrees.Length);
        }

        // ===========================[ What the generated serializers do ]===========================

        [TestMethod]
        public void GeneratedReader_RoundTrips_GenericTypesOfEveryConstruction ()
        {
            // An init-only property, a positional record's constructor and a private marked constructor are each called in a way of
            //  their own, and each is declared in terms of T
            Assembly fixture = FixtureAssemblies.LoadWithGeneratedSerializers(@"
using System;
using AJut.Text.AJson;
namespace GenericNs
{
    [OptimizeAJson] public class InitBox<T> where T : IComparable<T> { public T Value { get; init; } }
    [OptimizeAJson] public struct InitStruct<T> { public T Value { get; init; } }
    [OptimizeAJson] public record Positional<T> (T Value);
    [OptimizeAJson]
    public class Guarded<T, TOther>
        where TOther : struct
    {
        [AJsonConstructor] private Guarded (T value, TOther other) { Value = value; Other = other; }
        public T Value { get; }
        public TOther Other { get; }
        public static Guarded<T, TOther> Make (T value, TOther other) => new Guarded<T, TOther>(value, other);
    }

    public static class Uses
    {
        public static InitBox<int> g_init;
        public static InitStruct<int> g_struct;
        public static Positional<int> g_positional;
        public static Guarded<int, bool> g_guarded;
    }
}", "Generic_Constructions");

            foreach (string name in new[] { "InitBox", "InitStruct" })
            {
                object source = Activator.CreateInstance(fixture.GetType($"GenericNs.{name}`1", throwOnError: true)!.MakeGenericType(typeof(int)))!;
                Set(source, "Value", 12);
                Assert.AreEqual(12, Get(RoundTrip(source), "Value"), name);
            }

            object positional = Activator.CreateInstance(fixture.GetType("GenericNs.Positional`1", throwOnError: true)!.MakeGenericType(typeof(int)), 13)!;
            Assert.AreEqual(13, Get(RoundTrip(positional), "Value"));

            Type guardedType = fixture.GetType("GenericNs.Guarded`2", throwOnError: true)!.MakeGenericType(typeof(int), typeof(bool));
            object guarded = RoundTrip(guardedType.GetMethod("Make")!.Invoke(null, new object[] { 14, true })!);
            Assert.AreEqual(14, Get(guarded, "Value"));
            Assert.AreEqual(true, Get(guarded, "Other"));
        }

        [TestMethod]
        public void Generator_ClosedUsesWhoseNamesReadAlike_EachGetASerializer ()
        {
            // Written with only letters, digits and underscores, both of these are Box_GenericNs_One_Two_
            string[] generated = GeneratedTypeNames(TestCompilation.Build(kBoxSource + @"
    public class One { public class Two { public int A { get; set; } } }
    public class One_Two { public int B { get; set; } }
    public static class Uses { public static Box<One.Two> g_nested; public static Box<One_Two> g_flat; }
}", "Generic_NamesAlike"));

            Assert.AreEqual(2, generated.Length, string.Join(", ", generated));
        }

        [TestMethod]
        [DataRow("Number")]
        [DataRow("Text")]
        [DataRow("MaybeSet")]
        [DataRow("MaybeNull")]
        [DataRow("Mood")]
        [DataRow("List")]
        [DataRow("Dictionary")]
        [DataRow("Complex")]
        [DataRow("BoxOfBox")]
        [DataRow("RuntimeTyped")]
        public void Generated_ClosedGeneric_WritesTheSameTextAsReflection (string memberName)
        {
            // The attribute moves a type off reflection, so what is already saved has to come back, and what is saved next has to
            //  be the same text
            const string kHolders = @"
    public class Holders
    {
        public Box<int> Number { get; set; } = new Box<int> { Value = 12, Label = ""twelve"" };
        public Box<string> Text { get; set; } = new Box<string> { Value = ""a \""quoted\"" value"" };
        public Box<int?> MaybeSet { get; set; } = new Box<int?> { Value = 0 };
        public Box<int?> MaybeNull { get; set; } = new Box<int?> { Label = ""no value"" };
        public Box<eMood> Mood { get; set; } = new Box<eMood> { Value = eMood.Busy };
        public Box<List<int>> List { get; set; } = new Box<List<int>> { Value = new List<int> { 3, 1, 2 } };
        public Box<Dictionary<string, double>> Dictionary { get; set; } = new Box<Dictionary<string, double>> { Value = new Dictionary<string, double> { [""half""] = 0.5 } };
        public Box<Inner> Complex { get; set; } = new Box<Inner> { Value = new Inner { Tag = ""tagged"" } };
        public Box<Box<int>> BoxOfBox { get; set; } = new Box<Box<int>> { Value = new Box<int> { Value = 5 } };
        public RuntimeTyped RuntimeTyped { get; set; } = new RuntimeTyped { Slot = new Box<int> { Value = 6 } };
    }

    public class RuntimeTyped { [JsonRuntimeTypeEval] public object Slot { get; set; } }
}";
            // The same assembly name for both, since a runtime type's id in the json names its assembly
            Assembly generated = FixtureAssemblies.LoadWithGeneratedSerializers(kBoxSource + kHolders, "Generic_Parity");
            Assembly reflection = FixtureAssemblies.LoadWithoutGenerator(kBoxSource + kHolders, "Generic_Parity");
            object fromGenerated = _Get(generated);
            object fromReflection = _Get(reflection);
            if (memberName != "RuntimeTyped")
            {
                Assert.IsTrue(AJsonGeneratedDispatch.IsRegistered(fromGenerated.GetType()));
                Assert.IsFalse(AJsonGeneratedDispatch.IsRegistered(fromReflection.GetType()));
            }

            string expected = JsonHelper.BuildJsonForObject(fromReflection).ToString();
            Assert.AreEqual(expected, JsonHelper.BuildJsonForObject(fromGenerated).ToString());

            // A runtime type is read back by finding it by name, which neither path can do for a fixture, since a fixture is
            //  loaded where a name isn't looked for
            if (memberName == "RuntimeTyped")
            {
                Json unresolved = JsonHelper.ParseText(expected);
                JsonHelper.BuildObjectForJson(fromReflection.GetType(), unresolved);
                Assert.IsTrue(unresolved.HasErrors, "Reflection can read a fixture's runtime type, so the generated reader should be checked too");
                return;
            }

            // Text reflection wrote, read by the generated reader and written again
            Json parsed = JsonHelper.ParseText(expected);
            object readBack = JsonHelper.BuildObjectForJson(fromGenerated.GetType(), parsed);
            Assert.IsFalse(parsed.HasErrors, parsed.GetErrorReport());
            Assert.AreEqual(expected, JsonHelper.BuildJsonForObject(readBack).ToString());

            object _Get (Assembly _fixture) => Get(Activator.CreateInstance(_fixture.GetType("GenericNs.Holders", throwOnError: true)!)!, memberName)!;
        }

        // ===========================[ Helpers ]===========================

        private static GeneratorDriverRunResult Run (CSharpCompilation compilation) => CSharpGeneratorDriver.Create(new AJsonSourceGenerator()).RunGenerators(compilation).GetRunResult();

        /// <summary>
        /// The types a serializer was generated for, in order, after checking that the generator reports nothing and its output compiles
        /// </summary>
        private static string[] GeneratedTypeNames (CSharpCompilation compilation)
        {
            const string kRegistration = "AJsonGeneratedDispatch.Register(typeof(";
            GeneratorDriverRunResult result = Run(compilation);
            Assert.AreEqual(0, result.Diagnostics.Length, string.Join("\n", result.Diagnostics));
            FixtureAssemblies.CompileWithGeneratedSerializers(compilation);

            return result.GeneratedTrees
                .Select(t => t.ToString())
                .Where(t => t.Contains(kRegistration))
                .Select(t => t.Substring(t.IndexOf(kRegistration, StringComparison.Ordinal) + kRegistration.Length))
                .Select(t => t.Substring(0, t.IndexOf("), Write", StringComparison.Ordinal)))
                .Where(name => name.Contains('<'))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        private static object RoundTrip (object source)
        {
            Assert.IsTrue(AJsonGeneratedDispatch.IsRegistered(source.GetType()), $"No generated serializer is registered for {source.GetType()}, so this would only test the reflection path");
            Json parsed = JsonHelper.ParseText(JsonHelper.BuildJsonForObject(source).ToString());
            object readBack = JsonHelper.BuildObjectForJson(source.GetType(), parsed);
            Assert.IsFalse(parsed.HasErrors, parsed.GetErrorReport());
            return readBack;
        }

        private static void Set (object target, string property, object? value) => target.GetType().GetProperty(property)!.SetValue(target, value);
        private static object? Get (object target, string property) => target.GetType().GetProperty(property)!.GetValue(target);
    }
}
