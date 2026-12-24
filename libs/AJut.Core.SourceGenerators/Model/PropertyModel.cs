namespace AJut.Text.AJson.SourceGenerators.Model
{
    /// <summary>
    /// Per-member analysis result, for a public property or a public field. Frozen record - the
    /// emitter consumes these without going back to the symbol model. Generated code reads and
    /// assigns a field with the same syntax as a property, so the two share one model: a field
    /// always has a getter, has a setter unless it is readonly, and is never init-only.
    /// </summary>
    internal sealed record PropertyModel
    {
        /// <summary>
        /// CLR property or field name (from the source).
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Fully qualified name of the base class that declares the member, when a more derived one has another member of its name in front of it. The instance has to be cast to it to reach this one. Empty when the name alone reaches it.
        /// </summary>
        public string ReachedThroughTypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// True when the more derived member in front of it is one of the type's members too, so anything that finds a member by its name (a constructor parameter, say) means that one.
        /// </summary>
        public bool IsBehindAnotherMember { get; init; }

        /// <summary>
        /// True when a more derived member of the same name and json key is saved in its place. It is never written or read, and is kept in the model only because the reader could have set it, which counts toward which get-only members are written.
        /// </summary>
        public bool IsReplacedByOneDeclaredAgain { get; init; }

        /// <summary>
        /// JSON key the property serializes / deserializes under. Equals Name unless [JsonPropertyAlias] is present.
        /// </summary>
        public string JsonKey { get; init; } = string.Empty;

        /// <summary>
        /// Fully qualified type name including namespace, suitable for emission ("global::Foo.Bar.Baz").
        /// </summary>
        public string TypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// Underlying type name without nullable wrapper, for the StringParser conversion call. Equal to TypeFullName for non-Nullable&lt;T&gt; types.
        /// </summary>
        public string UnderlyingTypeFullName { get; init; } = string.Empty;

        public ePropertyKind Kind { get; init; }

        /// <summary>
        /// True if the declared property type is `Nullable&lt;T&gt;`. Generated read code unwraps via the nullable ctor.
        /// </summary>
        public bool IsNullable { get; init; }

        /// <summary>
        /// True if the property type is a value type (after Nullable unwrap). Drives whether the writer needs a null check before access.
        /// </summary>
        public bool IsValueType { get; init; }

        /// <summary>
        /// True if the property has an accessible setter. Read code skips properties without one (matches reflection path).
        /// </summary>
        public bool HasSetter { get; init; }

        /// <summary>
        /// True if the generated reader cannot assign the property once the instance exists, and calls its setter through an UnsafeAccessor instead: the setter is init-only, or it is the one a [JsonPropertyAsSelf] type is read through and only a derived class can call it.
        /// </summary>
        public bool IsSetThroughAccessor { get; init; }

        /// <summary>
        /// True for a property set through an accessor that an object initializer in generated code can set all the same: init-only, with a setter it can reach.
        /// </summary>
        public bool CanBeSetInInitializer { get; init; }

        /// <summary>
        /// Fully qualified name of the type that declares the setter. For a property inherited from a base class that is the base, which is what an UnsafeAccessor for the setter has to target.
        /// </summary>
        public string DeclaringTypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// Metadata name of the setter ("set_Name"), which an UnsafeAccessor looks the setter up by. Empty when there is no setter.
        /// </summary>
        public string SetterName { get; init; } = string.Empty;

        /// <summary>
        /// How to declare the UnsafeAccessor for a setter whose declaring type is generic. Null when it isn't, or when the
        /// property isn't set through one.
        /// </summary>
        public GenericDeclarerModel GenericSetter { get; init; }

        /// <summary>
        /// True if the property has an accessible getter. Write code skips properties without one.
        /// </summary>
        public bool HasGetter { get; init; }

        /// <summary>
        /// True for a get-only property or readonly field whose type is a collection with Add (any ICollection&lt;T&gt; but an
        /// array). The reader fills the collection already there, through AJsonGenerationSupport.FillGetOnlyCollection.
        /// </summary>
        public bool IsGetOnlyCollection { get; init; }

        /// <summary>
        /// `true` for typical quoted-on-write types (string, char, enum, GUID, DateTime). False for numerics / bool. Drives the AddProperty isUsuallyQuoted flag.
        /// </summary>
        public bool IsUsuallyQuoted { get; init; }

        /// <summary>
        /// True when [JsonOmitIfDefault] is present. Combined with the other Omit* fields to drive the comparison branch.
        /// </summary>
        public bool HasOmitIfDefault { get; init; }

        /// <summary>
        /// True when [JsonOmitIfDefault(value)] passed an explicit value. The literal text used in the comparison expression.
        /// </summary>
        public bool HasExplicitOmitDefault { get; init; }

        /// <summary>
        /// Literal C# expression for the explicit-default comparison (e.g. "eFoo.Center", "42", "\"none\""). Empty unless HasExplicitOmitDefault is true.
        /// </summary>
        public string ExplicitOmitDefaultLiteral { get; init; } = string.Empty;

        /// <summary>
        /// Element type's full name for collection/dictionary kinds. Empty otherwise.
        /// </summary>
        public string ElementTypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// Dictionary key type name. Empty for non-dictionary kinds.
        /// </summary>
        public string DictionaryKeyTypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// Dictionary value type name. Empty for non-dictionary kinds.
        /// </summary>
        public string DictionaryValueTypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// For a dictionary, the type the generated reader builds and fills in typed code: the member's own type when it has a
        /// public parameterless constructor, or Dictionary for a member typed as IDictionary or IReadOnlyDictionary. Empty when
        /// the reader can't build it, and reads it the general way.
        /// </summary>
        public string DictionaryTypeToBuildFullName { get; init; } = string.Empty;

        /// <summary>
        /// For [JsonRuntimeTypeEval] - the eTypeIdInfo flag literal to emit ("AJut.Text.AJson.eTypeIdInfo.Any" by default).
        /// </summary>
        public string RuntimeTypeEvalFlagLiteral { get; init; } = string.Empty;

        /// <summary>
        /// True for a field with a property of the same name in front of it, saved because the property doesn't come back by itself
        /// </summary>
        public bool IsBehindAProperty { get; init; }

        /// <summary>
        /// True when the member carries [JsonIncludeReadOnlyInWrite], so it is written even when it is get-only
        /// </summary>
        public bool HasIncludeReadOnlyInWrite { get; init; }

        /// <summary>
        /// The members of the member's value its [JsonIncludeReadOnlyInWrite] names, as written in the attribute. Empty when it
        /// names none.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<string> ReadOnlyIncludeNames { get; init; } = System.Array.Empty<string>();

        /// <summary>
        /// True when the member's [JsonIncludeReadOnlyInWrite] passed eAllowedProperties.DerivedTypes, so a value without one of
        /// its names is expected and the writer doesn't log it
        /// </summary>
        public bool ReadOnlyIncludesAllowDerivedTypes { get; init; }
    }
}
