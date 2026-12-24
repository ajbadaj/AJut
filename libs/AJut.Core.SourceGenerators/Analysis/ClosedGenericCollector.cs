namespace AJut.Text.AJson.SourceGenerators.Analysis
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp.Syntax;

    /// <summary>
    /// Finds the closed uses (Box&lt;int&gt;, Box&lt;string&gt;) of the generic types that carry [OptimizeAJson]. There is no
    /// serializer for Box&lt;T&gt; itself, so each closed use gets one of its own.
    /// </summary>
    /// <remarks>
    /// Two places are looked in: the names written in the project's code, and the members of the types already opted in, which is
    /// where a closed use from a referenced assembly shows up. One that is only ever inferred (var box = Box.Create(5), with
    /// Box&lt;int&gt; written nowhere) is not found, and is read and written by reflection.
    /// </remarks>
    internal sealed class ClosedGenericCollector
    {
        /// <summary>
        /// How deeply type arguments may nest in a closed use found by following members. A type that holds a larger one of itself
        /// (Box&lt;T&gt; with a Box&lt;Box&lt;T&gt;&gt; member) would otherwise be followed for ever. A use written in code can
        /// nest as deeply as it likes.
        /// </summary>
        private const int kDeepestNestingFollowed = 6;

        private readonly Compilation m_compilation;
        private readonly CancellationToken m_cancellationToken;
        private readonly HashSet<IAssemblySymbol> m_assembliesThatUseAJson = new HashSet<IAssemblySymbol>(SymbolEqualityComparer.Default);
        private readonly HashSet<INamedTypeSymbol> m_definitions = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        private readonly HashSet<ITypeSymbol> m_visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        private readonly Queue<Visit> m_toVisit = new Queue<Visit>();
        private readonly List<ClosedGeneric> m_found = new List<ClosedGeneric>();

        // ===========================[ Setup/Construction/Teardown ]===========================
        private ClosedGenericCollector (Compilation compilation, CancellationToken cancellationToken)
        {
            m_compilation = compilation;
            m_cancellationToken = cancellationToken;
        }

        // ===========================[ Public Interface Methods ]===========================
        /// <param name="compilation">The project the serializers are generated into</param>
        /// <param name="optedIn">Every type opted in so far, the generic ones declared in this project included</param>
        /// <param name="cancellationToken">Stops the search</param>
        public static List<ClosedGeneric> Collect (Compilation compilation, IReadOnlyCollection<INamedTypeSymbol> optedIn, CancellationToken cancellationToken)
        {
            ClosedGenericCollector collector = new ClosedGenericCollector(compilation, cancellationToken);
            collector.FindDefinitions(optedIn);
            if (collector.m_definitions.Count > 0)
            {
                collector.FindUsesWrittenInCode();
                foreach (INamedTypeSymbol type in optedIn)
                {
                    collector.m_toVisit.Enqueue(new Visit(type, type.Locations.FirstOrDefault(), isWrittenInCode: false));
                }

                collector.FollowMembers();
            }

            return collector.m_found;
        }

        // ===========================[ Helper Methods ]===========================
        private void FindDefinitions (IReadOnlyCollection<INamedTypeSymbol> optedIn)
        {
            foreach (INamedTypeSymbol type in optedIn.Where(t => t.IsGenericType))
            {
                m_definitions.Add(type.OriginalDefinition);
            }

            IAssemblySymbol core = m_compilation.GetTypeByMetadataName(AttributeNames.kOptimizeAJson)?.ContainingAssembly;
            if (core == null)
            {
                return;
            }

            // Only an assembly that references AJut.Core can put the attribute on a type, or have a member of such a type, which
            //  leaves out all of .NET
            m_assembliesThatUseAJson.Add(m_compilation.Assembly);
            foreach (IAssemblySymbol assembly in m_compilation.SourceModule.ReferencedAssemblySymbols)
            {
                m_cancellationToken.ThrowIfCancellationRequested();
                if (SymbolEqualityComparer.Default.Equals(assembly, core)
                    || assembly.Modules.Any(m => m.ReferencedAssemblies.Any(r => r.Name == core.Name)))
                {
                    m_assembliesThatUseAJson.Add(assembly);
                    foreach (INamedTypeSymbol definition in AssemblyTypeCollector.CollectOptedInGenerics(assembly))
                    {
                        m_definitions.Add(definition);
                    }
                }
            }
        }

        private void FindUsesWrittenInCode ()
        {
            // Asking what a name means is the expensive part, so only a name that could be one of the types is asked about
            HashSet<string> names = new HashSet<string>(m_definitions.Select(d => d.Name));
            foreach (SyntaxTree tree in m_compilation.SyntaxTrees)
            {
                m_cancellationToken.ThrowIfCancellationRequested();
                SemanticModel model = null;

                // A type nested in a generic one can be generic with no type arguments of its own (Outer<int>.Inside), so plain
                //  names count too
                foreach (SimpleNameSyntax name in tree.GetRoot(m_cancellationToken).DescendantNodes().OfType<SimpleNameSyntax>())
                {
                    if (!names.Contains(name.Identifier.ValueText))
                    {
                        continue;
                    }

                    model = model ?? m_compilation.GetSemanticModel(tree);
                    if (model.GetSymbolInfo(name, m_cancellationToken).Symbol is INamedTypeSymbol type && type.IsGenericType)
                    {
                        m_toVisit.Enqueue(new Visit(type, name.GetLocation(), isWrittenInCode: true));
                    }
                }
            }
        }

        private void FollowMembers ()
        {
            while (m_toVisit.Count > 0)
            {
                m_cancellationToken.ThrowIfCancellationRequested();
                Visit next = m_toVisit.Dequeue();
                if (next.Type is IArrayTypeSymbol array)
                {
                    m_toVisit.Enqueue(next.To(array.ElementType));
                    continue;
                }

                // A type parameter anywhere in it means it is still open, as a Box<T> is inside another generic type. Wherever
                //  that type is closed, its members are followed with the parameter filled in.
                if (!(next.Type is INamedTypeSymbol type)
                    || Contains(type, t => t.TypeKind == TypeKind.TypeParameter || t.TypeKind == TypeKind.Error)
                    || (!next.IsWrittenInCode && NestingDepth(type) > kDeepestNestingFollowed)
                    || !m_visited.Add(type))
                {
                    continue;
                }

                for (INamedTypeSymbol current = type; current != null; current = current.ContainingType)
                {
                    foreach (ITypeSymbol argument in current.TypeArguments)
                    {
                        m_toVisit.Enqueue(next.To(argument));
                    }
                }

                // Nothing is ever of an abstract type, so there is nothing to write or build
                if (type.IsGenericType
                    && !type.IsAbstract
                    && m_definitions.Contains(type.OriginalDefinition)
                    && CanBeNamed(type))
                {
                    m_found.Add(new ClosedGeneric(type, next.Location));
                }

                if (m_assembliesThatUseAJson.Contains(type.ContainingAssembly))
                {
                    foreach (ITypeSymbol memberType in TypeAnalyzer.EnumerateSerializedMemberTypes(type))
                    {
                        m_toVisit.Enqueue(next.To(memberType));
                    }
                }
            }
        }

        /// <summary>
        /// Whether a generated serializer, an internal class in a file of its own, can write the type's name, type arguments included
        /// </summary>
        private bool CanBeNamed (INamedTypeSymbol type)
        {
            return m_compilation.IsSymbolAccessibleWithin(type, m_compilation.Assembly)
                && !Contains(type, t => t is INamedTypeSymbol named && named.IsFileLocal);
        }

        /// <summary>
        /// Whether the type, or any type its name is made of (type arguments, array elements, the types it is nested in), matches
        /// </summary>
        private static bool Contains (ITypeSymbol type, Func<ITypeSymbol, bool> matches)
        {
            if (matches(type))
            {
                return true;
            }

            if (type is IArrayTypeSymbol array)
            {
                return Contains(array.ElementType, matches);
            }

            return (type is INamedTypeSymbol named)
                && (named.TypeArguments.Any(a => Contains(a, matches))
                    || (named.ContainingType != null && Contains(named.ContainingType, matches)));
        }

        private static int NestingDepth (ITypeSymbol type)
        {
            if (type is IArrayTypeSymbol array)
            {
                return NestingDepth(array.ElementType);
            }

            int deepest = 0;
            for (INamedTypeSymbol current = type as INamedTypeSymbol; current != null; current = current.ContainingType)
            {
                foreach (ITypeSymbol argument in current.TypeArguments)
                {
                    deepest = Math.Max(deepest, 1 + NestingDepth(argument));
                }
            }

            return deepest;
        }

        // ===========================[ Subclasses/structs ]===========================
        /// <summary>
        /// A closed use to generate a serializer for, and where it was found: the name in the code, or the opted in type whose
        /// members led to it
        /// </summary>
        public sealed class ClosedGeneric
        {
            public ClosedGeneric (INamedTypeSymbol type, Location location)
            {
                this.Type = type;
                this.Location = location;
            }

            public INamedTypeSymbol Type { get; }
            public Location Location { get; }
        }

        private readonly struct Visit
        {
            public Visit (ITypeSymbol type, Location location, bool isWrittenInCode)
            {
                this.Type = type;
                this.Location = location;
                this.IsWrittenInCode = isWrittenInCode;
            }

            public ITypeSymbol Type { get; }
            public Location Location { get; }
            public bool IsWrittenInCode { get; }

            /// <summary>
            /// The visit to a type this one led to, which keeps the place the search started from
            /// </summary>
            public Visit To (ITypeSymbol type) => new Visit(type, this.Location, isWrittenInCode: false);
        }
    }
}
