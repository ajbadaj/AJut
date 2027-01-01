namespace AJut.Text.AJson
{
    using System;
    using System.Collections;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using AJut;
    using AJut.IO;
    using AJut.TypeManagement;

    // The reflection path uses Type.GetProperties / Type.GetFields / Activator.CreateInstance
    // throughout. Each Type-taking entry point carries a DynamicallyAccessedMembers annotation
    // so the IL trimmer keeps the relevant members. The kReflectionRequirements constant
    // (PublicProperties + PublicFields + PublicParameterlessConstructor) is the minimum set the
    // reflection path needs - properties and fields to walk, parameterless ctor to construct.
    // Source-generator-handled types do not need these; they pre-emit explicit code referencing
    // each member by name.

    /// <summary>
    /// Public entry point for V2 AJson - parsing, building, and POCO conversion.
    /// </summary>
    public static class JsonHelper
    {
        /// <summary>
        /// The AJson text format this AJson writes into its version marker
        /// (<see cref="JsonDocument.kAJsonVersionIndicator"/>). 2 is the first: strings escaped to
        /// the JSON spec, DateTimes as round-trip ISO 8601, public fields written as well as
        /// properties, which puts the System.Numerics vectors and matrices down as documents of
        /// their components, and a get-only member left out unless the reader can get it back (see
        /// <see cref="JsonBuilderSettings.UseReadonlyObjectProperties"/>). It also writes the .NET
        /// types a <see cref="JsonValueConverter"/> covers in their own shape (DateTimeOffset,
        /// DateOnly and TimeOnly as ISO 8601, byte[] as base64, Complex as its two parts, a type
        /// that formats and parses itself as its text), a dictionary whose keys are single values
        /// as an object of its entries, and every number bare, in an array as well. Text with no
        /// marker reads as 0.
        /// </summary>
        public const int kCurrentAJsonVersion = 2;

        // The converters by the type each converts, AJson's own registered first. The parsable fallbacks are made the first
        //  time a type is looked up and kept, null included for a type that has none, so the interface check runs once per type.
        private static readonly ConcurrentDictionary<Type, JsonValueConverter> g_converters = JsonBuiltInConverters.CreateTable();
        private static readonly ConcurrentDictionary<Type, JsonValueConverter> g_parsableFallbacks
            = new ConcurrentDictionary<Type, JsonValueConverter>();

        // Types already logged as written with nothing, so each is logged once
        private static readonly ConcurrentDictionary<Type, byte> g_typesLoggedAsWrittenEmpty = new ConcurrentDictionary<Type, byte>();

        // Types already logged as having no reflection path on a platform without dynamic code, so each is logged once
        private static readonly ConcurrentDictionary<Type, byte> g_typesLoggedAsNeedingGeneration = new ConcurrentDictionary<Type, byte>();

        // [JsonIncludeReadOnlyInWrite] names already logged as writing nothing, by type and name, so each is logged once
        private static readonly ConcurrentDictionary<string, byte> g_readOnlyIncludesLogged = new ConcurrentDictionary<string, byte>();

        // Per-type reflection caches. Bounded by Type identity (assembly-bounded), no leak risk.
        // ConcurrentDictionary chosen for thread-safety in case AJson is called concurrently.
        // The lists depend on TypeMetadataExtensionRegistrar state as well as on the Type, so the
        // registrar invalidates them whenever a registration changes (InvalidateMemberCachesFor).
        // Making a member set asks the constructor route, which asks for the member list, which is why
        // they are two caches: a GetOrAdd factory that asked its own cache for the same type would recurse.
        private static readonly ConcurrentDictionary<Type, DataMember[]> g_memberCache
            = new ConcurrentDictionary<Type, DataMember[]>();
        private static readonly ConcurrentDictionary<Type, MemberSet> g_memberSetCache
            = new ConcurrentDictionary<Type, MemberSet>();

        // ===============================[ AJson Version ]===========================
        /// <summary>
        /// Whether text written from a <see cref="Json"/> carries the AJson version marker, unless
        /// the build's <see cref="JsonBuilderSettings.WriteAJsonVersion"/> or the json's own
        /// <see cref="Json.WriteAJsonVersion"/> says otherwise. On by default.
        /// </summary>
        public static bool WriteAJsonVersion { get; set; } = true;

        /// <summary>
        /// The default for <see cref="ParserRules.WarnIfAJsonVersionBelow"/>: a read of a root
        /// document whose AJson version is below this logs a warning. 0, the default, never warns,
        /// since a reader cannot know whether the writer had the marker on.
        /// </summary>
        public static int WarnIfAJsonVersionBelow { get; set; } = 0;

        // ===============================[ Converters ]===========================
        /// <summary>
        /// Registers <paramref name="converter"/> as how its <see cref="JsonValueConverter.TargetType"/> is written and read,
        /// replacing any converter already registered for that type, AJson's own included
        /// </summary>
        public static void RegisterConverter (JsonValueConverter converter)
        {
            if (converter == null)
            {
                throw new ArgumentNullException(nameof(converter));
            }

            g_converters[converter.TargetType] = converter;
            g_parsableFallbacks.TryRemove(converter.TargetType, out _);
        }

        /// <summary>
        /// Removes the converter registered for <paramref name="targetType"/>, AJson's own included, so the type is written and
        /// read the way it would be without one
        /// </summary>
        /// <returns>True if a converter was registered for it</returns>
        public static bool UnregisterConverter (Type targetType)
        {
            return g_converters.TryRemove(targetType, out _);
        }

        /// <summary>
        /// The converter for <paramref name="type"/>: one registered for it exactly, then one registered for the generic type
        /// it is made from, then the fallback for a type that writes and reads itself as text (one implementing IFormattable
        /// and IParsable of itself)
        /// </summary>
        public static bool TryGetConverterFor (Type type, out JsonValueConverter converter)
        {
            if (g_converters.TryGetValue(type, out converter))
            {
                return true;
            }

            if (type.IsGenericType && g_converters.TryGetValue(type.GetGenericTypeDefinition(), out converter))
            {
                return true;
            }

            if (IsPrivateIPAddressType(type))
            {
                return g_converters.TryGetValue(typeof(IPAddress), out converter);
            }

            converter = g_parsableFallbacks.GetOrAdd(type, static t => JsonBuiltInConverters.TryMakeParsableConverter(t));
            return converter != null;
        }

        /// <summary>
        /// Whether <paramref name="type"/> is the private subclass .NET makes IPAddress.Loopback, Any, Broadcast and None from. It
        /// is only there to make those four read-only, so AJson writes and reads one as the IPAddress it is.
        /// </summary>
        /// <remarks>
        /// The converter for any base type is deliberately not used for its subclasses. A subclass can have members of its own,
        /// which are written today and would be lost.
        /// </remarks>
        internal static bool IsPrivateIPAddressType (Type type) => !type.IsVisible && type.IsSubclassOf(typeof(IPAddress));

        /// <summary>
        /// Whether a converter is registered for <paramref name="type"/> or the generic type it is made from, AJson's own
        /// included, as opposed to the parsable fallback
        /// </summary>
        internal static bool IsRegisteredConverterFor (Type type)
        {
            return g_converters.ContainsKey(type)
                || (type.IsGenericType && g_converters.ContainsKey(type.GetGenericTypeDefinition()));
        }

        // ===============================[ Type ID Registration ]===========================
        public static void RegisterTypeId<T> (string id)
        {
            TypeIdRegistrar.RegisterTypeId<T>(id);
        }

        public static void RegisterTypeId (string id, Type type)
        {
            TypeIdRegistrar.RegisterTypeId(id, type);
        }

        // ===============================[ Parse Entry Points ]===========================
        public static Json ParseText (string jsonText, ParserRules rules = null)
        {
            if (jsonText == null)
            {
                Json failed = new Json();
                failed.AddError("Null source text provided");
                return failed;
            }
            return JsonReader.Parse(jsonText.AsSpan(), rules);
        }

        public static Json ParseText (ReadOnlySpan<char> jsonText, ParserRules rules = null)
        {
            return JsonReader.Parse(jsonText, rules);
        }

        public static Json ParseFile (string filePath, ParserRules rules = null)
        {
            if (PathHelpers.IsValidAsPath(filePath) && File.Exists(filePath))
            {
                return ParseText(File.ReadAllText(filePath), rules);
            }

            Json failed = new Json();
            failed.AddError($"File path '{filePath ?? "<null>"}' does not exist on disk, or is an invalid path");
            return failed;
        }

        public static Json ParseFile (Stream jsonFileStream, ParserRules rules = null)
        {
            // leaveOpen=true - the caller still owns the stream after we're done reading.
            using (StreamReader reader = new StreamReader(jsonFileStream, System.Text.Encoding.UTF8, true, 1024, leaveOpen: true))
            {
                return ParseText(reader.ReadToEnd(), rules);
            }
        }

        // ===============================[ Build Entry Points ]===========================
        public static JsonBuilder MakeRootBuilder (JsonBuilderSettings settings = null)
        {
            return new JsonBuilder(settings ?? JsonBuilderSettings.Default);
        }

        internal static JsonBuilder MakeValueBuilder (object value, JsonBuilderSettings settings = null)
        {
            return new JsonBuilder(settings, value);
        }

        public static Json BuildJsonForObject (object instance, JsonBuilderSettings settings = null)
        {
            JsonBuilder output = MakeRootBuilder(settings);
            if (instance != null)
            {
                FillOutJsonBuilderForObject(instance, output);
            }
            return output.Finalize();
        }

        public static Json BuildJsonForObject<T> (T instance, JsonBuilderSettings settings = null)
        {
            return BuildJsonForObject((object)instance, settings);
        }

        // ===============================[ Data Classification ]===========================
        // What json node a clr object maps to when built - a scalar value, an array, or a document.
        // Same three-way split FillOutJsonBuilderForObject walks (simple value, then IEnumerable,
        // then document), pulled out so the value-builder can decide up front whether to start as a
        // value or hold off for StartDocument / StartArray.
        public static bool IsValueData (object value, JsonBuilderSettings settings = null)
        {
            if (value == null)
            {
                return false;
            }

            settings = settings ?? JsonBuilderSettings.Default;
            return IsWrittenAsTheJsonItIs(value, settings)
                ? ((JsonValue)value).IsValue
                : settings.TryGetJsonValueStringMakerFor(value.GetType()) != null;
        }

        /// <summary>
        /// Not a value, and either a <see cref="JsonValueConverter"/> writes it as an array, or it has no converter and is
        /// <see cref="IEnumerable"/>. Json is an array only when it is a <see cref="JsonArray"/>.
        /// </summary>
        public static bool IsArrayData (object value, JsonBuilderSettings settings = null)
        {
            if (value == null || IsValueData(value, settings))
            {
                return false;
            }

            // A JsonDocument is IEnumerable too
            if (IsWrittenAsTheJsonItIs(value, settings ?? JsonBuilderSettings.Default))
            {
                return ((JsonValue)value).IsArray;
            }

            if (TryGetConverterFor(value.GetType(), out JsonValueConverter converter))
            {
                return converter.WrittenShape == eJsonValueShape.Array;
            }

            return (value is IEnumerable)
                && !IsDictionaryWrittenAsDocument(value, settings ?? JsonBuilderSettings.Default, out _, out _);
        }

        public static bool IsDocumentData (object value, JsonBuilderSettings settings = null)
        {
            return value != null
                && !IsValueData(value, settings)
                && !IsArrayData(value, settings);
        }

        /// <summary>
        /// Whether <paramref name="value"/> is json already, and nothing registered for its type says to write it some other way
        /// </summary>
        private static bool IsWrittenAsTheJsonItIs (object value, JsonBuilderSettings settings)
        {
            return value is JsonValue
                && settings.TryGetRegisteredStringMakerFor(value.GetType()) == null
                && !TryGetConverterFor(value.GetType(), out _);
        }

        // ===============================[ Object-from-Json Entry Points ]===========================
        private const DynamicallyAccessedMemberTypes kReflectionRequirements
            = DynamicallyAccessedMemberTypes.PublicProperties
            | DynamicallyAccessedMemberTypes.PublicFields
            | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

        // The reasons behind the reflection-path suppressions below, where a Type comes from somewhere the trimmer can't follow
        private const string kNestedTypeJustification = "Reflection-path read or write of a member, element or argument type the consumer's own type declares; the trim-safe path is [OptimizeAJson] on that type, or DynamicallyAccessedMembers on it.";
        private const string kInterfaceCheckJustification = "Only checks for a framework collection interface this code uses, and the trimmer keeps an interface implementation when the interface itself is used.";

        // What a KeyValuePair the reflection path can't write is reported with, since the pair itself can't be marked
        //  [OptimizeAJson]: the serializer generated for a type that holds the dictionary writes its pairs
        private const string kKeyValuePairRemedy = "A dictionary whose keys are not each a single value is written as Key and Value pairs, and there only a generated serializer writes those: make the dictionary a member of an [OptimizeAJson] type.";

        // One value that can't be read (a renamed enum member, a fraction where a whole number goes) costs only itself: the rest
        //  is loaded, and the caller is told. With a Json to report to, the value goes on its errors. Handed only a JsonValue
        //  there is nowhere to report, so once everything readable is loaded, one FormatException names all of them.

        /// <summary>
        /// Builds a <typeparamref name="T"/> from <paramref name="sourceJson"/>. A value that can't be read is reported on
        /// <paramref name="sourceJson"/>'s errors and everything else is loaded, so check <see cref="AJut.Storage.Result.HasErrors"/>
        /// after, and before saving over the source.
        /// </summary>
        public static T BuildObjectForJson<[DynamicallyAccessedMembers(kReflectionRequirements)] T> (Json sourceJson, JsonInterpreterSettings settings = null)
        {
            object built = BuildObjectForJson(typeof(T), sourceJson, settings);
            return built == null ? default : (T)built;
        }

        /// <summary>
        /// Builds a <typeparamref name="T"/> from <paramref name="sourceJsonValue"/>
        /// </summary>
        /// <exception cref="FormatException">
        /// Values in the json can't be read, all of them named. Pass the <see cref="Json"/> instead to load the rest.
        /// </exception>
        public static T BuildObjectForJson<[DynamicallyAccessedMembers(kReflectionRequirements)] T> (JsonValue sourceJsonValue, JsonInterpreterSettings settings = null)
        {
            Json report = new Json();
            TryReadAs(sourceJsonValue, settings, report, out T built);
            ThrowIfAnyUnreadable(report);
            return built;
        }

        /// <summary>
        /// Builds a <typeparamref name="T"/> from each item in <paramref name="sourceJsonArray"/>
        /// </summary>
        /// <exception cref="FormatException">Values in the json can't be read, all of them named</exception>
        public static List<T> BuildObjectListForJson<[DynamicallyAccessedMembers(kReflectionRequirements)] T> (JsonArray sourceJsonArray, JsonInterpreterSettings settings = null)
        {
            Json report = new Json();
            List<T> list = new List<T>(sourceJsonArray.Count);
            foreach (JsonValue value in sourceJsonArray)
            {
                TryReadAs(value, settings, report, out T built);
                list.Add(built);
            }

            ThrowIfAnyUnreadable(report);
            return list;
        }

        /// <summary>
        /// Builds the type <paramref name="sourceJson"/>'s "__type" names, or gives null when it names none that is registered. A
        /// value that can't be read is reported on <paramref name="sourceJson"/>'s errors and everything else is loaded.
        /// </summary>
        public static object BuildObjectForTypedJson (Json sourceJson, JsonInterpreterSettings settings = null)
        {
            return TryGetRegisteredTypeOf(sourceJson.Data, out Type objectType) ? BuildObjectForJson(objectType, sourceJson, settings) : null;
        }

        /// <summary>
        /// Builds the type <paramref name="sourceJson"/>'s "__type" names, or gives null when it names none that is registered
        /// </summary>
        /// <exception cref="FormatException">Values in the json can't be read, all of them named</exception>
        public static object BuildObjectForTypedJson (JsonValue sourceJson, JsonInterpreterSettings settings = null)
        {
            return TryGetRegisteredTypeOf(sourceJson, out Type objectType) ? BuildObjectForJson(objectType, sourceJson, settings) : null;
        }

        /// <summary>
        /// Builds a <paramref name="type"/> from <paramref name="sourceJson"/>. A value that can't be read is reported on
        /// <paramref name="sourceJson"/>'s errors and everything else is loaded, so check <see cref="AJut.Storage.Result.HasErrors"/>
        /// after, and before saving over the source.
        /// </summary>
        /// <returns>What was built, or null when the json did not parse</returns>
        public static object BuildObjectForJson ([DynamicallyAccessedMembers(kReflectionRequirements)] Type type, Json sourceJson, JsonInterpreterSettings settings = null)
        {
            if (!sourceJson.CanBuildObjects)
            {
                return null;
            }

            int errorCountBefore = sourceJson.Errors.Count;
            object built = BuildObjectForJson(type, sourceJson.Data, settings, sourceJson);
            sourceJson.NoteErrorsFromRead(errorCountBefore);
            return built;
        }

        /// <summary>
        /// Builds a <paramref name="type"/> from <paramref name="sourceJsonValue"/>
        /// </summary>
        /// <exception cref="FormatException">
        /// Values in the json can't be read, all of them named. Pass the <see cref="Json"/> instead to load the rest.
        /// </exception>
        public static object BuildObjectForJson ([DynamicallyAccessedMembers(kReflectionRequirements)] Type type, JsonValue sourceJsonValue, JsonInterpreterSettings settings = null)
        {
            Json report = new Json();
            object built = BuildObjectForJson(type, sourceJsonValue, settings, report);
            ThrowIfAnyUnreadable(report);
            return built;
        }

        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kNestedTypeJustification)]
        private static bool TryGetRegisteredTypeOf (JsonValue sourceJson, [DynamicallyAccessedMembers(kReflectionRequirements)] out Type registeredType)
        {
            registeredType = null;
            return sourceJson is JsonDocument doc
                && doc.ValueFor(JsonDocument.kTypeIndicator) is JsonValue typeValue
                && !String.IsNullOrEmpty(typeValue.StringValue)
                && TypeIdRegistrar.TryGetType(typeValue.StringValue, out registeredType);
        }

        // ===============================[ Unreadable Values ]===========================
        /// <summary>
        /// Reads <paramref name="value"/> as a <typeparamref name="T"/>
        /// </summary>
        /// <returns>
        /// False when it could not be read, which is reported to <paramref name="owner"/>. <paramref name="read"/> is then a
        /// stand-in (T's default, or for a [JsonPropertyAsSelf] type an instance with nothing in it).
        /// </returns>
        internal static bool TryReadAs<[DynamicallyAccessedMembers(kReflectionRequirements)] T> (JsonValue value, JsonInterpreterSettings settings, Json owner, out T read)
        {
            bool wasRead = TryBuildObjectForJson(typeof(T), value, settings, owner, out object built);
            if (!wasRead)
            {
                CountIfNoNullFits(typeof(T), value, owner);
            }

            read = built == null ? default : (T)built;
            return wasRead;
        }

        /// <summary>
        /// Reads one value's text with the settings' <see cref="StringParser"/>. A parser says it can't by throwing, one an app
        /// registered included, and that is reported rather than let out: it would take everything around the value with it.
        /// </summary>
        private static bool TryReadText (JsonValue source, Type type, JsonInterpreterSettings settings, Json owner, out object value)
        {
            try
            {
                value = settings.StringParser.Convert(source.StringValue, type);
                return true;
            }
            catch (Exception problem)
            {
                value = null;
                ReportUnreadable($"Could not read '{source.StringValue}' as a {type.Name}, the value is left at its default", owner, problem);
                return false;
            }
        }

        /// <summary>
        /// Reports a value that can't be read, or throws when there is no owner to report to, so it is never passed over quietly
        /// </summary>
        private static void ReportUnreadable (string error, Json owner, Exception problem = null)
        {
            if (owner == null)
            {
                throw new FormatException(error, problem);
            }

            owner.AddUnreadableValue(error);
        }

        /// <summary>
        /// <see cref="ReportUnreadable"/> for json of a kind its type can't be read from
        /// </summary>
        /// <remarks>
        /// Text put together in a method takes stack on every call to it, reported or not. The methods that read json call each
        /// other for each level it is nested, so what they report is put together in methods of its own, never inlined, which
        /// leaves room for more levels.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReportUnreadableAs (Type type, JsonValue source, Json owner, string why = null)
        {
            ReportUnreadable($"Could not read {DescribeKind(source)} as a {type.Name}{why}. The value is left at its default", owner);
        }

        /// <summary>
        /// Adds an error made of three parts to <paramref name="owner"/>, if there is one (see <see cref="ReportUnreadableAs"/>)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddErrorAbout (Json owner, string before, string subject, string after) => owner?.AddError(before + subject + after);

        /// <summary>
        /// Counts json of the wrong shape (an array where a number goes) read into something null does not fit. Its error is
        /// reported already, but not that there was no value to hand over, which a caller with no Json has to hear about.
        /// </summary>
        private static void CountIfNoNullFits (Type type, JsonValue source, Json owner)
        {
            // A single value was counted when its text could not be read
            if (source == null || source.IsValue || IsNullable(type))
            {
                return;
            }

            if (owner == null)
            {
                throw new FormatException($"Could not read {DescribeKind(source)} as a {type.Name}");
            }

            owner.CountUnreadableValue();
        }

        private static void ThrowIfAnyUnreadable (Json report)
        {
            if (report.UnreadableValueCount > 0)
            {
                throw new FormatException($"AJson could not read everything in the json:\n{report.GetErrorReport()}");
            }
        }

        private static string DescribeKind (JsonValue json) => json.IsArray ? "an array" : (json.IsDocument ? "a document" : "a single value");

        private static bool IsNullable (Type type) => !type.IsValueType || (Nullable.GetUnderlyingType(type) != null);

        /// <summary>
        /// What a place that has to hold something (a list item, a dictionary's value) holds when its json can't be read
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kNestedTypeJustification)]
        internal static object DefaultFor (Type type) => IsNullable(type) ? null : Activator.CreateInstance(type);

        // ===============================[ Object-from-Json Implementation ]===========================
        /// <summary>
        /// Builds a <paramref name="type"/>, or a stand-in for one that can't be read. Something with a better answer than the
        /// stand-in calls <see cref="TryBuildObjectForJson"/>.
        /// </summary>
        internal static object BuildObjectForJson ([DynamicallyAccessedMembers(kReflectionRequirements)] Type type, JsonValue sourceJsonValue, JsonInterpreterSettings settings, Json owner)
        {
            TryBuildObjectForJson(type, sourceJsonValue, settings, owner, out object built);
            return built;
        }

        /// <summary>
        /// Builds a <paramref name="type"/> from json, saying whether the json could be read as one. Only the value itself is
        /// answered for: an object built with one of its members unreadable was read, and the member is reported.
        /// </summary>
        /// <param name="built">What was built. When false is returned it is a stand-in: the type's default, null, or for a
        /// [JsonPropertyAsSelf] type an instance with nothing in it.</param>
        /// <returns>
        /// False when the json could not be read, which is reported to <paramref name="owner"/>. A member is then best left the
        /// way it was, a constructor argument at its missing-key value, and a place in a collection at its default.
        /// </returns>
        internal static bool TryBuildObjectForJson ([DynamicallyAccessedMembers(kReflectionRequirements)] Type type, JsonValue sourceJsonValue, JsonInterpreterSettings settings, Json owner, out object built)
        {
            built = BuildOrReport(type, sourceJsonValue, settings, owner, out bool isUnreadable);

            // Json of the wrong shape (an array where a number goes) is reported where it is found and comes back as null, which
            //  is no value of a type that can't be null
            bool isWrongShape = (built == null) && (type != null) && (sourceJsonValue != null) && !IsNullable(type);
            return !isUnreadable && !isWrongShape;
        }

        [UnconditionalSuppressMessage("Trimming", "IL2062", Justification = kNestedTypeJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kNestedTypeJustification)]
        private static object BuildOrReport ([DynamicallyAccessedMembers(kReflectionRequirements)] Type type, JsonValue sourceJsonValue, JsonInterpreterSettings settings, Json owner, out bool isUnreadable)
        {
            isUnreadable = false;

            // No resolvable target type. Happens for a polymorphic (object-typed) value that carries
            //  no __type discriminator - a boxed array is the usual culprit. Degrade gracefully: log
            //  it on the owning Json and hand back null rather than dereferencing a null type below.
            if (type == null)
            {
                owner?.AddError($"Could not resolve a target type for a json value (polymorphic value with no '{JsonDocument.kTypeIndicator}' discriminator). Skipping, value left null.");
                return null;
            }

            // Json asked for as json is handed over as it is, a null literal included
            if (type.IsInstanceOfType(sourceJsonValue) && typeof(JsonValue).IsAssignableFrom(type))
            {
                return sourceJsonValue;
            }

            // Json's null literal is null whatever reads it, ahead of any converter or registered constructor. A value type
            //  reads it as its default, and a Nullable as null.
            if (sourceJsonValue?.IsNull == true)
            {
                return (type.IsValueType && (Nullable.GetUnderlyingType(type) == null)) ? Activator.CreateInstance(type) : null;
            }

            // A JsonDocument or a JsonArray asked for, and the json is something else
            if (sourceJsonValue != null && typeof(JsonValue).IsAssignableFrom(type))
            {
                isUnreadable = true;
                ReportUnreadableAs(type, sourceJsonValue, owner);
                return null;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
            {
                isUnreadable = !TryBuildObjectForJson(type.GenericTypeArguments[0], sourceJsonValue, settings, owner, out object underlying);
                return isUnreadable ? null : underlying;
            }

            settings = settings ?? JsonInterpreterSettings.Default;
            object outputInstance = null;

            if (sourceJsonValue == null)
            {
                return null;
            }

            // Json can be nested deeper than this thread's stack can follow, and overflowing it ends the process. What is above
            //  this value still loads.
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            {
                isUnreadable = true;
                ReportUnreadableAs(type, sourceJsonValue, owner, ", since it is nested too deep for this thread's stack");
                return null;
            }

            // A converter owns how its type reads, unless these settings registered a constructor for the type, which is the
            //  more specific ask. A converter that does not take this shape of json (a scalar's converter given a document
            //  written before the type had one) leaves it to the path below.
            bool hasCustomConstructor = settings.HasCustomConstructorFor(type);
            if (!hasCustomConstructor
                && TryGetConverterFor(type, out JsonValueConverter converter)
                && converter.CanRead(sourceJsonValue))
            {
                return converter.Read(type, sourceJsonValue, settings, owner);
            }

            // A registered constructor given a single value builds the whole value. Filling it after would parse the same text
            //  again with the StringParser, over whatever the constructor made of it.
            if (hasCustomConstructor && sourceJsonValue.IsValue)
            {
                return settings.ConstructInstanceFor(type, sourceJsonValue, owner);
            }

            // A slot typed exactly object (an object member, a Dictionary<string, object> value, a List<object> item) has
            //  nothing saying what a single value in it was, and building object itself would lose the value, so the value's
            //  json says what it is. A converter or a constructor registered for object is the more specific ask, which is why
            //  this comes after both.
            if ((type == typeof(object)) && sourceJsonValue.IsValue)
            {
                return InferObjectSlotValue(sourceJsonValue);
            }

            // Class-level [JsonPropertyAsSelf] elevation - the json data we have is the inner
            //  property's content rather than a doc with a named entry. Build an instance of the
            //  outer type, build the inner value via the property type, set, return. Backward-compat
            //  read of the legacy non-elevated shape (a doc that still carries the inner as a named
            //  entry) routes through the same path by pulling that entry's value first.
            JsonPropertyAsSelfAttribute elevatedAttr = type.GetCustomAttribute<JsonPropertyAsSelfAttribute>(inherit: true);
            if (elevatedAttr != null)
            {
                PropertyInfo elevatedProp = type.GetProperty(elevatedAttr.PropertyName, BindingFlags.Public | BindingFlags.Instance);
                if (elevatedProp != null)
                {
                    JsonValue elevatedSource = sourceJsonValue;
                    if (sourceJsonValue is JsonDocument legacyDoc)
                    {
                        JsonValue legacyMatch = legacyDoc.ValueFor(elevatedAttr.PropertyName);
                        if (legacyMatch != null)
                        {
                            elevatedSource = legacyMatch;
                        }
                    }

                    object outerInstance = AJutActivator.CreateInstanceOf(type);
                    isUnreadable = !TryBuildObjectForJson(elevatedProp.PropertyType, elevatedSource, settings, owner, out object innerValue);
                    if (!isUnreadable)
                    {
                        elevatedProp.SetValue(outerInstance, innerValue);
                    }

                    return outerInstance;
                }
            }

            // Resolve the concrete target type up front - the dispatch check needs the runtime
            //  type, which comes from the doc's __type indicator when present.
            Type concreteType = type;
            if (sourceJsonValue.IsDocument)
            {
                JsonDocument docVersion = (JsonDocument)sourceJsonValue;
                string typeIndicator = docVersion.ValueFor(JsonDocument.kTypeIndicator)?.StringValue;
                if (typeIndicator != null)
                {
                    if (TryGetTypeNamedFor(type, typeIndicator, settings, out Type targetType))
                    {
                        concreteType = targetType;
                    }
                    else if (settings.BuildOnlyKnownTypes)
                    {
                        isUnreadable = true;
                        ReportRefusedType(typeIndicator, type, owner);
                        return null;
                    }
                    else
                    {
                        AddErrorAbout(owner, "Target type provided '", typeIndicator, "' could not be translated, skipping");
                    }
                }
            }

            // Source-gen fast path. If a generated reader is registered for the concrete type, it
            //  handles construction and population in one call - we are done.
            if (AJsonGeneratedDispatch.TryGet(concreteType, out AJsonGeneratedSerializer generated))
            {
                return generated.Reader(sourceJsonValue, settings, owner);
            }

            // A single value its type reads from text: a number, a char, an enum, or anything the settings' StringParser has a
            //  parser for. A string is text already.
            if (sourceJsonValue.IsValue && (type != typeof(string)) && settings.StringParser.CanConvert(type))
            {
                isUnreadable = !TryReadText(sourceJsonValue, type, settings, owner, out object parsed);
                return isUnreadable ? DefaultFor(type) : parsed;
            }

            // A document for anything but a dictionary is read into the type's members by reflection, which a platform
            //  without dynamic code doesn't do. A registered constructor is the consumer's own code, so it still runs.
            if (sourceJsonValue.IsDocument
                && !hasCustomConstructor
                && !IsDictionaryType(concreteType)
                && !CanUseReflectionPathFor(concreteType, owner))
            {
                return null;
            }

            // An array with more than one dimension is an array of arrays. Text written before that holds one flat array of its
            //  items, which says nothing about how long each dimension is, so there is no telling what to build from it.
            if (type.IsArray && type.GetArrayRank() > 1 && !hasCustomConstructor)
            {
                if (TryReadGrid(type, sourceJsonValue, settings, owner, out Array grid))
                {
                    return grid;
                }

                isUnreadable = true;
                ReportUnreadable($"Could not read {DescribeKind(sourceJsonValue)} as a {type.Name}, which is written as arrays in arrays, each as long as the ones beside it. The value is left at its default", owner);
                return null;
            }

            IReadOnlySet<string> keysConsumedByConstructor = null;
            if (sourceJsonValue.IsDocument && concreteType != type)
            {
                outputInstance = settings.ConstructInstanceFor(concreteType, sourceJsonValue, owner, out keysConsumedByConstructor);
            }
            else if (sourceJsonValue.IsArray)
            {
                JsonArray array = (JsonArray)sourceJsonValue;
                if (type.IsArray)
                {
                    outputInstance = AJutActivator.CreateInstanceOfArray(type, array.Count);
                }
            }

            if (outputInstance == null)
            {
                // An interface or abstract type cannot be built as itself. A collection interface is built as the collection
                //  .NET would hand back for it; anything else has nothing saying what to build, which is reported rather than
                //  thrown, the same as any other json AJson cannot make sense of.
                Type typeToBuild = type;
                if ((type.IsInterface || type.IsAbstract) && !hasCustomConstructor)
                {
                    typeToBuild = CollectionTypeToBuildFor(type);
                    if (typeToBuild == null)
                    {
                        AddErrorAbout(owner, "'", type.FullName, $"' is an interface or abstract type, and its json has no '{JsonDocument.kTypeIndicator}' saying what to build. Skipping, value left null.");
                        return null;
                    }
                }

                outputInstance = settings.ConstructInstanceFor(typeToBuild, sourceJsonValue, owner, out keysConsumedByConstructor);
            }

            FillOutObjectWithJson(ref outputInstance, type, sourceJsonValue, settings, owner, keysConsumedByConstructor);
            return outputInstance;
        }

        /// <summary>
        /// Reads an array with more than one dimension from arrays nested one level for each. An item that can't be read is its
        /// type's default, and is reported.
        /// </summary>
        /// <returns>False when the json isn't nested that deep, or has a row of another length than the first</returns>
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        private static bool TryReadGrid (Type gridType, JsonValue source, JsonInterpreterSettings settings, Json owner, out Array grid)
        {
            grid = null;

            // 1. The first row at each level says how long that dimension is
            int[] lengths = new int[gridType.GetArrayRank()];
            JsonValue first = source;
            for (int dimension = 0; dimension < lengths.Length && first != null; ++dimension)
            {
                if (!(first is JsonArray row))
                {
                    return false;
                }

                lengths[dimension] = row.Count;
                first = row.Count > 0 ? row[0] : null;
            }

            // 2. Every other row has to agree, which is checked before anything is made: the array is as big as the lengths
            //    multiplied, and only json that really holds that many items should get one
            if (!_HasLengths(source, 0))
            {
                return false;
            }

            // 3. Build the items
            Type itemType = gridType.GetElementType();
            Array built = Array.CreateInstanceFromArrayType(gridType, lengths);
            int[] indices = new int[lengths.Length];
            _Fill((JsonArray)source, 0);
            grid = built;
            return true;

            bool _HasLengths (JsonValue _json, int _dimension)
            {
                return _json is JsonArray _row
                    && _row.Count == lengths[_dimension]
                    && (_dimension == lengths.Length - 1 || _row.All(_inner => _HasLengths(_inner, _dimension + 1)));
            }

            void _Fill (JsonArray _row, int _dimension)
            {
                for (int index = 0; index < _row.Count; ++index)
                {
                    indices[_dimension] = index;
                    if (_dimension < lengths.Length - 1)
                    {
                        _Fill((JsonArray)_row[index], _dimension + 1);
                        continue;
                    }

                    if (!TryBuildObjectForJson(itemType, _row[index], settings, owner, out object item))
                    {
                        CountIfNoNullFits(itemType, _row[index], owner);
                        item = DefaultFor(itemType);
                    }

                    built.SetValue(item, indices);
                }
            }
        }

        /// <summary>
        /// The concrete collection to build for a collection interface: a List for IEnumerable, IReadOnlyCollection,
        /// IReadOnlyList, ICollection and IList, a HashSet for ISet and IReadOnlySet, and a Dictionary for IDictionary and
        /// IReadOnlyDictionary
        /// </summary>
        /// <returns>The type to build, or null when <paramref name="type"/> is not one of those interfaces</returns>
        [UnconditionalSuppressMessage("AOT", "IL3050",
            Justification = "Reflection-path construction of the collection the consumer's own interface-typed member holds; the element types are the consumer's.")]
        private static Type CollectionTypeToBuildFor (Type type)
        {
            if (!type.IsInterface || !type.IsGenericType)
            {
                return null;
            }

            Type definition = type.GetGenericTypeDefinition();
            Type[] arguments = type.GetGenericArguments();
            if (definition == typeof(IEnumerable<>)
                || definition == typeof(IReadOnlyCollection<>)
                || definition == typeof(IReadOnlyList<>)
                || definition == typeof(ICollection<>)
                || definition == typeof(IList<>))
            {
                return typeof(List<>).MakeGenericType(arguments);
            }

            if (definition == typeof(ISet<>) || definition == typeof(IReadOnlySet<>))
            {
                return typeof(HashSet<>).MakeGenericType(arguments);
            }

            if (definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>))
            {
                return typeof(Dictionary<,>).MakeGenericType(arguments);
            }

            return null;
        }

        /// <summary>
        /// What a single json value read into a slot typed exactly object is: quoted text is a string, true and false are a
        /// bool, a whole number that fits a long is a long, any other number is a double, and anything else is its text
        /// </summary>
        /// <remarks>
        /// A single value is written with no type id, so what was put in an object slot is gone once it is text, and only the
        /// json is left to say what it was. Anything written as text (a Guid, a DateTime, an enum) therefore comes back as that
        /// text, since there is no telling a Guid from a string that looks like one, and a double holding a whole number (12.0
        /// is written as 12) comes back as a long. A value that has to come back as its own type has to be written with a type
        /// id saying what it is.
        /// </remarks>
        private static object InferObjectSlotValue (JsonValue value)
        {
            string text = value.StringValue;
            if (value.IsQuoted)
            {
                return text;
            }

            if (bool.TryParse(text, out bool flag))
            {
                return flag;
            }

            // A long takes only whole numbers, so one past a long's range, or one with a fraction or an exponent, is a double
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long whole))
            {
                return whole;
            }

            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double real))
            {
                return real;
            }

            return text;
        }

        /// <summary>Whether a double read from a number's text is that number, rather than the closest one a double can hold</summary>
        private static bool IsSameNumber (string text, double read)
        {
            string readText = read.ToString("R", CultureInfo.InvariantCulture);
            return (text == readText)
                || (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal saved)
                    && decimal.TryParse(readText, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal kept)
                    && (saved == kept));
        }

        /// <summary>
        /// Reads <paramref name="sourceJson"/> into <paramref name="targetItem"/>, an object that already exists. A member the json
        /// has no key for is left as it was, and so is one whose value can't be read, which is reported on
        /// <paramref name="sourceJson"/>'s errors. Check <see cref="AJut.Storage.Result.HasErrors"/> after, and before saving over
        /// the source. Json that did not parse is not read at all.
        /// </summary>
        public static void FillOutObjectWithJson (ref object targetItem, [DynamicallyAccessedMembers(kReflectionRequirements)] Type targetType, Json sourceJson, JsonInterpreterSettings settings = null)
        {
            if (!sourceJson.CanBuildObjects || (sourceJson.Data == null))
            {
                return;
            }

            int errorCountBefore = sourceJson.Errors.Count;
            FillOutObjectWithJson(ref targetItem, targetType, sourceJson.Data, settings, sourceJson);
            sourceJson.NoteErrorsFromRead(errorCountBefore);
        }

        /// <summary>
        /// Reads <paramref name="sourceJsonValue"/> into <paramref name="targetItem"/>, an object that already exists. A member the
        /// json has no key for is left as it was.
        /// </summary>
        /// <exception cref="FormatException">
        /// Values in the json can't be read, all of them named. Everything else has been read into <paramref name="targetItem"/> by
        /// then, and the members those values were for are left as they were.
        /// </exception>
        public static void FillOutObjectWithJson (ref object targetItem, [DynamicallyAccessedMembers(kReflectionRequirements)] Type targetType, JsonValue sourceJsonValue, JsonInterpreterSettings settings = null)
        {
            Json report = new Json();
            FillOutObjectWithJson(ref targetItem, targetType, sourceJsonValue, settings, report);
            ThrowIfAnyUnreadable(report);
        }

        [UnconditionalSuppressMessage("Trimming", "IL2062", Justification = kNestedTypeJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kInterfaceCheckJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = kNestedTypeJustification)]
        private static void FillOutObjectWithJson (ref object targetItem, [DynamicallyAccessedMembers(kReflectionRequirements)] Type targetType, JsonValue sourceJsonValue, JsonInterpreterSettings settings, Json owner, IReadOnlySet<string> keysConsumedByConstructor = null)
        {
            if (targetItem != null)
            {
                targetType = targetItem.GetType();
            }

            settings = settings ?? JsonInterpreterSettings.Default;

            if (sourceJsonValue.IsValue)
            {
                Type nullableElementType = targetType.TargetsSameTypeAs(typeof(Nullable<>)) ? targetType.GenericTypeArguments[0] : null;
                Type effectiveType = nullableElementType ?? targetType;

                // The tree already holds the string unescaped. StringParser's default string entry
                //  undoes the quote-only escape the legacy tree still carries, which would corrupt a
                //  string that really contains a backslash before a quote.
                if (effectiveType == typeof(string))
                {
                    targetItem = sourceJsonValue.StringValue;
                    return;
                }

                // An object filled from here directly (null, or a bare object) gets the same read BuildObjectForJson gives a
                //  single value in an object slot
                if (effectiveType == typeof(object))
                {
                    targetItem = InferObjectSlotValue(sourceJsonValue);
                    return;
                }

                // A nullable with a value boxes as the value itself, so the parsed value is already what a Nullable<T>
                //  member takes; no Nullable<T> needs making from its Type
                if (settings.StringParser.CanConvert(effectiveType)
                    && TryReadText(sourceJsonValue, effectiveType, settings, owner, out object parsed))
                {
                    targetItem = parsed;
                }

                return;
            }

            if (sourceJsonValue.IsArray)
            {
                bool isArray = false, isList = false, isSet = false, isUntypedList = false;
                Type elementType = null;
                MethodInfo collectionAdd = null;

                if (targetType.IsArray)
                {
                    isArray = true;
                    elementType = targetType.GetElementType();
                }
                else if ((targetItem is IList) && targetType.FindBaseTypeOrInterface(typeof(IList<>)) is Type listType)
                {
                    isList = true;
                    elementType = listType.GetGenericArguments()[0];
                }
                // An ArrayList says nothing of what it holds, so its items are read the way a List<object>'s are
                else if (targetItem is ArrayList)
                {
                    isList = true;
                    isUntypedList = true;
                    elementType = typeof(object);
                }
                // Any other collection goes in through ICollection<T>.Add: a HashSet or a LinkedList, which have no index
                //  to Insert at, and a dictionary, whose elements are its KeyValuePairs
                else if (targetType.FindBaseTypeOrInterface(typeof(ICollection<>)) is Type collectionType)
                {
                    elementType = collectionType.GetGenericArguments()[0];
                    if ((targetItem is IDictionary { IsReadOnly: false } dictionary) && settings.BuildsWithOwnKeyValuePairConstructor(elementType))
                    {
                        FillDictionaryFromPairs(dictionary, elementType, (JsonArray)sourceJsonValue, settings, owner);
                        return;
                    }

                    collectionAdd = collectionType.GetMethod(nameof(ICollection<object>.Add), new[] { elementType });
                    isSet = targetType.FindBaseTypeOrInterface(typeof(ISet<>)) != null;
                }

                // No element type resolved - the target (usually a bare object) is not an array or a
                //  collection, so there is nothing to deserialize the elements into. Report it and null
                //  the value rather than feeding a null element type into the per-item build below,
                //  which would dereference null. This is the boxed-array-in-object case: the array was
                //  serialized with no __type discriminator and can't be resolved back.
                if (elementType == null)
                {
                    AddErrorAbout(owner, "Cannot interpret a json array as target type '", targetType.ToString(), $"' - it is not an array or a collection. This usually means a polymorphic (object-typed) value held an array serialized with no '{JsonDocument.kTypeIndicator}' discriminator. Skipping, value left null.");
                    targetItem = null;
                    return;
                }

                JsonArray sourceCasted = (JsonArray)sourceJsonValue;
                for (int index = 0; index < sourceCasted.Count; ++index)
                {
                    JsonValue element = sourceCasted[index];
                    if (!TryBuildObjectForJson(elementType, element, settings, owner, out object built))
                    {
                        // The place is held, so every item after it keeps its index. A set has no places, and a stand-in there
                        //  would only be an item nobody saved.
                        if (isSet)
                        {
                            continue;
                        }

                        if (isList)
                        {
                            CountIfNoNullFits(elementType, element, owner);
                        }

                        built = DefaultFor(elementType);
                    }
                    // A document with no type id reads as a bare object with nothing in it, which would pass for the item saved
                    else if (isUntypedList && element.IsDocument && (built?.GetType() == typeof(object)))
                    {
                        owner?.AddError($"Cannot tell what type an ArrayList's item {index} was saved as - it has no '{JsonDocument.kTypeIndicator}' discriminator. Skipping, item left null.");
                        built = null;
                    }
                    // The double read here is all that is left to save again, so a decimal or a ulong it only comes close to is lost
                    else if (isUntypedList && (built is double real) && !IsSameNumber(element.StringValue, real))
                    {
                        AddErrorAbout(owner, "An ArrayList's item was saved as ", element.StringValue, $" and is read as a double, which can only hold {real.ToString(CultureInfo.InvariantCulture)}. Nothing says which type it was.");
                    }

                    if (isArray)
                    {
                        ((IList)targetItem)[index] = built;
                    }
                    else if (isList)
                    {
                        ((IList)targetItem).Insert(index, built);
                    }
                    else
                    {
                        collectionAdd.Invoke(targetItem, new object[] { built });
                    }
                }
            }

            if (sourceJsonValue.IsDocument)
            {
                JsonDocument sourceCasted = (JsonDocument)sourceJsonValue;

                // A dictionary written with its keys as the document's keys. One written as an array of Key and Value
                //  documents went through the array branch above.
                if (targetType.FindBaseTypeOrInterface(typeof(IDictionary<,>)) is Type dictionaryInterface)
                {
                    FillDictionaryFromDocument(targetItem, dictionaryInterface, sourceCasted, settings, owner);
                    return;
                }

                if (!settings.HasCustomConstructorFor(targetType) && !CanUseReflectionPathFor(targetType, owner))
                {
                    return;
                }

                DataMember[] membersToReadInto = GetMemberSet(targetType).ReadInto;

                // Json for a type that has data, where nothing took any of it (no member to set, no constructor that took a
                //  key), is json the type comes back from at its default. That is reported rather than passed over quietly. A
                //  field behind a property counts only when its key is there: text written before those were saved has only the
                //  property's.
                if (!membersToReadInto.Any(m => !m.IsBehindAProperty || sourceCasted.ContainsKey(m.JsonKey))
                    && keysConsumedByConstructor == null
                    && !settings.HasCustomConstructorFor(targetType)
                    && GetDataMembers(targetType).Length > 0
                    && sourceCasted.AllKeys().Any(key => key != JsonDocument.kTypeIndicator))
                {
                    owner?.AddError($"'{targetType.FullName}' has nothing AJson can read json into: no settable member, no constructor AJson can call, and no JsonValueConverter. It is left at its default. Register a JsonValueConverter for it, or mark a constructor with [AJsonConstructor].");
                }

                foreach (KeyValuePair<string, JsonValue> kvp in EntriesToRead(targetType, sourceCasted, settings, out ValuesByDeclaration byDeclaration))
                {
                    if (kvp.Key == JsonDocument.kTypeIndicator)
                    {
                        continue;
                    }

                    // A key the constructor took as an argument is done: setting its member again would replace whatever the
                    //  constructor did with the value, which the generated reader never does either
                    if (keysConsumedByConstructor != null && keysConsumedByConstructor.Contains(kvp.Key))
                    {
                        continue;
                    }

                    DataMember memberToSet = FindMemberFor(membersToReadInto, kvp.Key, kvp.Value, byDeclaration);
                    if (memberToSet == null)
                    {
                        continue;
                    }

                    // A get-only collection is filled where it is, since there is no setting a new one
                    if (memberToSet.IsGetOnlyCollection)
                    {
                        FillCollectionInPlace(memberToSet.GetValue(targetItem), kvp.Key, kvp.Value, settings, owner);
                        continue;
                    }

                    // A value that can't be read leaves its member the way it was, the same as a key that isn't there
                    object newMemberValue = null;

                    // [JsonRuntimeTypeEval] read path: the value side is a small doc carrying the
                    //  payload's runtime type id and the actual content. Resolve the type, build
                    //  against that concrete type, then set.
                    JsonRuntimeTypeEvalAttribute runtimeTypeEval = memberToSet.Info.GetCustomAttribute<JsonRuntimeTypeEvalAttribute>(inherit: false);
                    if (runtimeTypeEval != null && kvp.Value.IsDocument)
                    {
                        JsonDocument runtimeDoc = (JsonDocument)kvp.Value;
                        if (runtimeDoc.TryGetValue(JsonDocument.kTypeIndicator, out string runtimeTypeId)
                            && runtimeDoc.ValueFor(JsonDocument.kRuntimeTypeEvalValue) is JsonValue wrappedValue
                            && TryGetTypeNamedFor(memberToSet.Type, runtimeTypeId, settings, out Type runtimeType))
                        {
                            if (!TryBuildObjectForJson(runtimeType, wrappedValue, settings, owner, out newMemberValue))
                            {
                                continue;
                            }
                        }
                    }

                    if (newMemberValue == null
                        && !TryBuildObjectForJson(memberToSet.Type, kvp.Value, settings, owner, out newMemberValue))
                    {
                        continue;
                    }

                    memberToSet.SetValue(targetItem, newMemberValue);
                }
            }
        }

        /// <summary>
        /// The document's entries in the order to read them, which is their own order for all but a type with a member declared
        /// again (see <see cref="FindValuesByDeclaration"/>). It is never inlined, for the reason <see cref="ReportUnreadableAs"/>
        /// gives.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IEnumerable<KeyValuePair<string, JsonValue>> EntriesToRead (Type type, JsonDocument source, JsonInterpreterSettings settings, out ValuesByDeclaration byDeclaration)
        {
            byDeclaration = FindValuesByDeclaration(type, source, settings);
            return byDeclaration == null ? source : byDeclaration.Entries;
        }

        /// <summary>
        /// The member a document's value is read into, or null when it has none
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static DataMember FindMemberFor (DataMember[] members, string key, JsonValue value, ValuesByDeclaration byDeclaration)
        {
            return byDeclaration?.BaseMemberFor(value) ?? FindMemberForKey(members, key);
        }

        /// <summary>
        /// Works out which class's member each value goes to, for json holding a value for every declaration of a member that a
        /// derived class declares again (see <see cref="MemberDeclaredAgain"/>). Only the most derived one is written now, but
        /// each class that declares it used to write its own, all under the one key.
        /// </summary>
        /// <returns>Null when there is nothing to work out, and each value goes to the member its key names</returns>
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        private static ValuesByDeclaration FindValuesByDeclaration (Type type, JsonDocument source, JsonInterpreterSettings settings)
        {
            MemberDeclaredAgain[] declaredAgain = GetMemberSet(type).DeclaredAgain;
            if (declaredAgain.Length == 0)
            {
                return null;
            }

            ValuesByDeclaration output = null;
            foreach (MemberDeclaredAgain member in declaredAgain)
            {
                // They were written in member order, and a null was left out. With one missing there is no telling whose the others
                //  are, so they all go to the most derived one, which is also whose a single value written now is.
                JsonValue[] values = source.AllValuesForKey(member.Kept.JsonKey);
                if (values.Length != member.InMemberOrder.Length)
                {
                    continue;
                }

                output = output ?? new ValuesByDeclaration(source);
                JsonValue keptValue = values[Array.IndexOf(member.InMemberOrder, member.Kept)];
                for (int index = 0; index < values.Length; ++index)
                {
                    DataMember declaration = member.InMemberOrder[index];
                    if (declaration == member.Kept)
                    {
                        continue;
                    }

                    // A generated serializer wrote the most derived one's value for each of them, which the base's may have no
                    //  way to read. That is not an unreadable value to report, since it went where it came from.
                    bool isCopyOfKept = values[index].IsValue
                        && keptValue.IsValue
                        && values[index].StringValue == keptValue.StringValue
                        && values[index].IsQuoted == keptValue.IsQuoted;
                    bool isForNobody = (!declaration.CanSet && !declaration.IsGetOnlyCollection)
                        || (isCopyOfKept && !TryBuildObjectForJson(declaration.Type, values[index], settings, new Json(), out _));
                    output.Give(values[index], isForNobody ? null : declaration);
                }
            }

            return output;
        }

        /// <summary>
        /// Reads a json array into a collection that already exists, the value of a get-only property or readonly field:
        /// whatever is in it is cleared, then each element is added. A collection that is null or read-only, or json that is
        /// not an array, is reported to the owner rather than thrown, and the collection is left as it was.
        /// </summary>
        /// <param name="collection">The collection to fill</param>
        /// <param name="jsonKey">The key it was read from, for error reports</param>
        /// <param name="sourceJsonValue">The json array to fill it from</param>
        /// <param name="settings">How elements are built</param>
        /// <param name="owner">Receives errors, if given</param>
        [UnconditionalSuppressMessage("Trimming", "IL2072",
            Justification = "Reflection-path fill of a collection the consumer's type already holds; the trim-safe path is [OptimizeAJson].")]
        [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = kNestedTypeJustification)]
        internal static void FillCollectionInPlace (object collection, string jsonKey, JsonValue sourceJsonValue, JsonInterpreterSettings settings, Json owner)
        {
            if (collection == null)
            {
                owner?.AddError($"'{jsonKey}' is a get-only collection that is null, so there is nothing to read its values into. Skipping.");
                return;
            }

            // A dictionary is filled from a document of its entries as well as from an array of Key and Value documents
            Type collectionInterface = collection.GetType().FindBaseTypeOrInterface(typeof(ICollection<>));
            bool isDictionary = collection.GetType().FindBaseTypeOrInterface(typeof(IDictionary<,>)) != null;
            bool canFillFromJson = sourceJsonValue.IsArray || (isDictionary && sourceJsonValue.IsDocument);
            if (collectionInterface == null || !canFillFromJson)
            {
                owner?.AddError($"'{jsonKey}' is a get-only collection, and its json is not an array (or, for a dictionary, a document) it can be filled from. Skipping.");
                return;
            }

            bool isReadOnly = (bool)collectionInterface.GetProperty(nameof(ICollection<object>.IsReadOnly)).GetValue(collection);
            if (isReadOnly)
            {
                owner?.AddError($"'{jsonKey}' is a get-only collection that is read-only, so it can not be filled. Skipping.");
                return;
            }

            collectionInterface.GetMethod(nameof(ICollection<object>.Clear)).Invoke(collection, null);
            FillOutObjectWithJson(ref collection, collection.GetType(), sourceJsonValue, settings, owner);
        }

        /// <summary>
        /// Reads a document whose keys are a dictionary's keys into <paramref name="dictionary"/>. Each key is read from its
        /// text as the dictionary's key type, the way a value of that type is, so a string, a number, an enum or anything a
        /// converter writes as one value can key it. A later duplicate key replaces an earlier one.
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2072",
            Justification = "Key and value types come from the generic arguments of the consumer's own dictionary - keeping members of those is the consumer's responsibility per AJson reflection-path contract.")]
        [UnconditionalSuppressMessage("Trimming", "IL2075",
            Justification = "IDictionary<,> is intrinsic and its indexer always preserved; the interface comes from the dictionary the consumer's member holds.")]
        [UnconditionalSuppressMessage("Trimming", "IL2062", Justification = kNestedTypeJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = kNestedTypeJustification)]
        private static void FillDictionaryFromDocument (object dictionary, Type dictionaryInterface, JsonDocument source, JsonInterpreterSettings settings, Json owner)
        {
            Type[] keyAndValueTypes = dictionaryInterface.GetGenericArguments();
            IDictionary untyped = dictionary as IDictionary;
            if (dictionary == null || (untyped?.IsReadOnly ?? false))
            {
                owner?.AddError($"Could not fill a {dictionaryInterface.Name} from json: it is {(dictionary == null ? "null" : "read-only")}. Skipping.");
                return;
            }

            PropertyInfo typedIndexer = untyped == null ? dictionaryInterface.GetProperty("Item") : null;

            foreach (KeyValuePair<string, JsonValue> entry in source)
            {
                if (entry.Key == JsonDocument.kTypeIndicator)
                {
                    continue;
                }

                // A key read as its type's default could land on a good entry and replace it
                if (!TryBuildObjectForJson(keyAndValueTypes[0], new JsonValue(entry.Key, isQuoted: true), settings, owner, out object key)
                    || (key == null))
                {
                    owner?.AddError($"Could not read dictionary key '{entry.Key}' as a {keyAndValueTypes[0].Name}. Skipping the entry.");
                    continue;
                }

                if (!TryBuildObjectForJson(keyAndValueTypes[1], entry.Value, settings, owner, out object value))
                {
                    value = DefaultFor(keyAndValueTypes[1]);
                }

                if (untyped != null)
                {
                    untyped[key] = value;
                }
                else
                {
                    typedIndexer.SetValue(dictionary, value, new[] { key });
                }
            }
        }

        /// <summary>
        /// Reads an array of Key and Value documents into <paramref name="dictionary"/>. An entry whose key can't be read is left
        /// out, since a stand-in key could land on a good entry, and a key that is already there has its value replaced. Both
        /// are reported.
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        private static void FillDictionaryFromPairs (IDictionary dictionary, Type pairType, JsonArray source, JsonInterpreterSettings settings, Json owner)
        {
            Type keyType = pairType.GenericTypeArguments[0];
            Type valueType = pairType.GenericTypeArguments[1];
            foreach (JsonValue pairJson in source)
            {
                if (!(pairJson is JsonDocument pair))
                {
                    owner?.AddError($"KeyValuePair source must be a document - got {(pairJson.IsArray ? "array" : "value")}. Skipping the entry.");
                    continue;
                }

                // No dictionary takes a null key, and none is ever written
                if (!TryReadKeyValuePair(pair, keyType, valueType, settings, owner, out object key, out object value)
                    || (key == null))
                {
                    ReportUnreadable($"Could not read a dictionary entry's Key as a {keyType.Name}. Skipping the entry.", owner);
                    continue;
                }

                if (dictionary.Contains(key))
                {
                    ReportUnreadable($"The dictionary already has an entry for the key '{key}'. The one read last is kept.", owner);
                }

                dictionary[key] = value;
            }
        }

        /// <summary>
        /// Reads the Key and Value of the document a KeyValuePair is written as, each as the type its type id names when it was
        /// written with one. Either one that is missing or can't be read is its type's default, and is reported.
        /// </summary>
        /// <returns>False when the key is missing or can't be read</returns>
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kNestedTypeJustification)]
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        internal static bool TryReadKeyValuePair (JsonDocument pair, Type keyType, Type valueType, JsonInterpreterSettings settings, Json owner, out object key, out object value)
        {
            bool isKeyReadable = _TryRead(JsonDocument.kKVPKeyTypeIndicator, nameof(KeyValuePair<object, object>.Key), keyType, out key);
            _TryRead(JsonDocument.kKVPValueTypeIndicator, nameof(KeyValuePair<object, object>.Value), valueType, out value);
            return isKeyReadable;

            bool _TryRead (string _typeIdKey, string _name, Type _declaredType, out object _read)
            {
                if (!TryGetPairPartType(pair, _typeIdKey, _declaredType, settings, owner, out Type readAs))
                {
                    _read = DefaultFor(_declaredType);
                    return false;
                }

                JsonValue json = pair.ValueFor(_name);
                if (json == null)
                {
                    owner?.AddError($"KeyValuePair source missing '{_name}' field");
                    _read = DefaultFor(readAs);
                    return false;
                }

                if (TryBuildObjectForJson(readAs, json, settings, owner, out _read))
                {
                    return true;
                }

                _read = DefaultFor(_declaredType);
                return false;
            }
        }

        /// <summary>
        /// What to read a pair's Key or Value as: the type its type id names when it was written with one, otherwise the type it
        /// is declared as
        /// </summary>
        /// <returns>False when the settings refuse the type the type id names, which is reported</returns>
        private static bool TryGetPairPartType (JsonDocument pair, string typeIdKey, Type declaredType, JsonInterpreterSettings settings, Json owner, out Type readAs)
        {
            readAs = declaredType;
            if (!pair.TryGetValue(typeIdKey, out string typeId))
            {
                return true;
            }

            if (TryGetTypeNamedFor(declaredType, typeId, settings, out Type namedType))
            {
                readAs = namedType;
                return true;
            }

            if (settings.BuildOnlyKnownTypes)
            {
                ReportRefusedType(typeId, declaredType, owner);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Reads a dictionary whose key and value types are known where it is read, from either shape AJson writes one in, adding
        /// each entry in typed code, so it needs neither reflection nor code made at runtime. Generated readers read their
        /// dictionary members with it. Anything that decides for itself how the dictionary is read (a constructor or converter
        /// registered for its type, a generated serializer, json naming a type of its own, json that is not a document or an
        /// array) is read the way any other value is.
        /// </summary>
        internal static TDictionary ReadDictionary<
            [DynamicallyAccessedMembers(kReflectionRequirements)] TDictionary,
            [DynamicallyAccessedMembers(kReflectionRequirements)] TKey,
            [DynamicallyAccessedMembers(kReflectionRequirements)] TValue
        > (JsonValue source, JsonInterpreterSettings settings, Json owner)
            where TDictionary : IDictionary<TKey, TValue>, new()
        {
            if (source == null)
            {
                return default;
            }

            settings = settings ?? JsonInterpreterSettings.Default;
            Type dictionaryType = typeof(TDictionary);
            bool isReadHere = (source.IsDocument || source.IsArray)
                && !settings.HasCustomConstructorFor(dictionaryType)
                && !TryGetConverterFor(dictionaryType, out _)
                && !AJsonGeneratedDispatch.TryGet(dictionaryType, out _)
                && !((source is JsonDocument document) && (document.ValueFor(JsonDocument.kTypeIndicator) != null));
            if (!isReadHere)
            {
                return BuildObjectForJson(dictionaryType, source, settings, owner) is TDictionary built ? built : default;
            }

            TDictionary dictionary = new TDictionary();
            FillDictionary(dictionary, source, settings, owner);
            return dictionary;
        }

        /// <summary>
        /// Reads into a dictionary that already exists, the value of a get-only property or readonly field, the way
        /// <see cref="FillCollectionInPlace"/> does any collection, but adding each entry in typed code. A dictionary that is null
        /// or read-only, or json that is neither a document nor an array, is reported to <paramref name="owner"/> and the
        /// dictionary is left as it was.
        /// </summary>
        internal static void FillDictionaryInPlace<
            [DynamicallyAccessedMembers(kReflectionRequirements)] TKey,
            [DynamicallyAccessedMembers(kReflectionRequirements)] TValue
        > (IDictionary<TKey, TValue> dictionary, string jsonKey, JsonValue source, JsonInterpreterSettings settings, Json owner)
        {
            if (dictionary == null)
            {
                owner?.AddError($"'{jsonKey}' is a get-only collection that is null, so there is nothing to read its values into. Skipping.");
                return;
            }

            if (!source.IsDocument && !source.IsArray)
            {
                owner?.AddError($"'{jsonKey}' is a get-only collection, and its json is not an array (or, for a dictionary, a document) it can be filled from. Skipping.");
                return;
            }

            if (dictionary.IsReadOnly)
            {
                owner?.AddError($"'{jsonKey}' is a get-only collection that is read-only, so it can not be filled. Skipping.");
                return;
            }

            dictionary.Clear();
            FillDictionary(dictionary, source, settings ?? JsonInterpreterSettings.Default, owner);
        }

        /// <summary>
        /// Adds the entries in <paramref name="source"/> to <paramref name="dictionary"/>. A document of its entries has each key
        /// read from its text, the way <see cref="FillDictionaryFromDocument"/> reads one. An array of Key and Value documents has
        /// each pair read the way AJson's own KeyValuePair constructor reads one, as the types its type ids name when it was
        /// written with them. An entry that can't be read is reported to <paramref name="owner"/> and skipped, and a later
        /// duplicate key replaces an earlier one.
        /// </summary>
        private static void FillDictionary<
            [DynamicallyAccessedMembers(kReflectionRequirements)] TKey,
            [DynamicallyAccessedMembers(kReflectionRequirements)] TValue
        > (IDictionary<TKey, TValue> dictionary, JsonValue source, JsonInterpreterSettings settings, Json owner)
        {
            if (source is JsonDocument entries)
            {
                foreach (KeyValuePair<string, JsonValue> entry in entries)
                {
                    if (entry.Key == JsonDocument.kTypeIndicator)
                    {
                        continue;
                    }

                    // A key read as its type's default could land on a good entry and replace it
                    if (!TryBuildObjectForJson(typeof(TKey), new JsonValue(entry.Key, isQuoted: true), settings, owner, out object builtKey)
                        || !(builtKey is TKey key))
                    {
                        owner?.AddError($"Could not read dictionary key '{entry.Key}' as a {typeof(TKey).Name}. Skipping the entry.");
                        continue;
                    }

                    bool isValueRead = TryBuildObjectForJson(typeof(TValue), entry.Value, settings, owner, out object builtValue);
                    dictionary[key] = isValueRead && (builtValue is TValue value) ? value : default;
                }

                return;
            }

            if (!(source is JsonArray pairs))
            {
                return;
            }

            foreach (JsonValue pairJson in pairs)
            {
                if (!(pairJson is JsonDocument pair))
                {
                    owner?.AddError($"KeyValuePair source must be a document - got {(pairJson.IsArray ? "array" : "value")}. Skipping the entry.");
                    continue;
                }

                if (!TryGetPairPartType(pair, JsonDocument.kKVPKeyTypeIndicator, typeof(TKey), settings, owner, out Type keyType))
                {
                    owner?.AddError($"Could not read a dictionary entry's Key as a {typeof(TKey).Name}. Skipping the entry.");
                    continue;
                }

                // A value whose type is refused is one that can't be read: its entry is kept, with the default
                bool isValueTypeKnown = TryGetPairPartType(pair, JsonDocument.kKVPValueTypeIndicator, typeof(TValue), settings, owner, out Type valueType);

                JsonValue keyJson = pair.ValueFor(nameof(KeyValuePair<object, object>.Key));
                if (keyJson == null)
                {
                    owner?.AddError("KeyValuePair source missing 'Key' field. Skipping the entry.");
                    continue;
                }

                if (!TryBuildObjectForJson(keyType, keyJson, settings, owner, out object builtPairKey)
                    || !(builtPairKey is TKey pairKey))
                {
                    owner?.AddError($"Could not read a dictionary entry's Key as a {typeof(TKey).Name}. Skipping the entry.");
                    continue;
                }

                JsonValue valueJson = pair.ValueFor(nameof(KeyValuePair<object, object>.Value));
                if (valueJson == null)
                {
                    owner?.AddError("KeyValuePair source missing 'Value' field");
                }

                object builtPairValue = null;
                bool isPairValueRead = isValueTypeKnown && (valueJson != null) && TryBuildObjectForJson(valueType, valueJson, settings, owner, out builtPairValue);
                dictionary[pairKey] = isPairValueRead && (builtPairValue is TValue pairValue) ? pairValue : default;
            }
        }

        // ===============================[ Object-to-Json Implementation ]===========================
        // The reflection branch reads property metadata off source.GetType(). The trimmer cannot
        // statically verify which members of the runtime type are needed - that depends on what
        // the caller actually passes in. Consumers that want trim safety should opt their types
        // into [OptimizeAJson] (the source-gen path short-circuits to generated code before any
        // reflection runs) or annotate their consumer-side type holder with
        // [DynamicallyAccessedMembers].
        public static void FillOutJsonBuilderForObject (object source, JsonBuilder target)
        {
            if (source == null || !target.TryBeginWriting(source, out bool isTracked))
            {
                return;
            }

            try
            {
                WriteObject(source, target);
            }
            finally
            {
                if (isTracked)
                {
                    target.EndWriting(source);
                }
            }
        }

        [UnconditionalSuppressMessage("Trimming", "IL2075",
            Justification = "Reflection-path serializer; trim-safe path is [OptimizeAJson] on the consumer type or DynamicallyAccessedMembers on the holder.")]
        private static void WriteObject (object source, JsonBuilder target)
        {
            // An array's item is started as a document when its own type looks like one. A [JsonPropertyAsSelf] type then writes
            //  another value in its place, which may be a single value or an array, and a document has nowhere to put either.
            if (target.IsUnwrittenDocumentItem && !IsDocumentData(source, target.BuilderSettings))
            {
                target.ReleaseUnwrittenDocumentItem();
            }

            // Get-only members to write on top of this value's defaults, from a [JsonIncludeReadOnlyInWrite] on the member that
            //  holds it. A collection passes them on to each of its items, and a dictionary to each of its values.
            ReadOnlyWriteIncludes includes = target.ReadOnlyIncludes;

            Type sourceType = source.GetType();
            if (TryWriteWithItsOwnWriter(source, sourceType, target))
            {
                if (includes != null)
                {
                    WriteReadOnlyIncludesAfterItsOwnWriter(source, sourceType, target, includes);
                }

                return;
            }

            // Array / IEnumerable path. A dictionary whose keys are written as single values goes down
            //  as a document of its entries instead.
            if (typeof(IEnumerable).IsAssignableFrom(sourceType))
            {
                if (TryWriteDictionaryAsDocument(source, target, includes: includes))
                {
                    return;
                }

                if (source is Array { Rank: > 1 } grid)
                {
                    WriteGridDimension(grid, 0, new int[grid.Rank], target, includes);
                    return;
                }

                JsonBuilder array = target.StartArray();

                // A nested array is written into this one by the recursive call in WriteArrayItem, which takes the includes from
                //  here
                array.ReadOnlyIncludes = includes;
                foreach (object item in (IEnumerable)source)
                {
                    WriteArrayItem(array, item, includes);
                }

                target.End();
                return;
            }

            // A KeyValuePair is written the one way every pair is (WriteKeyValuePair), so its null value is written as null,
            //  the same as a generated dictionary writer's pair. Where dynamic code isn't available that takes the KVP
            //  type-id flags in the settings; without them, the pair is refused below, since its Key and Value are read by
            //  reflection here.
            if (sourceType.IsGenericType
                && (typeof(KeyValuePair<,>) == sourceType.GetGenericTypeDefinition())
                && (target.BuilderSettings.HasAnyKVPTypeIdWriteInstructions || DynamicCodeAvailability.IsSupported))
            {
                JsonBuilder entry = target;
                if (!target.IsArrayItem)
                {
                    target = target.StartDocument();
                }

                object key = sourceType.GetProperty(nameof(KeyValuePair<object, object>.Key)).GetValue(source);
                object value = sourceType.GetProperty(nameof(KeyValuePair<object, object>.Value)).GetValue(source);
                if (!WriteKeyValuePair(target, key, sourceType.GenericTypeArguments[0], value, sourceType.GenericTypeArguments[1], sourceType, includes))
                {
                    // Its key is reported already, and the pair is left out whole, the way a refused value is left out
                    if (entry.Parent != null)
                    {
                        entry.Parent.Children.Remove(entry);
                    }
                    else
                    {
                        target.Children.Clear();
                    }
                }

                return;
            }

            // Document path. A platform without dynamic code doesn't write a type's members by reflection, so the type
            //  is left out, and the Json the build makes says so.
            bool isKeyValuePair = sourceType.IsGenericType && (sourceType.GetGenericTypeDefinition() == typeof(KeyValuePair<,>));
            string refusal = ReflectionPathRefusalFor(sourceType, isKeyValuePair ? kKeyValuePairRemedy : null);
            if (refusal != null)
            {
                target.AddError(refusal);
                target.Parent?.Children.Remove(target);
                return;
            }

            MemberSet members = GetMemberSet(sourceType);
            DataMember[] membersToWrite = (sourceType.IsSimpleType() || !target.BuilderSettings.UseReadonlyObjectProperties)
                ? members.WrittenByDefault
                : members.WithGetter;

            // A document with nothing to write is dropped from its parent, unless it carries a type
            //  id. For a type with no data members the type id is the whole value: an empty marker
            //  type in an interface-typed property or a list has to come back as an instance of that
            //  type, not vanish and read back as null (or shift the list).
            eTypeIdInfo typeIdToWrite = target.BuilderSettings.TypeIdToWrite;
            bool hasTypeId = TryGetTypeIdForType(typeIdToWrite, sourceType, out string typeId);
            if (membersToWrite.Length == 0)
            {
                LogIfStateIsHidden(sourceType);
                if (!hasTypeId && target.Parent != null)
                {
                    target.Parent.Children.Remove(target);
                    return;
                }
            }

            if (!target.IsArrayItem)
            {
                target = target.StartDocument();
            }

            if (hasTypeId)
            {
                target.AddProperty(JsonDocument.kTypeIndicator, typeId);
            }

            foreach (DataMember member in membersToWrite)
            {
                ApplyDocumentMember(target, source, member, includes?.ChildFor(member.Info.Name));
            }

            if (includes != null)
            {
                WriteReadOnlyIncludes(target, source, sourceType, includes, membersToWrite);
            }
        }

        private static void WriteArrayItem (JsonBuilder array, object item, ReadOnlyWriteIncludes includes)
        {
            // A null item is json's null literal, in a list as much as an array, so it keeps its place and every
            //  item after it keeps its index, and it reads back as null. An empty stand-in for the element type
            //  ([] or {}) reads back as an empty instance instead, and a string's [] doesn't read at all.
            if (item == null)
            {
                array.AddArrayItem(null);
                return;
            }

            // The item itself goes in rather than its text, so it is written, and quoted or not,
            //  by its own type: text added as a string is always quoted, a number included
            if (IsValueData(item, array.BuilderSettings))
            {
                array.AddArrayItem(item);
            }
            else if (IsArrayData(item, array.BuilderSettings) && !IsWrittenAsOneOfItsProperties(item.GetType()))
            {
                FillOutJsonBuilderForObject(item, array);
            }
            else
            {
                JsonBuilder arrayItem = array.StartDocument();
                arrayItem.ReadOnlyIncludes = includes;
                FillOutJsonBuilderForObject(item, arrayItem);
            }
        }

        /// <summary>
        /// Writes one dimension of an array that has several as an array, with the next one's arrays in it and the items in the
        /// last. Enumerating such an array gives its items in one flat run, which couldn't be read back.
        /// </summary>
        /// <param name="indices">Where in <paramref name="grid"/> this is, filled in up to <paramref name="dimension"/></param>
        private static void WriteGridDimension (Array grid, int dimension, int[] indices, JsonBuilder target, ReadOnlyWriteIncludes includes)
        {
            JsonBuilder array = target.StartArray();
            array.ReadOnlyIncludes = includes;
            int first = grid.GetLowerBound(dimension);
            for (int offset = 0; offset < grid.GetLength(dimension); ++offset)
            {
                indices[dimension] = first + offset;
                if (dimension == grid.Rank - 1)
                {
                    WriteArrayItem(array, grid.GetValue(indices), includes);
                }
                else
                {
                    WriteGridDimension(grid, dimension + 1, indices, array, includes);
                }
            }
        }

        /// <summary>
        /// Writes a dictionary whose key and value types are known where it is written. The text is what
        /// <see cref="FillOutJsonBuilderForObject"/> writes for it, a document of its entries when its keys are each a single
        /// value and an array of Key and Value documents otherwise, but each pair's Key and Value are read in typed code, so the
        /// pairs need neither reflection nor code made at runtime. Generated serializers write their dictionary members with it.
        /// </summary>
        internal static void FillOutJsonBuilderForDictionary<TKey, TValue> (IEnumerable<KeyValuePair<TKey, TValue>> source, JsonBuilder target)
        {
            if (source == null || !target.TryBeginWriting(source, out bool isTracked))
            {
                return;
            }

            try
            {
                WriteDictionary(source, target);
            }
            finally
            {
                if (isTracked)
                {
                    target.EndWriting(source);
                }
            }
        }

        private static void WriteDictionary<TKey, TValue> (IEnumerable<KeyValuePair<TKey, TValue>> source, JsonBuilder target)
        {
            // A [JsonIncludeReadOnlyInWrite] on the member holding the dictionary applies to each of its values
            ReadOnlyWriteIncludes includes = target.ReadOnlyIncludes;
            if (TryWriteWithItsOwnWriter(source, source.GetType(), target)
                || TryWriteDictionaryAsDocument(source, target, BoxEntries(source), includes))
            {
                return;
            }

            // The array path in FillOutJsonBuilderForObject, item for item, except that a pair nothing else writes is written
            //  from its typed Key and Value instead of the reflection path's walk of its members
            Type pairType = typeof(KeyValuePair<TKey, TValue>);
            JsonBuilder array = target.StartArray();
            array.ReadOnlyIncludes = includes;
            foreach (KeyValuePair<TKey, TValue> pair in source)
            {
                object boxedPair = pair;
                if (IsValueData(boxedPair, target.BuilderSettings))
                {
                    array.AddArrayItem(boxedPair);
                }
                else if (IsArrayData(boxedPair, target.BuilderSettings))
                {
                    FillOutJsonBuilderForObject(boxedPair, array);
                }
                else
                {
                    JsonBuilder pairDocument = array.StartDocument();
                    if (!TryWriteWithItsOwnWriter(boxedPair, pairType, pairDocument)
                        && !WriteKeyValuePair(pairDocument, pair.Key, typeof(TKey), pair.Value, typeof(TValue), pairType, includes))
                    {
                        // Its key is reported already, and the entry is left out whole
                        array.Children.Remove(pairDocument);
                    }
                }
            }

            target.End();
        }

        // ===============================[ Internal Helpers ]===========================
        /// <summary>
        /// Writes <paramref name="source"/> through whatever owns how its type is written, ahead of the array and member walks:
        /// a string maker registered on the settings, a converter, itself when it is json already, a generated serializer, its
        /// [JsonPropertyAsSelf] property, or the string maker for a single value
        /// </summary>
        /// <returns>True if it was written, false if the array or member walk writes it</returns>
        [UnconditionalSuppressMessage("Trimming", "IL2070",
            Justification = "Reflection-path serializer; trim-safe path is [OptimizeAJson] on the consumer type or DynamicallyAccessedMembers on the holder.")]
        private static bool TryWriteWithItsOwnWriter (object source, Type sourceType, JsonBuilder target)
        {
            // A string maker registered on the settings is the most specific ask, then a converter, and either one owns how
            //  the type is written
            JsonStringMaker registeredMaker = target.BuilderSettings.TryGetRegisteredStringMakerFor(sourceType);
            if (registeredMaker != null)
            {
                ApplySimpleValue(target, registeredMaker(source), IsUsuallyQuotedFor(sourceType));
                return true;
            }

            if (TryGetConverterFor(sourceType, out JsonValueConverter converter))
            {
                converter.Write(source, target);
                return true;
            }

            if (source is JsonValue json)
            {
                WriteJson(json, target);
                return true;
            }

            // Source-gen fast path. The generated writer handles document-startup, type-id header,
            //  and per-property writes in a single explicit call, with no reflection on the property
            //  loop. Value-typed properties are still boxed: each one goes through
            //  JsonBuilder.AddProperty, which takes an object.
            if (AJsonGeneratedDispatch.TryGet(sourceType, out AJsonGeneratedSerializer generated))
            {
                generated.Writer(source, target);
                return true;
            }

            // Class-level [JsonPropertyAsSelf] elevation - the named property's value is written in
            //  the source's place, the whole way through, so a converter or generated serializer for
            //  it is used the same as anywhere else (the generated writer does the same). Null elevated
            //  value falls out as a no-op (matches the null-property omit policy the outer property
            //  handler applies).
            JsonPropertyAsSelfAttribute elevatedAttr = sourceType.GetCustomAttribute<JsonPropertyAsSelfAttribute>(inherit: true);
            if (elevatedAttr != null)
            {
                PropertyInfo elevatedProp = sourceType.GetProperty(elevatedAttr.PropertyName, BindingFlags.Public | BindingFlags.Instance);
                if (elevatedProp != null)
                {
                    FillOutJsonBuilderForObject(elevatedProp.GetValue(source), target);
                    return true;
                }
            }

            // Simple value path.
            if (TryGetSimpleStringValue(target.BuilderSettings, sourceType, source, out bool isUsuallyQuoted, out string value))
            {
                ApplySimpleValue(target, value, isUsuallyQuoted);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Writes json that is already json, such as part of another document, as what it is. The build makes nodes of its own
        /// from it, so <paramref name="source"/> stays in the document it came from, and the two can be edited separately.
        /// </summary>
        private static void WriteJson (JsonValue source, JsonBuilder target)
        {
            if (source is JsonDocument sourceDocument)
            {
                JsonBuilder document = (target.IsArrayItem && target.IsDocument) ? target : target.StartDocument();
                foreach (KeyValuePair<string, JsonValue> entry in sourceDocument)
                {
                    FillOutJsonBuilderForObject(entry.Value, document.StartProperty(entry.Key));
                }
            }
            else if (source is JsonArray sourceArray)
            {
                JsonBuilder array = target.StartArray();
                foreach (JsonValue item in sourceArray)
                {
                    array.AddArrayItem(item);
                }
            }
            else
            {
                ApplySimpleValue(target, source.StringValue, source.IsQuoted);
                if (source.IsNull)
                {
                    (target.DocumentKVPValue ?? target).MarkAsNull();
                }
            }
        }

        /// <summary>
        /// Writes a KeyValuePair into <paramref name="pairDocument"/> the way AJson writes one: the key and value type ids first
        /// when the settings ask for KeyValuePair type ids, otherwise the pair's own type id when the settings write one for it,
        /// then Key and Value, each left out when null. A dictionary not written as a document of its entries is an array of these.
        /// </summary>
        /// <param name="keyType">The pair's key type, which decides how the key is written, the way a member's declared type does</param>
        /// <param name="valueType">The pair's value type, which decides how the value is written</param>
        /// <param name="pairType">The KeyValuePair type, for its own type id</param>
        /// <param name="valueIncludes">Get-only members to write on top of the value's defaults, from the dictionary's member</param>
        /// <returns>
        /// False when the key could not be written whole, which is reported to the build, and then the value isn't written. The
        /// caller leaves the whole pair out: a pair with no key, or part of one, reads back as an error of its own or as some
        /// other key, never as the entry it was.
        /// </returns>
        private static bool WriteKeyValuePair (JsonBuilder pairDocument, object key, Type keyType, object value, Type valueType, Type pairType, ReadOnlyWriteIncludes valueIncludes)
        {
            JsonBuilderSettings settings = pairDocument.BuilderSettings;
            if (settings.HasAnyKVPTypeIdWriteInstructions)
            {
                if (TryGetTypeIdForType(settings.KeyValuePairKeyTypeIdToWrite, key?.GetType() ?? keyType, out string keyTypeId))
                {
                    pairDocument.AddProperty(JsonDocument.kKVPKeyTypeIndicator, keyTypeId);
                }

                if (TryGetTypeIdForType(settings.KeyValuePairValueTypeIdToWrite, value?.GetType() ?? valueType, out string valueTypeId))
                {
                    pairDocument.AddProperty(JsonDocument.kKVPValueTypeIndicator, valueTypeId);
                }
            }
            else if (TryGetTypeIdForType(settings.TypeIdToWrite, pairType, out string pairTypeId))
            {
                pairDocument.AddProperty(JsonDocument.kTypeIndicator, pairTypeId);
            }

            // Whatever inside the key can't be written notes it on the build as it goes (a key type with no generated serializer
            //  where dynamic code isn't available, or a member of one), so a change in the count is a key that didn't go in whole
            int errorsBeforeTheKey = pairDocument.ErrorCount;
            _TryWriteMember(pairDocument, nameof(KeyValuePair<object, object>.Key), key, keyType, null);
            if (pairDocument.ErrorCount != errorsBeforeTheKey)
            {
                return false;
            }

            // A null value is written as json's null literal, where a null member is left out: a pair with no Value is
            //  reported when it's read, so leaving a null out would read back as an error rather than the entry it was. So is a
            //  value the build left out.
            if (!_TryWriteMember(pairDocument, nameof(KeyValuePair<object, object>.Value), value, valueType, valueIncludes))
            {
                pairDocument.AddNullProperty(nameof(KeyValuePair<object, object>.Value));
            }

            return true;

            // What ApplyDocumentMember does for a member with no AJson attributes, which Key and Value never have. False when
            //  there was nothing to write.
            static bool _TryWriteMember (JsonBuilder document, string name, object member, Type memberType, ReadOnlyWriteIncludes includes)
            {
                if (member == null)
                {
                    return false;
                }

                if (TryGetSimpleStringValue(document.BuilderSettings, memberType, member, out _, out _))
                {
                    document.AddProperty(name, member);
                    if (includes != null)
                    {
                        LogReadOnlyIncludesOnASingleValue(member.GetType(), includes);
                    }

                    return true;
                }

                JsonBuilder valueBuilder = document.StartProperty(name);
                valueBuilder.ReadOnlyIncludes = includes;
                FillOutJsonBuilderForObject(member, valueBuilder);
                return !valueBuilder.IsLeftOut;
            }
        }

        /// <summary>
        /// A dictionary's typed entries, boxed into the shape <see cref="TryWriteDictionaryAsDocument"/> takes, so it never has
        /// to find them through reflection
        /// </summary>
        private static IEnumerable<KeyValuePair<object, object>> BoxEntries<TKey, TValue> (IEnumerable<KeyValuePair<TKey, TValue>> source)
        {
            foreach (KeyValuePair<TKey, TValue> pair in source)
            {
                yield return new KeyValuePair<object, object>(pair.Key, pair.Value);
            }
        }

        /// <summary>
        /// Whether AJson may read or write <paramref name="type"/>'s members by reflection: always where dynamic code is supported,
        /// never where it isn't (an iOS build compiled ahead of time). There, a type without a generated serializer is reported once
        /// to the log, and to <paramref name="owner"/> every time, naming the source generator as the way to read and write it.
        /// </summary>
        /// <param name="remedy">What to tell the reader to do instead; the [OptimizeAJson] source generator when not given</param>
        internal static bool CanUseReflectionPathFor (Type type, Json owner, string remedy = null)
        {
            string refusal = ReflectionPathRefusalFor(type, remedy);
            if (refusal == null)
            {
                return true;
            }

            owner?.AddError(refusal);
            return false;
        }

        /// <summary>
        /// Why AJson may not read or write <paramref name="type"/>'s members by reflection here, or null when it may. It always
        /// may where dynamic code is supported, and never where it isn't (an iOS build compiled ahead of time), where the reason
        /// is logged once per type.
        /// </summary>
        /// <param name="remedy">What to tell the reader to do instead; the [OptimizeAJson] source generator when not given</param>
        private static string ReflectionPathRefusalFor (Type type, string remedy)
        {
            // The reflection path walks a type's members, which works anywhere, but the collections and generic types it
            //  builds along the way need code made at runtime that an ahead of time compiled build may not have. So rather
            //  than failing somewhere deep in a read, a platform without dynamic code is pointed at the generated
            //  serializer up front, which names every member and type it uses in code the compiler sees. A platform with a
            //  JIT keeps the reflection path.
            if (DynamicCodeAvailability.IsSupported)
            {
                return null;
            }

            remedy = remedy ?? "Mark it [OptimizeAJson] so the AJson source generator writes its serializer.";
            string message = $"{type.FullName} has no generated serializer, and on a platform without dynamic code (an iOS build compiled ahead of time) AJson does not read or write a type's members by reflection. {remedy}";
            if (g_typesLoggedAsNeedingGeneration.TryAdd(type, 0))
            {
                Logger.LogError($"[AJson] {message}");
            }

            return message;
        }

        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kInterfaceCheckJustification)]
        private static bool IsDictionaryType (Type type)
        {
            return (type.FindBaseTypeOrInterface(typeof(IDictionary<,>)) != null)
                || (type.FindBaseTypeOrInterface(typeof(IReadOnlyDictionary<,>)) != null);
        }

        /// <summary>
        /// Writes <paramref name="source"/> as a document of its entries, { "key": value, ... }, when it is a dictionary
        /// written that way (see <see cref="IsDictionaryWrittenAsDocument"/>). An entry with a null value is written as json's
        /// null literal, "key" : null, where a null member is left out: an entry is data, and a member is shape.
        /// </summary>
        /// <param name="entries">The dictionary's entries, when the caller has them typed; found from the dictionary when not given</param>
        /// <param name="includes">Get-only members to write on top of each value's defaults, from the dictionary's member</param>
        /// <returns>True if it was written, false if it is written some other way</returns>
        private static bool TryWriteDictionaryAsDocument (object source, JsonBuilder target, IEnumerable<KeyValuePair<object, object>> entries = null, ReadOnlyWriteIncludes includes = null)
        {
            if (!IsDictionaryWrittenAsDocument(source, target.BuilderSettings, out Type dictionaryInterface, out JsonStringMaker keyMaker, entries))
            {
                return false;
            }

            JsonBuilder document = (target.IsArrayItem && target.IsDocument) ? target : target.StartDocument();
            foreach (KeyValuePair<object, object> entry in entries ?? EnumerateDictionaryEntries(source, dictionaryInterface))
            {
                string key = keyMaker(entry.Key);
                if (entry.Value == null)
                {
                    // Left out, the entry would be lost on a round trip, key and all
                    document.AddNullProperty(key);
                }
                else if (TryGetSimpleStringValue(document.BuilderSettings, entry.Value.GetType(), entry.Value, out _, out _))
                {
                    document.AddProperty(key, entry.Value);
                    if (includes != null)
                    {
                        LogReadOnlyIncludesOnASingleValue(entry.Value.GetType(), includes);
                    }
                }
                else
                {
                    JsonBuilder valueBuilder = document.StartProperty(key);
                    valueBuilder.ReadOnlyIncludes = includes;
                    FillOutJsonBuilderForObject(entry.Value, valueBuilder);
                    if (valueBuilder.IsLeftOut)
                    {
                        document.AddNullProperty(key);
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Whether <paramref name="value"/> is a dictionary written as a document of its entries: one whose key type is written
        /// as a single value (a string, a number, an enum, anything a converter writes as one value), written with no
        /// KeyValuePair type ids asked for, and with no key whose text is one of AJson's own markers, which a read would take
        /// as the marker. Any other dictionary is written as an array of Key and Value documents.
        /// </summary>
        /// <param name="entries">The dictionary's entries, when the caller has them typed; found from the dictionary when not given</param>
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kInterfaceCheckJustification)]
        private static bool IsDictionaryWrittenAsDocument (object value, JsonBuilderSettings settings, out Type dictionaryInterface, out JsonStringMaker keyMaker, IEnumerable<KeyValuePair<object, object>> entries = null)
        {
            keyMaker = null;
            dictionaryInterface = value.GetType().FindBaseTypeOrInterface(typeof(IDictionary<,>));
            if (dictionaryInterface == null || settings.HasAnyKVPTypeIdWriteInstructions)
            {
                return false;
            }

            keyMaker = settings.TryGetJsonValueStringMakerFor(dictionaryInterface.GenericTypeArguments[0]);
            if (keyMaker == null)
            {
                return false;
            }

            foreach (KeyValuePair<object, object> entry in entries ?? EnumerateDictionaryEntries(value, dictionaryInterface))
            {
                string key = keyMaker(entry.Key);
                if (key == JsonDocument.kTypeIndicator || key == JsonDocument.kAJsonVersionIndicator)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// A dictionary's entries, through the non-generic IDictionary when it has one (every .NET dictionary does), or else
        /// through its KeyValuePairs
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2075",
            Justification = "KeyValuePair<,> is intrinsic and its Key and Value always preserved; it is made from the consumer's own dictionary type.")]
        [UnconditionalSuppressMessage("AOT", "IL3050",
            Justification = "Reflection-path read of a dictionary the consumer passed in, which only lacks the non-generic IDictionary when it is the consumer's own type.")]
        private static IEnumerable<KeyValuePair<object, object>> EnumerateDictionaryEntries (object dictionary, Type dictionaryInterface)
        {
            if (dictionary is IDictionary untyped)
            {
                foreach (DictionaryEntry entry in untyped)
                {
                    yield return new KeyValuePair<object, object>(entry.Key, entry.Value);
                }

                yield break;
            }

            Type pairType = typeof(KeyValuePair<,>).MakeGenericType(dictionaryInterface.GenericTypeArguments);
            PropertyInfo keyProperty = pairType.GetProperty(nameof(KeyValuePair<object, object>.Key));
            PropertyInfo valueProperty = pairType.GetProperty(nameof(KeyValuePair<object, object>.Value));
            foreach (object pair in (IEnumerable)dictionary)
            {
                yield return new KeyValuePair<object, object>(keyProperty.GetValue(pair), valueProperty.GetValue(pair));
            }
        }

        /// <param name="target">The document the member is written into</param>
        /// <param name="memberSource">The object that holds the member</param>
        /// <param name="member">The member to write</param>
        /// <param name="includesFromParent">
        /// Get-only members to write on top of the member's value's defaults, given by a [JsonIncludeReadOnlyInWrite] further up
        /// (the Right of "Bounds.Right"). They join the member's own.
        /// </param>
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = kNestedTypeJustification)]
        private static void ApplyDocumentMember (JsonBuilder target, object memberSource, DataMember member, ReadOnlyWriteIncludes includesFromParent = null)
        {
            string key = member.JsonKey;
            object sourceValue = member.GetValue(memberSource);

            if (sourceValue == null)
            {
                return;
            }

            ReadOnlyWriteIncludes includes = ReadOnlyWriteIncludes.Merge(member.ReadOnlyIncludes, includesFromParent);

            // [JsonOmitIfDefault] - skip the member if the value matches a default. Three sources
            //  in priority order: per-attribute explicit, settings-registered equivalent, then the
            //  type's zero value.
            JsonOmitIfDefaultAttribute omitAttr = member.Info.GetCustomAttribute<JsonOmitIfDefaultAttribute>(inherit: true);
            if (omitAttr != null && IsConsideredDefault(target.BuilderSettings, member.Type, sourceValue, omitAttr))
            {
                return;
            }

            // [JsonRuntimeTypeEval] - wrap the value in a type-id-bearing doc so the read path can
            //  recover the concrete runtime type for the member (typically an object/interface).
            JsonRuntimeTypeEvalAttribute runtimeTypeEval = member.Info.GetCustomAttribute<JsonRuntimeTypeEvalAttribute>(inherit: false);
            if (runtimeTypeEval != null
                && TryGetTypeIdForType(runtimeTypeEval.TypeWriteTarget, sourceValue.GetType(), out string runtimeTypeId))
            {
                JsonBuilder wrapperDoc = target.StartProperty(key).StartDocument();
                wrapperDoc.AddProperty(JsonDocument.kTypeIndicator, runtimeTypeId);
                JsonBuilder valueBuilder = wrapperDoc.StartProperty(JsonDocument.kRuntimeTypeEvalValue);
                valueBuilder.ReadOnlyIncludes = includes;
                FillOutJsonBuilderForObject(sourceValue, valueBuilder);
                return;
            }

            // Whether it is quoted is up to the value's own type, which may be a subclass of the member's with a converter of its
            //  own, so that is left to AddProperty
            if (TryGetSimpleStringValue(target.BuilderSettings, member.Type, sourceValue, out _, out _))
            {
                target.AddProperty(key, sourceValue);
                if (includes != null)
                {
                    LogReadOnlyIncludesOnASingleValue(sourceValue.GetType(), includes);
                }
            }
            else
            {
                JsonBuilder propertyBuilder = target.StartProperty(key);
                propertyBuilder.ReadOnlyIncludes = includes;
                FillOutJsonBuilderForObject(sourceValue, propertyBuilder);
            }
        }

        /// <summary>
        /// Writes the members a [JsonIncludeReadOnlyInWrite] names on <paramref name="source"/>, its document already written
        /// into <paramref name="document"/>. Each name is looked up on the runtime type, so a member declared as a base type
        /// writes what its subtype has. One that matches no public property or field is logged once per type and name, unless its
        /// attribute passed eAllowedProperties.DerivedTypes, which says a value without it is expected.
        /// </summary>
        /// <param name="document">The document <paramref name="source"/> was written into</param>
        /// <param name="source">The value whose members are named</param>
        /// <param name="sourceType">Its runtime type</param>
        /// <param name="includes">The names, as a tree</param>
        /// <param name="writtenWithIncludes">
        /// The members the reflection path already wrote, each with the names below it, which are left alone. Null for a document
        /// something else wrote (a generated serializer): there a named member already written is written again, in its place,
        /// when it has names below it, so they reach its value.
        /// </param>
        private static void WriteReadOnlyIncludes (JsonBuilder document, object source, Type sourceType, ReadOnlyWriteIncludes includes, DataMember[] writtenWithIncludes)
        {
            DataMember[] members = GetMemberSet(sourceType).All;
            foreach (string name in includes.Names)
            {
                if (writtenWithIncludes != null && FindMemberByName(writtenWithIncludes, name) != null)
                {
                    continue;
                }

                DataMember member = FindMemberByName(members, name);
                if (member == null || !member.CanGet)
                {
                    // With eAllowedProperties.DerivedTypes the name is only on some subtypes, so a value without it is expected
                    if (!includes.IsAllowedMissing(name))
                    {
                        LogUnmatchedReadOnlyInclude(sourceType, includes.PathTo(name), name);
                    }

                    continue;
                }

                ReadOnlyWriteIncludes below = includes.ChildFor(name);
                JsonBuilder alreadyWritten = document.Children.Find(child => child.Key == member.JsonKey);
                if (alreadyWritten != null && below == null)
                {
                    continue;
                }

                int childCountBefore = document.Children.Count;
                ApplyDocumentMember(document, source, member, below);
                if (alreadyWritten != null && document.Children.Count > childCountBefore)
                {
                    // Written again with the names below it, so the new one takes the old one's place
                    int lastIndex = document.Children.Count - 1;
                    JsonBuilder rewritten = document.Children[lastIndex];
                    document.Children.RemoveAt(lastIndex);
                    document.Children[document.Children.IndexOf(alreadyWritten)] = rewritten;
                }
            }
        }

        /// <summary>
        /// After something other than the reflection member walk wrote <paramref name="source"/>, adds the members a
        /// [JsonIncludeReadOnlyInWrite] names to what it wrote. Only a generated serializer writes a document of the type's own
        /// members to add to. A [JsonPropertyAsSelf] type hands the names on to the value it writes in its place, along with the
        /// builder. Anything else wrote one value, or decided for itself what to write, and there is nothing to add to.
        /// </summary>
        private static void WriteReadOnlyIncludesAfterItsOwnWriter (object source, Type sourceType, JsonBuilder target, ReadOnlyWriteIncludes includes)
        {
            if (sourceType.GetCustomAttribute<JsonPropertyAsSelfAttribute>(inherit: true) != null)
            {
                return;
            }

            JsonBuilder document = target.IsDocument ? target : target.DocumentKVPValue;
            bool wasGenerated = target.BuilderSettings.TryGetRegisteredStringMakerFor(sourceType) == null
                && !TryGetConverterFor(sourceType, out _)
                && AJsonGeneratedDispatch.TryGet(sourceType, out _);

            if (wasGenerated && document != null && document.IsDocument)
            {
                WriteReadOnlyIncludes(document, source, sourceType, includes, writtenWithIncludes: null);
            }
            else
            {
                LogReadOnlyIncludesOnASingleValue(sourceType, includes);
            }
        }

        /// <summary>
        /// The member of that name, the most derived one when a derived class declares it again, or null when there is none
        /// </summary>
        private static DataMember FindMemberByName (DataMember[] members, string name)
        {
            DataMember found = null;
            for (int i = 0; i < members.Length; ++i)
            {
                if (members[i].Info.Name == name
                    && (found == null || members[i].Info.DeclaringType.IsSubclassOf(found.Info.DeclaringType)))
                {
                    found = members[i];
                }
            }

            return found;
        }

        private static void LogUnmatchedReadOnlyInclude (Type type, string path, string name)
        {
            if (g_readOnlyIncludesLogged.TryAdd($"{type.AssemblyQualifiedName}|{path}", 0))
            {
                Logger.LogError($"[AJson] [JsonIncludeReadOnlyInWrite] names '{path}', but '{type.FullName}' has no public property or field named '{name}' to write, so it is left out.");
            }
        }

        private static void LogReadOnlyIncludesOnASingleValue (Type type, ReadOnlyWriteIncludes includes)
        {
            if (g_readOnlyIncludesLogged.TryAdd($"{type.AssemblyQualifiedName}|{includes.Path}|single", 0))
            {
                string names = String.Join(", ", includes.Names.Select(includes.PathTo));
                Logger.LogError($"[AJson] [JsonIncludeReadOnlyInWrite] names members of '{type.FullName}' ({names}), but it is written as one value, or by a converter of its own, so there are no members to add.");
            }
        }

        private static bool IsConsideredDefault (JsonBuilderSettings settings, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type propertyType, object value, JsonOmitIfDefaultAttribute attr)
        {
            if (value == null)
            {
                return true;
            }

            // Per-attribute explicit default. Attribute arguments for enum values get stored as
            //  the underlying integer, so coerce both sides through the property type before
            //  comparing - otherwise an `eFoo.Center` argument never equals the boxed enum value.
            if (attr.HasExplicitDefault)
            {
                object attrDefault = attr.ExplicitDefault;
                if (attrDefault != null && propertyType.IsEnum && attrDefault.GetType() != propertyType)
                {
                    attrDefault = Enum.ToObject(propertyType, attrDefault);
                }
                // A number of another width (2.5 given for a float) is converted to the value's own type, the same cast the
                //  generated writer emits, or the two would disagree about whether to omit it
                else if (attrDefault != null
                    && (attrDefault.GetType() != value.GetType())
                    && (attrDefault is IConvertible)
                    && (value.GetType().IsPrimitive || (value is decimal)))
                {
                    attrDefault = Convert.ChangeType(attrDefault, value.GetType(), System.Globalization.CultureInfo.InvariantCulture);
                }
                return Equals(value, attrDefault);
            }

            // Settings-level explicit default - lets non-const-expressible types (Vector2, Guid, etc.)
            //  participate by registering an instance to compare against.
            if (settings.TryGetDefaultEquivalent(propertyType, out object registeredDefault))
            {
                return Equals(value, registeredDefault);
            }

            // Zero-value default for value types. Reference types reach here only when value is
            //  non-null (already returned true above) so they are non-default by definition.
            if (propertyType.IsValueType)
            {
                return Equals(value, Activator.CreateInstance(propertyType));
            }

            return false;
        }

        private static bool TryGetSimpleStringValue (JsonBuilderSettings settings, Type type, object instance, out bool isUsuallyQuoted, out string stringValue)
        {
            JsonStringMaker maker = settings.TryGetJsonValueStringMakerFor(type);
            if (maker == null)
            {
                isUsuallyQuoted = false;
                stringValue = null;
                return false;
            }

            stringValue = maker(instance);

            // A scalar converter says for itself whether its text is quoted, unless a maker registered on the settings stands
            //  in front of it
            JsonScalarConverter scalarConverter = null;
            if (settings.TryGetRegisteredStringMakerFor(type) == null
                && TryGetConverterFor(type, out JsonValueConverter converter))
            {
                scalarConverter = converter as JsonScalarConverter;
            }

            isUsuallyQuoted = scalarConverter?.IsUsuallyQuoted ?? IsUsuallyQuotedFor(type);
            return true;
        }

        /// <summary>
        /// Whether a simple value of <paramref name="type"/> is written as a json string: a string, a char or an enum is, a
        /// number (any width, signed or not) or a bool is not, and anything else written as one value is
        /// </summary>
        internal static bool IsUsuallyQuotedFor (Type type)
        {
            if (type == typeof(string) || type == typeof(char) || type.IsEnum)
            {
                return true;
            }

            bool isNumber = (type.IsPrimitive && type != typeof(bool)) || type == typeof(decimal) || type.IsNumericType();
            return !isNumber && type != typeof(bool);
        }

        /// <summary>
        /// Whether <paramref name="type"/> is marked [JsonPropertyAsSelf], so that what it is written as is up to the property's
        /// value and says nothing about the type itself, a collection included
        /// </summary>
        internal static bool IsWrittenAsOneOfItsProperties (Type type) => type.GetCustomAttribute<JsonPropertyAsSelfAttribute>(inherit: true) != null;

        // The value goes into the tree as it is. Escaping belongs to the text: JsonWriter escapes
        //  it on the way out and JsonReader unescapes it on the way in.
        internal static void ApplySimpleValue (JsonBuilder target, string rawValue, bool isUsuallyQuoted)
        {
            target.IsValueUsualQuoteTarget = isUsuallyQuoted;

            // Only a document's key and value pair holds its value in DocumentKVPValue. An unset builder that is not one is the
            //  value itself: a lone scalar at the root, or what a [JsonPropertyAsSelf] type writes in its place as an array's item
            //  or a pair's value. Put in DocumentKVPValue, it would hang off a builder that never builds one, and be lost.
            if (target.IsValue || (target.IsUnset && (target.Parent == null || !target.IsDocumentKVP)))
            {
                target.Value = rawValue;
            }
            else
            {
                target.DocumentKVPValue = new JsonBuilder(target);
                target.DocumentKVPValue.IsValueUsualQuoteTarget = target.IsValueUsualQuoteTarget;
                target.DocumentKVPValue.Value = rawValue;
            }
        }

        // ===============================[ Type Id Helpers ]===========================
        public static bool TryGetTypeIdForType (eTypeIdInfo typeWriteSettings, Type type, out string foundTypeId)
        {
            if (type == null)
            {
                foundTypeId = null;
                return false;
            }

            // .NET's own private type name is nothing to put in a file another machine or version reads
            if (IsPrivateIPAddressType(type))
            {
                type = typeof(IPAddress);
            }

            if (typeWriteSettings != eTypeIdInfo.None)
            {
                if (typeWriteSettings.HasFlag(eTypeIdInfo.TypeIdAttributed))
                {
                    string typeId = TypeIdRegistrar.GetTypeIdFor(type);
                    if (typeId != null)
                    {
                        foundTypeId = typeId;
                        return true;
                    }
                }
                if (typeWriteSettings.HasFlag(eTypeIdInfo.SystemTypeName))
                {
                    foundTypeId = type.Name;
                    return true;
                }
                else if (typeWriteSettings.HasFlag(eTypeIdInfo.FullyQualifiedSystemType))
                {
                    foundTypeId = type.AssemblyQualifiedName;
                    return true;
                }
            }

            foundTypeId = null;
            return false;
        }

        /// <summary>
        /// Finds the type json names for a place declared as <paramref name="placeType"/>. Every name a read takes from json comes
        /// through here, so that <see cref="JsonInterpreterSettings.BuildOnlyKnownTypes"/> decides about all of them.
        /// </summary>
        internal static bool TryGetTypeNamedFor (Type placeType, string typeId, JsonInterpreterSettings settings, out Type namedType)
        {
            if (settings.BuildOnlyKnownTypes)
            {
                namedType = KnownTypeResolver.ResolveFor(typeId, placeType);
                return namedType != null;
            }

            return TryGetTypeForTypeId(typeId, out namedType);
        }

        /// <summary>
        /// Reports a type <see cref="JsonInterpreterSettings.BuildOnlyKnownTypes"/> refuses. A read with no <see cref="Json"/> to
        /// report to doesn't throw over one, the same as for a name that leads to no type: json from a newer version may name a
        /// type this one doesn't have, and that costs only the value it is for.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ReportRefusedType (string typeId, Type placeType, Json owner)
        {
            if (owner == null)
            {
                return;
            }

            string why = KnownTypeResolver.ResolveFor(typeId, typeof(object)) == null
                ? $"is not a known type, and only those are built ({nameof(JsonInterpreterSettings.BuildOnlyKnownTypes)})"
                : $"does not fit a {placeType.Name}";
            owner.AddError($"The json names the type '{typeId}', which {why}. The value is left at its default");
        }

        // The Type.GetType(string) call is inherently dynamic and the trimmer cannot statically
        // verify the target. Consumers that rely on this fallback (rather than registering with
        // TypeIdRegistrar up front) need to ensure their target types are kept by the trimmer
        // via DynamicDependency or DynamicallyAccessedMembers - a runtime concern, not solvable
        // here.
        [UnconditionalSuppressMessage("Trimming", "IL2057",
            Justification = "Fallback for type ids not registered with TypeIdRegistrar - consumers using this path must keep target types alive themselves.")]
        [UnconditionalSuppressMessage("Trimming", "IL2026",
            Justification = "Fallback for type ids not registered with TypeIdRegistrar - consumers using this path must keep target types alive themselves.")]
        public static bool TryGetTypeForTypeId (string typeIndicator, out Type foundType)
        {
            if (typeIndicator == null)
            {
                foundType = null;
                return false;
            }

            if (TypeIdRegistrar.TryGetType(typeIndicator, out foundType))
            {
                return true;
            }

            foundType = Type.GetType(typeIndicator);
            if (foundType != null)
            {
                return true;
            }

            // The id may be an assembly-qualified name whose assembly cannot bind, but whose type was
            //  registered by full name - the source generator auto-registers an opted-in assembly's
            //  enums that way (a hard typeof reference, so trim / ReadyToRun safe). Retry the registrar
            //  with the assembly identity stripped off. No enum gate here: this only resolves what was
            //  explicitly registered, never an arbitrary name.
            string typeFullName = FallbackTypeResolver.ExtractTypeFullName(typeIndicator);
            if (typeFullName != typeIndicator && TypeIdRegistrar.TryGetType(typeFullName, out Type fullNameMatch))
            {
                foundType = fullNameMatch;
                return true;
            }

            // Last resort: still unbound. Try a name-only match across the assemblies the registrar was
            //  asked to track. Deliberately scoped to enums: auto-resolving an arbitrary class by name
            //  from wire input is a deserialization gadget risk, whereas an enum carries no payload. A
            //  class/struct that must round-trip has to be registered or carry a [TypeId].
            Type nameMatched = FallbackTypeResolver.ResolveByName(typeIndicator, TypeIdRegistrar.TrackedAssemblies);
            if (nameMatched != null && nameMatched.IsEnum)
            {
                foundType = nameMatched;
                return true;
            }

            foundType = null;
            return false;
        }

        // ===============================[ Reflection Cache ]===========================
        /// <summary>
        /// Drops the cached member lists for <paramref name="type"/> and every type derived from
        /// it. A cached list bakes in the <see cref="TypeMetadataExtensionRegistrar"/> hide and order
        /// state from when it was built, and a derived type's list carries its bases' members, so a
        /// registration on a base has to reach the derived types too. Called by the registrar.
        /// </summary>
        internal static void InvalidateMemberCachesFor (Type type)
        {
            RemoveTypeAndDerived(g_memberCache, type);
            RemoveTypeAndDerived(g_memberSetCache, type);
        }

        /// <summary>
        /// Drops every cached member list. Called by the registrar when a change can affect any
        /// type (clearing all registrations, or changing the default member ordering).
        /// </summary>
        internal static void ClearMemberCaches ()
        {
            g_memberCache.Clear();
            g_memberSetCache.Clear();
        }

        /// <summary>
        /// The public properties and fields AJson reads and writes for <paramref name="type"/>, in member order: every public
        /// instance property but an indexer, and every public instance field but one a property stands in front of, leaving
        /// out anything hidden through <see cref="TypeMetadataExtensionRegistrar"/> or marked [JsonIgnore]. The constructor
        /// route matches its parameters against this list, and what that finds decides which of the fields left out here are
        /// saved after all (see <see cref="MemberSet.All"/>).
        /// </summary>
        internal static DataMember[] GetDataMembers (Type type)
        {
            return g_memberCache.GetOrAdd(type, static t => ComputeDataMembers(t, constructorKeys: null));
        }

        private static MemberSet GetMemberSet (Type type)
        {
            return g_memberSetCache.GetOrAdd(type, static t => new MemberSet(t));
        }

        private static void RemoveTypeAndDerived<TValue> (ConcurrentDictionary<Type, TValue> cache, Type type)
        {
            foreach (Type cachedType in cache.Keys)
            {
                if (type.IsAssignableFrom(cachedType))
                {
                    cache.TryRemove(cachedType, out _);
                }
            }
        }

        /// <param name="targetType">The type whose members to find</param>
        /// <param name="constructorKeys">
        /// The json keys the type's constructor route takes, to include each field behind a property that doesn't come back by
        /// itself, or null to leave every field behind a property out
        /// </param>
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kNestedTypeJustification)]
        private static DataMember[] ComputeDataMembers (Type targetType, IReadOnlySet<string> constructorKeys)
        {
            MemberInfo[] orderedMembers = TypeMetadataExtensionRegistrar.GetOrderedPropertiesAndFields(targetType).ToArray();
            PropertyInfo[] properties = orderedMembers
                .OfType<PropertyInfo>()
                .Where(prop => prop.GetIndexParameters().Length == 0)
                .ToArray();

            List<DataMember> output = new List<DataMember>(orderedMembers.Length);
            foreach (MemberInfo member in orderedMembers)
            {
                if (IsLeftOutByRequest(member))
                {
                    continue;
                }

                if (member is PropertyInfo property)
                {
                    // An indexer is a property with parameters, and has no value to read or write without an index. Reading
                    //  one with no index throws, which is what writing any type with an indexer used to do, the
                    //  System.Numerics vectors included.
                    if (property.GetIndexParameters().Length == 0)
                    {
                        output.Add(new DataMember(property));
                    }
                }
                else if (member is FieldInfo field)
                {
                    // A public field with a property of the same name in front of it, ignoring a leading underscore and case, is
                    //  that property's storage. The property stands for the value, so the field is not written a second time.
                    //  The WinUI3 Rect, Point and Size keep their values that way (public float _x behind public double X). A
                    //  field that matches no property is data in its own right, like the X, Y, Z and W of the System.Numerics
                    //  vectors.
                    string name = field.Name.TrimStart('_');
                    PropertyInfo[] inFront = Array.FindAll(properties, p => String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (inFront.Length == 0)
                    {
                        output.Add(new DataMember(field));
                        continue;
                    }

                    // The property stands for the value only if reading it back puts the value back. One nothing can set (public
                    //  float Speed => _speed) is left out as worked out from something else, and what it is worked out from is
                    //  the field, so the field is what gets saved, unless the field can't be read back either.
                    DataMember behind = new DataMember(field, isBehindAProperty: true);
                    if (constructorKeys != null
                        && (behind.CanSet || behind.IsGetOnlyCollection)
                        && !inFront.Any(p => IsLeftOutByRequest(p) || _ComesBackByItself(new DataMember(p))))
                    {
                        output.Add(behind);
                    }
                }
            }

            return output.ToArray();

            bool _ComesBackByItself (DataMember _property)
            {
                return _property.CanGet
                    && (_property.CanSet || _property.IsGetOnlyCollection || constructorKeys.Contains(_property.JsonKey));
            }
        }

        private static bool IsLeftOutByRequest (MemberInfo member)
        {
            return TypeMetadataExtensionRegistrar.IsHidden(member)
                || member.GetCustomAttribute<JsonIgnoreAttribute>(inherit: true) != null;
        }

        /// <summary>
        /// Logs a type written with nothing because AJson can see none of its state, once per type: it has no public property or
        /// field at all, yet keeps non-public fields. A type whose public members were all ignored or hidden is not logged,
        /// since leaving them out was asked for.
        /// </summary>
        private static void LogIfStateIsHidden (Type type)
        {
            if (g_typesLoggedAsWrittenEmpty.ContainsKey(type) || !HasOnlyHiddenState(type))
            {
                return;
            }

            if (g_typesLoggedAsWrittenEmpty.TryAdd(type, 0))
            {
                Logger.LogError($"AJson: '{type.FullName}' is written with nothing, since it keeps all its state in non-public fields, which AJson does not read. Whatever holds one reads it back at its default. Register a JsonValueConverter for it, or give it public properties.");
            }
        }

        [UnconditionalSuppressMessage("Trimming", "IL2070",
            Justification = "Reflection-path diagnostic only; a member trimmed away is one the reflection path could not have written either.")]
        [UnconditionalSuppressMessage("Trimming", "IL2075",
            Justification = "Reflection-path diagnostic only; a member trimmed away is one the reflection path could not have written either.")]
        private static bool HasOnlyHiddenState (Type type)
        {
            if (type.GetFields(BindingFlags.Public | BindingFlags.Instance).Length > 0
                || type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Length > 0)
            {
                return false;
            }

            for (Type tier = type; tier != null && tier != typeof(object); tier = tier.BaseType)
            {
                if (tier.GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static DataMember FindMemberForKey (DataMember[] members, string key)
        {
            for (int i = 0; i < members.Length; ++i)
            {
                if (members[i].JsonKey == key)
                {
                    return members[i];
                }
            }
            return null;
        }

        // ===============================[ Subclasses/structs ]===========================
        /// <summary>
        /// A public property or field that AJson reads and writes, so the walk treats both the same way
        /// </summary>
        internal sealed class DataMember
        {
            private readonly PropertyInfo m_property;
            private readonly FieldInfo m_field;

            public DataMember (PropertyInfo property)
            {
                m_property = property;
                this.Info = property;
                this.Type = property.PropertyType;
                this.CanGet = property.GetGetMethod() != null;
                this.CanSet = property.GetSetMethod() != null;
                this.IsGetOnlyCollection = this.CanGet && !this.CanSet && IsCollectionWithAdd(this.Type);
                this.JsonKey = KeyFor(property);
                this.ReadIncludeAttribute(property);
            }

            public DataMember (FieldInfo field, bool isBehindAProperty = false)
            {
                m_field = field;
                this.IsBehindAProperty = isBehindAProperty;
                this.Info = field;
                this.Type = field.FieldType;
                this.CanGet = true;

                // A readonly field can only be set by its own type's constructor, so it counts as get-only
                this.CanSet = !field.IsInitOnly;
                this.IsGetOnlyCollection = !this.CanSet && IsCollectionWithAdd(this.Type);
                this.JsonKey = KeyFor(field);
                this.ReadIncludeAttribute(field);
            }

            /// <summary>
            /// The property or field itself, for its attributes
            /// </summary>
            public MemberInfo Info { get; }

            public Type Type { get; }

            /// <summary>
            /// True for a field with a property of the same name in front of it, saved because the property doesn't come back by
            /// itself
            /// </summary>
            public bool IsBehindAProperty { get; }

            /// <summary>
            /// The key it is written and read under: its name, or its <see cref="JsonPropertyAliasAttribute"/>
            /// </summary>
            public string JsonKey { get; }

            /// <summary>
            /// True for a field, or a property with a public getter
            /// </summary>
            public bool CanGet { get; }

            /// <summary>
            /// True for a field that is not readonly, or a property with a public setter (init-only included)
            /// </summary>
            public bool CanSet { get; }

            /// <summary>
            /// True for a get-only property or readonly field whose type is a collection with Add (a list, a dictionary, a
            /// HashSet, but not an array), which the reader fills where it is
            /// </summary>
            public bool IsGetOnlyCollection { get; }

            /// <summary>
            /// True when it carries [JsonIncludeReadOnlyInWrite], so it is written even when it is get-only
            /// </summary>
            public bool IsIncludedInWrite { get; private set; }

            /// <summary>
            /// The members of its value its [JsonIncludeReadOnlyInWrite] names, or null when it names none
            /// </summary>
            public ReadOnlyWriteIncludes ReadOnlyIncludes { get; private set; }

            public object GetValue (object source) => m_property != null ? m_property.GetValue(source) : m_field.GetValue(source);

            public void SetValue (object target, object value)
            {
                if (m_property != null)
                {
                    m_property.SetValue(target, value);
                }
                else
                {
                    m_field.SetValue(target, value);
                }
            }

            /// <summary>
            /// Whether this is <paramref name="other"/> declared again, with new, by a more derived class, and under the same key
            /// </summary>
            public bool IsDeclaredAgainFrom (DataMember other)
            {
                return this.Info.Name == other.Info.Name
                    && this.JsonKey == other.JsonKey
                    && this.Info.DeclaringType.IsSubclassOf(other.Info.DeclaringType);
            }

            private void ReadIncludeAttribute (MemberInfo member)
            {
                JsonIncludeReadOnlyInWriteAttribute include = member.GetCustomAttribute<JsonIncludeReadOnlyInWriteAttribute>(inherit: true);
                this.IsIncludedInWrite = include != null;
                this.ReadOnlyIncludes = ReadOnlyWriteIncludes.Parse(include?.MemberNames, include?.AllowedProperties == eAllowedProperties.DerivedTypes);
            }

            private static string KeyFor (MemberInfo member)
            {
                JsonPropertyAliasAttribute alias = member.GetCustomAttribute<JsonPropertyAliasAttribute>(inherit: true);
                return alias?.PropertyName ?? member.Name;
            }

            [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kInterfaceCheckJustification)]
            private static bool IsCollectionWithAdd (Type type) => !type.IsArray && type.FindBaseTypeOrInterface(typeof(ICollection<>)) != null;
        }

        /// <summary>
        /// A property or field that a derived class declares again, with new, under the same json key
        /// </summary>
        private sealed class MemberDeclaredAgain
        {
            public MemberDeclaredAgain (DataMember kept, DataMember[] inMemberOrder)
            {
                this.Kept = kept;
                this.InMemberOrder = inMemberOrder;
            }

            /// <summary>
            /// The most derived one, which is the one that is saved
            /// </summary>
            public DataMember Kept { get; }

            /// <summary>
            /// Each declaration of it with a getter, <see cref="Kept"/> included, in the order their values used to be written
            /// </summary>
            public DataMember[] InMemberOrder { get; }
        }

        /// <summary>
        /// A document's values, with each one that a base's declaration of a member wrote matched to that declaration
        /// </summary>
        private sealed class ValuesByDeclaration
        {
            private readonly JsonDocument m_source;
            private readonly Dictionary<JsonValue, DataMember> m_baseMembers = new Dictionary<JsonValue, DataMember>(ReferenceEqualityComparer.Instance);

            public ValuesByDeclaration (JsonDocument source)
            {
                m_source = source;
            }

            /// <summary>
            /// The document's entries in the order to read them, without any that are for nobody. The bases' go first, since a
            /// property declared again is often a view of the base's, and setting the base's last would replace what it was given.
            /// </summary>
            public IEnumerable<KeyValuePair<string, JsonValue>> Entries
            {
                get
                {
                    return m_source.Where(e => this.BaseMemberFor(e.Value) != null)
                        .Concat(m_source.Where(e => !m_baseMembers.ContainsKey(e.Value)));
                }
            }

            /// <summary>
            /// The base's member <paramref name="value"/> goes to, or null when it goes to the one its key names
            /// </summary>
            public DataMember BaseMemberFor (JsonValue value) => m_baseMembers.TryGetValue(value, out DataMember member) ? member : null;

            /// <param name="value">The value</param>
            /// <param name="member">The base's member it goes to, or null when it is for nobody</param>
            public void Give (JsonValue value, DataMember member) => m_baseMembers[value] = member;
        }

        /// <summary>
        /// One type's members, split the ways reading and writing use them
        /// </summary>
        private sealed class MemberSet
        {
            public MemberSet (Type type)
            {
                // A get-only member is written by default only when the reader can get it back. A collection it fills where it
                //  is. A value the type's constructor route takes as an argument. And anything at all on a type with nothing the
                //  reader can set or fill: only a constructor can rebuild one of those, and a constructor registered with
                //  JsonInterpreterSettings can read any key it likes (AJson's own KeyValuePair constructor reads Key and Value,
                //  which are get-only, and an anonymous type is all get-only). Anything else get-only is worked out from other
                //  members, the way a Rect's Right is from X and Width, so writing it only adds text the reader ignores, unless
                //  [JsonIncludeReadOnlyInWrite] asks for it, for something other than AJson's reader to see.
                //
                // What this cannot see: a constructor registered for a type that also has settable members, which reads a
                //  get-only member's key itself. That type needs UseReadonlyObjectProperties on.
                //
                // A field saved because the property in front of it doesn't come back isn't counted among what the reader sets.
                //  A registered constructor may be reading that property's key, so the property is still written beside it.
                IReadOnlySet<string> constructorKeys = AJsonConstructorRoute.GetConsumedJsonKeys(type);
                DataMember[] members = ComputeDataMembers(type, constructorKeys);
                bool readerSetsAnything = members.Any(m => !m.IsBehindAProperty && (m.CanSet || m.IsGetOnlyCollection));

                this.All = members;
                this.ReadInto = members.Where(m => m.CanSet || m.IsGetOnlyCollection).ToArray();
                this.WithGetter = members.Where(m => m.CanGet).ToArray();
                this.WrittenByDefault = members
                    .Where(m => m.CanGet
                        && (m.CanSet
                            || m.IsGetOnlyCollection
                            || m.IsIncludedInWrite
                            || !readerSetsAnything
                            || constructorKeys.Contains(m.JsonKey)))
                    .ToArray();

                // A property a derived class declares again as another type is a member of its own to reflection, and so is any
                //  field declared again. Both have the one key, and json holds one value for a key, so the most derived one is
                //  saved, the one the type itself shows. A base's stays when the derived one is ignored, has an alias of its
                //  own, or doesn't come back.
                DataMember[] kept = members.Where(m => _IsSaved(m) && !members.Any(other => _IsSaved(other) && other.IsDeclaredAgainFrom(m))).ToArray();
                this.DeclaredAgain = kept
                    .Select(k => new MemberDeclaredAgain(k, members.Where(m => m == k || (m.CanGet && k.IsDeclaredAgainFrom(m))).ToArray()))
                    .Where(d => d.InMemberOrder.Length > 1)
                    .ToArray();
                this.ReadInto = _WithoutReplacedBases(this.ReadInto);
                this.WithGetter = _WithoutReplacedBases(this.WithGetter);
                this.WrittenByDefault = _WithoutReplacedBases(this.WrittenByDefault);

                DataMember[] _WithoutReplacedBases (DataMember[] _members) => _members.Where(m => !kept.Any(k => k.IsDeclaredAgainFrom(m))).ToArray();

                bool _IsSaved (DataMember _member)
                {
                    return _member.CanGet
                        && (_member.CanSet || _member.IsGetOnlyCollection || !readerSetsAnything || constructorKeys.Contains(_member.JsonKey));
                }
            }

            /// <summary>
            /// Every member, in member order: what <see cref="GetDataMembers"/> gives, and each field behind a property that
            /// doesn't come back by itself
            /// </summary>
            public DataMember[] All { get; }

            /// <summary>
            /// The members a document's keys are read into: everything settable, and the get-only collections, which are
            /// filled where they are
            /// </summary>
            public DataMember[] ReadInto { get; }

            /// <summary>
            /// What is written with <see cref="JsonBuilderSettings.UseReadonlyObjectProperties"/> on: every member with a getter
            /// </summary>
            public DataMember[] WithGetter { get; }

            /// <summary>
            /// What is written with <see cref="JsonBuilderSettings.UseReadonlyObjectProperties"/> off: what the reader can get back
            /// </summary>
            public DataMember[] WrittenByDefault { get; }

            /// <summary>
            /// The members a derived class declares again under the same key. What is read into and written holds only the most
            /// derived one of each.
            /// </summary>
            public MemberDeclaredAgain[] DeclaredAgain { get; }
        }
    }
}
