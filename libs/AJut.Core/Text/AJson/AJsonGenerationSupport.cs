namespace AJut.Text.AJson
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Public helper surface that the AJson source generator emits calls into. Lives here rather
    /// than as private helpers inside JsonHelper because the generated code is in the consumer's
    /// assembly - it cannot reach internals.
    /// </summary>
    /// <remarks>
    /// Hand-written code can use these helpers too, but they exist primarily to keep the emitted
    /// output compact and to centralize the document-startup ceremony / runtime-type-eval wrapper
    /// shape so future tweaks land in one place.
    /// </remarks>
    public static class AJsonGenerationSupport
    {
        /// <summary>
        /// What the reflection path needs kept of a type it reads: the same as JsonHelper.BuildObjectForJson asks for
        /// </summary>
        private const DynamicallyAccessedMemberTypes kReadRequirements
            = DynamicallyAccessedMemberTypes.PublicProperties
            | DynamicallyAccessedMemberTypes.PublicFields
            | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

        // The parsed names for each generated member's [JsonIncludeReadOnlyInWrite], by the static array the generated serializer
        //  passes, which lives as long as its assembly does. Each array always comes with the same eAllowedProperties, since both
        //  are from the one attribute.
        private static readonly ConditionalWeakTable<string[], ReadOnlyWriteIncludes> g_readOnlyIncludes = new ConditionalWeakTable<string[], ReadOnlyWriteIncludes>();

        /// <summary>
        /// Generated writers call this first. Promotes the builder to a document if needed and
        /// writes the type-id header per the active builder settings. Returns the document
        /// builder the writer should append properties to.
        /// </summary>
        public static JsonBuilder StartGeneratedDocument (JsonBuilder target, Type runtimeType)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            JsonBuilder doc = target.IsArrayItem ? target : target.StartDocument();

            if (JsonHelper.TryGetTypeIdForType(doc.BuilderSettings.TypeIdToWrite, runtimeType, out string typeId))
            {
                doc.AddProperty(JsonDocument.kTypeIndicator, typeId);
            }

            return doc;
        }

        /// <summary>
        /// Generated writers call this for a member whose [JsonIncludeReadOnlyInWrite] names members of its value, on the builder
        /// the value is written into, before writing it. The named members are then written on top of the value's defaults, the
        /// same as on the reflection path.
        /// </summary>
        /// <param name="target">The builder the member's value is written into</param>
        /// <param name="memberNames">The attribute's names, as a static array of the generated serializer, so they're parsed once</param>
        /// <param name="allowedProperties">
        /// The attribute's <see cref="eAllowedProperties"/>: with <see cref="eAllowedProperties.DerivedTypes"/>, a value without one
        /// of the names is expected, so it isn't logged
        /// </param>
        /// <returns><paramref name="target"/></returns>
        public static JsonBuilder IncludeReadOnlyInWrite (JsonBuilder target, string[] memberNames, eAllowedProperties allowedProperties)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (memberNames != null)
            {
                // Parsed outside GetValue, whose callback can't be handed the flag without a closure on every write. Two threads
                //  racing here parse the same tree, and either one is kept.
                if (!g_readOnlyIncludes.TryGetValue(memberNames, out ReadOnlyWriteIncludes includes))
                {
                    includes = ReadOnlyWriteIncludes.Parse(memberNames, allowedProperties == eAllowedProperties.DerivedTypes);
                    g_readOnlyIncludes.TryAdd(memberNames, includes);
                }

                target.ReadOnlyIncludes = includes;
            }

            return target;
        }

        /// <summary>
        /// Generated readers call this to read a property's value. Same as <see cref="JsonHelper.BuildObjectForJson{T}(JsonValue, JsonInterpreterSettings)"/>,
        /// except that errors from the read, including any nested inside it, go to <paramref name="owner"/> the way they do on the
        /// reflection path, rather than being dropped.
        /// </summary>
        public static T ReadValue<[DynamicallyAccessedMembers(kReadRequirements)] T> (JsonValue value, JsonInterpreterSettings settings, Json owner)
        {
            JsonHelper.TryReadAs(value, settings, owner, out T read);
            return read;
        }

        /// <summary>
        /// Generated readers call this to read a property's value, and set the property only when it returns true. It reads the way
        /// <see cref="ReadValue{T}"/> does. A value that can't be read (a renamed enum member, a fraction where a whole number goes)
        /// is reported to <paramref name="owner"/>, and its property is left as construction left it, the same as on the reflection
        /// path.
        /// </summary>
        /// <returns>True if the value was read, false if it could not be</returns>
        /// <exception cref="FormatException">The value can't be read, and there is no <paramref name="owner"/> to report it to</exception>
        public static bool TryReadValue<[DynamicallyAccessedMembers(kReadRequirements)] T> (JsonValue value, JsonInterpreterSettings settings, Json owner, out T read)
        {
            return JsonHelper.TryReadAs(value, settings, owner, out read);
        }

        /// <summary>
        /// Generated readers call this to read a property whose type implements IParsable of itself. A single value with no
        /// constructor registered for the type and no converter registered for it is read with the type's own TryParse, called
        /// directly, which keeps working under trimming where the reflection path's lookup of it may not. Json's null literal
        /// is the type's default. Anything else is read the way <see cref="ReadValue{T}"/> reads it.
        /// </summary>
        public static T ReadParsable<[DynamicallyAccessedMembers(kReadRequirements)] T> (JsonValue value, JsonInterpreterSettings settings, Json owner)
            where T : IParsable<T>
        {
            // Json's null literal is the type's default, the way ReadValue reads it, not text to parse
            if (value?.IsNull == true)
            {
                return default;
            }

            settings = settings ?? JsonInterpreterSettings.Default;
            bool isReadByTryParse = value != null
                && value.IsValue
                && !settings.HasCustomConstructorFor(typeof(T))
                && !JsonHelper.IsRegisteredConverterFor(typeof(T));

            if (!isReadByTryParse)
            {
                return ReadValue<T>(value, settings, owner);
            }

            if (T.TryParse(value.StringValue, CultureInfo.InvariantCulture, out T parsed))
            {
                return parsed;
            }

            owner?.AddError($"Could not read '{value.StringValue}' as a {typeof(T).Name}, the value is left at its default");
            return default;
        }

        /// <summary>
        /// Generated readers call this for a get-only collection property or readonly collection field, since there is no
        /// setting a new one: the collection already there is cleared, then filled from <paramref name="value"/>. A collection
        /// that is null or read-only, or json that is not an array, is reported to <paramref name="owner"/>, the same as on the
        /// reflection path.
        /// </summary>
        public static void FillGetOnlyCollection (object collection, string jsonKey, JsonValue value, JsonInterpreterSettings settings, Json owner)
        {
            JsonHelper.FillCollectionInPlace(collection, jsonKey, value, settings, owner);
        }

        /// <summary>
        /// Generated writers call this for a dictionary member, with the member's key and value types. It writes the same text
        /// the reflection path does, a document of the entries when the keys are each a single value and an array of Key and
        /// Value documents otherwise, but reads each pair's Key and Value in typed code, so a platform without dynamic code (an
        /// iOS build compiled ahead of time) can write it.
        /// </summary>
        public static void WriteDictionary<TKey, TValue> (IEnumerable<KeyValuePair<TKey, TValue>> dictionary, JsonBuilder target)
        {
            JsonHelper.FillOutJsonBuilderForDictionary(dictionary, target);
        }

        /// <summary>
        /// Generated readers call this for a dictionary member they can build: <typeparamref name="TDictionary"/> is the member's
        /// own type, or Dictionary for a member typed as IDictionary or IReadOnlyDictionary. It reads either shape a dictionary
        /// is written in and adds each entry in typed code, so a platform without dynamic code can read it. Anything that decides
        /// for itself how the dictionary is read (a constructor or converter registered for its type, a generated serializer,
        /// json naming a type of its own), and json that is neither a document nor an array, is read the way
        /// <see cref="ReadValue{T}"/> reads it.
        /// </summary>
        public static TDictionary ReadDictionary<
            [DynamicallyAccessedMembers(kReadRequirements)] TDictionary,
            [DynamicallyAccessedMembers(kReadRequirements)] TKey,
            [DynamicallyAccessedMembers(kReadRequirements)] TValue
        > (JsonValue value, JsonInterpreterSettings settings, Json owner)
            where TDictionary : IDictionary<TKey, TValue>, new()
        {
            return JsonHelper.ReadDictionary<TDictionary, TKey, TValue>(value, settings, owner);
        }

        /// <summary>
        /// Generated readers call this for a get-only dictionary property or readonly dictionary field: the dictionary already
        /// there is cleared, then filled from <paramref name="value"/> in typed code. A dictionary that is null or read-only, or
        /// json that is neither a document nor an array, is reported to <paramref name="owner"/>, the same as
        /// <see cref="FillGetOnlyCollection"/> reports it.
        /// </summary>
        public static void FillGetOnlyDictionary<
            [DynamicallyAccessedMembers(kReadRequirements)] TKey,
            [DynamicallyAccessedMembers(kReadRequirements)] TValue
        > (IDictionary<TKey, TValue> dictionary, string jsonKey, JsonValue value, JsonInterpreterSettings settings, Json owner)
        {
            JsonHelper.FillDictionaryInPlace(dictionary, jsonKey, value, settings, owner);
        }

        /// <summary>
        /// Generated writers call this for properties carrying [JsonRuntimeTypeEval]. Wraps the
        /// payload in a small document carrying __type + __value, matching the V1/V2 wrapper
        /// shape so polymorphic round-trip stays consistent across opt-in modes.
        /// Returns the value-side builder the writer should fill with the payload, or null
        /// if no type id could be resolved, in which case the writer writes the value plain,
        /// the way it does any other property, to match the reflection path.
        /// </summary>
        public static JsonBuilder StartRuntimeTypeEvalProperty (JsonBuilder docBuilder, string propertyKey, eTypeIdInfo typeWriteTarget, Type runtimeType)
        {
            if (docBuilder == null)
            {
                throw new ArgumentNullException(nameof(docBuilder));
            }

            if (!JsonHelper.TryGetTypeIdForType(typeWriteTarget, runtimeType, out string runtimeTypeId))
            {
                return null;
            }

            JsonBuilder wrapperDoc = docBuilder.StartProperty(propertyKey).StartDocument();
            wrapperDoc.AddProperty(JsonDocument.kTypeIndicator, runtimeTypeId);
            return wrapperDoc.StartProperty(JsonDocument.kRuntimeTypeEvalValue);
        }

        /// <summary>
        /// Generated readers call this for properties carrying [JsonRuntimeTypeEval]. Unwraps the
        /// wrapper document and constructs an instance of the runtime-resolved type. Returns the
        /// constructed object, or null if the value is not a wrapper document, its type id is
        /// missing or cannot be resolved, or its payload can't be read. Errors, any inside the payload
        /// included, go to <paramref name="owner"/>.
        /// </summary>
        /// <remarks>
        /// Readers generated by an earlier version call this. It isn't told what the property is declared as, so with
        /// <see cref="JsonInterpreterSettings.BuildOnlyKnownTypes"/> on it can refuse a type that isn't known, but not one that
        /// doesn't fit the property.
        /// </remarks>
        public static object ReadRuntimeTypeEvalProperty (JsonValue propertyValue, JsonInterpreterSettings settings, Json owner)
        {
            return ReadRuntimeTypeEvalProperty<object>(propertyValue, settings, owner);
        }

        /// <summary>
        /// Generated readers call this for properties carrying [JsonRuntimeTypeEval], with the type the value goes into. It reads
        /// the way <see cref="ReadRuntimeTypeEvalProperty(JsonValue, JsonInterpreterSettings, Json)"/> does, and with
        /// <see cref="JsonInterpreterSettings.BuildOnlyKnownTypes"/> on, also refuses a type that doesn't fit
        /// <typeparamref name="TProperty"/> before building it.
        /// </summary>
        public static object ReadRuntimeTypeEvalProperty<TProperty> (JsonValue propertyValue, JsonInterpreterSettings settings, Json owner)
        {
            settings = settings ?? JsonInterpreterSettings.Default;
            if (!(propertyValue is JsonDocument wrapper))
            {
                return null;
            }

            if (!wrapper.TryGetValue(JsonDocument.kTypeIndicator, out string runtimeTypeId))
            {
                return null;
            }

            if (!JsonHelper.TryGetTypeNamedFor(typeof(TProperty), runtimeTypeId, settings, out Type runtimeType))
            {
                if (settings.BuildOnlyKnownTypes)
                {
                    JsonHelper.ReportRefusedType(runtimeTypeId, typeof(TProperty), owner);
                    return null;
                }

                owner?.AddError($"Runtime type id '{runtimeTypeId}' could not be resolved");
                return null;
            }

            // A wrapper with no __value held an object with nothing to write: a type with no data
            //  members (text written before those kept their document), or one whose builder
            //  settings wrote no type id inside the payload. The wrapper's type id is then the whole
            //  value, so build from the wrapper itself, the same fallback the reflection reader uses.
            JsonValue payload = wrapper.ValueFor(JsonDocument.kRuntimeTypeEvalValue) ?? wrapper;
            return JsonHelper.TryBuildObjectForJson(runtimeType, payload, settings, owner, out object built) ? built : null;
        }
    }
}
