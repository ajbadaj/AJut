namespace AJut.Text.AJson.SourceGenerators.Model
{
    using System.Collections.Generic;

    /// <summary>
    /// What an UnsafeAccessor for a member of a generic type, or of a type nested in one, needs to be declared and called. The
    /// accessor goes in a generic class that repeats the declaring type's own type parameters. They are named T0, T1 and so on,
    /// outermost type first, since a nested type may reuse a name from the type around it.
    /// </summary>
    internal sealed record GenericDeclarerModel
    {
        /// <summary>
        /// The type parameters of the class the accessor goes in ("T0, T1")
        /// </summary>
        public string TypeParameters { get; init; } = string.Empty;

        /// <summary>
        /// What the declaring type is made with here ("int, string"), which the call names
        /// </summary>
        public string TypeArguments { get; init; } = string.Empty;

        /// <summary>
        /// The constraints on the type parameters, each with a space before it (" where T0 : struct"). Empty when there are none.
        /// </summary>
        public string Constraints { get; init; } = string.Empty;

        /// <summary>
        /// The declaring type, in terms of the type parameters ("global::Foo.Box&lt;T0&gt;")
        /// </summary>
        public string TypeFullName { get; init; } = string.Empty;

        /// <summary>
        /// The type of each value the member takes, as the declaring type declares it, in terms of the type parameters: the
        /// property's type for a setter ("T0"), and each parameter's for a constructor
        /// </summary>
        public IReadOnlyList<string> ValueTypeFullNames { get; init; } = System.Array.Empty<string>();
    }
}
