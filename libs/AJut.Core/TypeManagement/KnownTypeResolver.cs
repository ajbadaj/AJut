namespace AJut.TypeManagement
{
    using System;
    using System.Collections.Concurrent;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Numerics;
    using System.Reflection.Metadata;

    /// <summary>
    /// Finds the type a name means among types that are known already: the plain values, the types and enums the
    /// <see cref="TypeIdRegistrar"/> was given, and arrays of either. The name is only compared, never looked up the way
    /// <see cref="Type.GetType(string)"/> does it, so a name from somewhere that isn't trusted can't load an assembly or reach a
    /// type nobody offered.
    /// </summary>
    /// <remarks>
    /// Which assembly a name says its type is in is left out of the comparison, at every level of a generic type. Text saved by
    /// another version of .NET, or before a type moved, names an assembly that isn't here, and a name that matches still only
    /// leads to a type that is known.
    /// </remarks>
    internal static class KnownTypeResolver
    {
        /// <summary>
        /// The most dimensions .NET allows an array
        /// </summary>
        private const int kMaxArrayRank = 32;

        // By name without assemblies. Null for a name two different types have, since there is no telling which was meant.
        private static readonly ConcurrentDictionary<string, Type> g_typesByName = new ConcurrentDictionary<string, Type>(
            new[]
            {
                typeof(string), typeof(bool), typeof(char),
                typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong),
                typeof(float), typeof(double), typeof(decimal),
                typeof(Guid), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan),
                typeof(Vector2), typeof(Vector3), typeof(Vector4), typeof(Quaternion),
            }.ToDictionary(_type => _type.FullName)
        );

        /// <summary>
        /// Makes <paramref name="type"/> known by its full name
        /// </summary>
        internal static void Add (Type type)
        {
            if (NameWithoutAssemblies(type) is string name)
            {
                g_typesByName.AddOrUpdate(name, type, (_, _existing) => _existing == type ? type : null);
            }
        }

        /// <summary>
        /// Finds the type to build for a place declared as <paramref name="placeType"/>, when text says which
        /// </summary>
        /// <param name="typeId">A registered type id, or a type's name with or without its assembly</param>
        /// <param name="placeType">What the place is declared as. A name for that very type is always known.</param>
        /// <returns>The type, or null when the name is not a known type's, or that type can't be assigned to the place</returns>
        internal static Type ResolveFor (string typeId, Type placeType)
        {
            // A generic type registered without its type arguments is nothing that can be built
            Type found = Resolve(typeId, placeType);
            if (found == null || found.ContainsGenericParameters)
            {
                return null;
            }

            Type assignTo = Nullable.GetUnderlyingType(placeType) ?? placeType;
            return assignTo.IsAssignableFrom(found) ? found : null;
        }

        // ===========================[ Helper Methods ]===============================
        private static Type Resolve (string typeId, Type placeType)
        {
            if (TypeIdRegistrar.TryGetType(typeId, out Type registered))
            {
                return registered;
            }

            // A type can be written by its short name, which says nothing about any type but the one that is expected
            if (typeId == placeType.Name)
            {
                return placeType;
            }

            if (!TypeName.TryParse(typeId, out TypeName name))
            {
                return null;
            }

            return FindKnown(name) ?? (NameWithoutAssemblies(name) == NameWithoutAssemblies(placeType) ? placeType : null);
        }

        [UnconditionalSuppressMessage("AOT", "IL3050",
            Justification = "An array of a type the app registered or of a plain value, where the app wrote one; the same array Type.GetType would have to find.")]
        private static Type FindKnown (TypeName name)
        {
            if (NameWithoutAssemblies(name) is string fullName && g_typesByName.TryGetValue(fullName, out Type known))
            {
                return known;
            }

            if (!name.IsArray || name.GetArrayRank() > kMaxArrayRank || !(FindKnown(name.GetElementType()) is Type elementType))
            {
                return null;
            }

            return name.IsSZArray ? elementType.MakeArrayType() : elementType.MakeArrayType(name.GetArrayRank());
        }

        private static string NameWithoutAssemblies (Type type)
        {
            // Only an array's or a generic type's name has other types' names in it
            string fullName = type.FullName;
            if (fullName == null || !(type.IsArray || type.IsConstructedGenericType))
            {
                return fullName;
            }

            return TypeName.TryParse(fullName, out TypeName name) ? NameWithoutAssemblies(name) : null;
        }

        /// <returns>The name, or null for a pointer or a reference, which no json holds</returns>
        private static string NameWithoutAssemblies (TypeName name)
        {
            if (name.IsArray)
            {
                string dimensions = name.IsSZArray ? String.Empty : (name.GetArrayRank() == 1 ? "*" : new string(',', name.GetArrayRank() - 1));
                return NameWithoutAssemblies(name.GetElementType()) is string elementName ? $"{elementName}[{dimensions}]" : null;
            }

            if (name.IsConstructedGenericType)
            {
                string[] arguments = name.GetGenericArguments().Select(NameWithoutAssemblies).ToArray();
                return arguments.Contains(null) ? null : $"{name.GetGenericTypeDefinition().FullName}[{String.Join(",", arguments)}]";
            }

            return name.IsSimple ? name.FullName : null;
        }
    }
}
