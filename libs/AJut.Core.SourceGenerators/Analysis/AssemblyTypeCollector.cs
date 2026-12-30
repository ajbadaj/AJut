namespace AJut.Text.AJson.SourceGenerators.Analysis
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.CodeAnalysis;

    /// <summary>
    /// Walks an IAssemblySymbol and yields every public, non-abstract, non-static, non-interface type that
    /// is a serialization candidate. Used to expand the assembly-level [assembly: OptimizeAJson(typeof(...))]
    /// form into a per-type list the analyzer can process.
    /// </summary>
    internal static class AssemblyTypeCollector
    {
        public static IEnumerable<INamedTypeSymbol> CollectPublicTypes (IAssemblySymbol assembly)
        {
            return WalkNamespace(assembly.GlobalNamespace, IsCandidate);
        }

        public static IEnumerable<INamedTypeSymbol> CollectPublicEnums (IAssemblySymbol assembly)
        {
            return WalkNamespace(assembly.GlobalNamespace, IsPublicEnum);
        }

        /// <summary>
        /// The generic types in the assembly that carry [OptimizeAJson] themselves
        /// </summary>
        public static IEnumerable<INamedTypeSymbol> CollectOptedInGenerics (IAssemblySymbol assembly)
        {
            return WalkNamespace(assembly.GlobalNamespace, IsOptedInGeneric);
        }

        private static IEnumerable<INamedTypeSymbol> WalkNamespace (INamespaceSymbol ns, Func<INamedTypeSymbol, bool> filter)
        {
            foreach (INamespaceOrTypeSymbol member in ns.GetMembers())
            {
                if (member is INamespaceSymbol nested)
                {
                    foreach (INamedTypeSymbol type in WalkNamespace(nested, filter))
                    {
                        yield return type;
                    }
                }
                else if (member is INamedTypeSymbol type)
                {
                    foreach (INamedTypeSymbol candidate in WalkType(type, filter))
                    {
                        yield return candidate;
                    }
                }
            }
        }

        private static IEnumerable<INamedTypeSymbol> WalkType (INamedTypeSymbol type, Func<INamedTypeSymbol, bool> filter)
        {
            if (filter(type))
            {
                yield return type;
            }

            // Nested types - public-nested only.
            foreach (INamedTypeSymbol nested in type.GetTypeMembers())
            {
                if (nested.DeclaredAccessibility == Accessibility.Public)
                {
                    foreach (INamedTypeSymbol candidate in WalkType(nested, filter))
                    {
                        yield return candidate;
                    }
                }
            }
        }

        private static bool IsCandidate (INamedTypeSymbol type)
        {
            if (type.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
            if (type.IsAbstract)
            {
                return false;
            }
            // A static class has no instances to serialize and can never have a constructor, so collecting one could only end in
            //  AJSON001, failing the build of an assembly that opted in wholesale (AJU-1). Interfaces and delegates are already
            //  left out by the TypeKind check below.
            if (type.IsStatic)
            {
                return false;
            }
            if (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct)
            {
                return false;
            }
            // Skip generic type definitions - we cannot emit a serializer for an unconstructed generic. The closed uses of one that
            //  carries [OptimizeAJson] itself come from ClosedGenericCollector.
            if (type.IsGenericType && type.IsUnboundGenericType)
            {
                return false;
            }
            if (type.IsGenericType && type.TypeArguments.Length > 0 && type.TypeArguments[0].TypeKind == TypeKind.TypeParameter)
            {
                return false;
            }
            return HasEmittableContainingChain(type);
        }

        private static bool IsOptedInGeneric (INamedTypeSymbol type)
        {
            return type.IsGenericType
                && (type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct)
                && type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == AttributeNames.kOptimizeAJson);
        }

        private static bool IsPublicEnum (INamedTypeSymbol type)
        {
            if (type.DeclaredAccessibility != Accessibility.Public || type.TypeKind != TypeKind.Enum)
            {
                return false;
            }
            return HasEmittableContainingChain(type);
        }

        // The generated typeof(...) may live in another assembly, so a collected type has to be
        //  genuinely reachable: every containing type public, and none generic (a type nested in a
        //  generic has no single typeof(...) form to emit).
        private static bool HasEmittableContainingChain (INamedTypeSymbol type)
        {
            for (INamedTypeSymbol container = type.ContainingType; container != null; container = container.ContainingType)
            {
                if (container.DeclaredAccessibility != Accessibility.Public || container.IsGenericType)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
