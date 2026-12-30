namespace AJut.Text.AJson.SourceGenerators
{
    using Microsoft.CodeAnalysis;

    /// <summary>
    /// The full set of diagnostics the AJson source generator reports, numbered from AJSON001. The generated serializers are
    /// static helper classes of their own rather than partial members of the opted-in type, so a type never has to be partial.
    /// </summary>
    internal static class Diagnostics
    {
        private const string kCategory = "AJson";

        public static readonly DiagnosticDescriptor MissingParameterlessConstructor = new DiagnosticDescriptor(
            id: "AJSON001",
            title: "AJson optimized type has no usable constructor",
            messageFormat: "Type '{0}' is opted into AJson optimization but has no usable constructor: {1}",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor UnsupportedPropertyType = new DiagnosticDescriptor(
            id: "AJSON002",
            title: "AJson optimized type has property of unsupported type",
            messageFormat: "AJson can't tell which type to build for '{0}.{1}' from '{2}' - put [JsonRuntimeTypeEval] on it to save each value's type too, or [JsonIgnore] to leave it out",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor OmitIfDefaultTypeMismatch = new DiagnosticDescriptor(
            id: "AJSON003",
            title: "JsonOmitIfDefault explicit value type mismatch",
            messageFormat: "Property '{0}.{1}' has [JsonOmitIfDefault] with explicit value of type '{2}' but the property's type is '{3}'",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        // AJSON004 was an init-only property the generated reader could not set. It never shipped, and the reader now sets every
        //  init-only property, so the id is left unused rather than given a new meaning.

        public static readonly DiagnosticDescriptor MultipleAJsonConstructors = new DiagnosticDescriptor(
            id: "AJSON005",
            title: "AJson optimized type marks more than one constructor with [AJsonConstructor]",
            messageFormat: "Type '{0}' has {1} constructors marked [AJsonConstructor] - mark exactly one",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor UnmatchedConstructorParameter = new DiagnosticDescriptor(
            id: "AJSON006",
            title: "Constructor parameter matches no property",
            messageFormat: "Parameter '{1}' of the constructor AJson builds '{0}' with matches no property by name, so json never sets it and it always gets its declared default, or the type's default when it has none",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor ConstructorDefaultDiffersFromOmitDefault = new DiagnosticDescriptor(
            id: "AJSON007",
            title: "Constructor parameter default differs from the property's JsonOmitIfDefault value",
            messageFormat: "Parameter '{1}' of the constructor AJson builds '{0}' with defaults to {2}, but property '{3}' is [JsonOmitIfDefault{4}] - the writer leaves it out at {5}, so a missing key passes {5}",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// A generated serializer is an internal class of its own, so it can't name a private, protected, or private protected
        /// type, or anything nested inside one. Such a type gets no serializer and stays on the reflection path, rather than
        /// getting generated code that fails the build with CS0122.
        /// </summary>
        public static readonly DiagnosticDescriptor UnreachableType = new DiagnosticDescriptor(
            id: "AJSON008",
            title: "AJson optimized type can't be reached by generated code",
            messageFormat: "Type '{0}' is opted into AJson optimization but is {1}, which generated code can't reach, so it is read and written by reflection - make it internal or public to have it generated",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// A warning rather than an error: the names are looked up on the runtime type of each value when it is written, so a name
        /// on a subtype still works, and a type from a newer version of a package that dropped a member shouldn't break a build.
        /// eAllowedProperties.DerivedTypes says a name is only on a subtype, which quiets this for names missing from the declared
        /// type.
        /// </summary>
        public static readonly DiagnosticDescriptor UnmatchedReadOnlyInclude = new DiagnosticDescriptor(
            id: "AJSON009",
            title: "JsonIncludeReadOnlyInWrite names a member that isn't there",
            messageFormat: "[JsonIncludeReadOnlyInWrite] on '{0}.{1}' names '{2}', but {3}",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// A closed use of a generic type is found by looking through the code, so it may be one nobody ever saves. It gets a
        /// warning rather than the error its problem would be on a type opted in by name, and stays on the reflection path.
        /// </summary>
        public static readonly DiagnosticDescriptor ClosedGenericNotGenerated = new DiagnosticDescriptor(
            id: "AJSON010",
            title: "AJson can't generate a serializer for a use of an optimized generic type",
            messageFormat: "AJson generated no serializer for '{0}', so it is read and written by reflection - fix this, or ignore it if '{0}' is never saved: {1}",
            category: kCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);
    }
}
