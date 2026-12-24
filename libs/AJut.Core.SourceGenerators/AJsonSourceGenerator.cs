namespace AJut.Text.AJson.SourceGenerators
{
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using AJut.Text.AJson.SourceGenerators.Analysis;
    using AJut.Text.AJson.SourceGenerators.Emit;
    using AJut.Text.AJson.SourceGenerators.Model;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp.Syntax;

    /// <summary>
    /// Roslyn incremental generator for AJson. Picks up [OptimizeAJson]-marked types and
    /// [assembly: OptimizeAJson(typeof(...))] markers, runs each through the analysis layer,
    /// and emits a serializer helper class per type.
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class AJsonSourceGenerator : IIncrementalGenerator
    {
        public void Initialize (IncrementalGeneratorInitializationContext context)
        {
            // ---- Per-type opt-in pipeline ----
            // Pick up class/struct declarations carrying any attribute, narrow to ones with
            // [OptimizeAJson] using semantic info, hand the symbol to the analyzer.
            IncrementalValuesProvider<INamedTypeSymbol> perTypeSymbols = context.SyntaxProvider
                .CreateSyntaxProvider(
                    predicate: static (node, _) => IsCandidateTypeDecl(node),
                    transform: static (gsc, _) => GetTypeSymbolIfAnnotated(gsc))
                .Where(static t => t != null);

            // ---- Assembly-level opt-in pipeline ----
            // [assembly: OptimizeAJson(typeof(SomeMarker))] declarations are picked up via the
            // CompilationProvider so we have access to the full IAssemblySymbol for the marker
            // type's containing assembly.
            IncrementalValueProvider<ImmutableArray<INamedTypeSymbol>> assemblyExpansions = context.CompilationProvider
                .Select(static (compilation, _) => CollectAssemblyMarkedTypes(compilation));

            // ---- Combine + dedupe + analyze + emit ----
            IncrementalValueProvider<ImmutableArray<INamedTypeSymbol>> allCandidates = perTypeSymbols.Collect()
                .Combine(assemblyExpansions)
                .Select(static (pair, _) => Dedupe(pair.Left, pair.Right));

            // ---- Closed generics ----
            // A generic type that opts in gets a serializer for each closed use of it, which only the whole project can show
            IncrementalValueProvider<OptedInTypes> optedIn = allCandidates.Combine(context.CompilationProvider)
                .Select(static (pair, cancellationToken) => new OptedInTypes(
                    pair.Left,
                    ClosedGenericCollector.Collect(pair.Right, pair.Left, cancellationToken),
                    pair.Right.Assembly));

            context.RegisterSourceOutput(optedIn, static (spc, found) =>
            {
                HashSet<INamedTypeSymbol> brokenGenerics = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
                foreach (INamedTypeSymbol type in found.Types)
                {
                    string unreachableReason = DescribeWhyGeneratedCodeCannotReach(type);
                    if (unreachableReason != null)
                    {
                        Location location = type.Locations.Length > 0 ? type.Locations[0] : Location.None;
                        spc.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnreachableType, location, type.ToDisplayString(), unreachableReason));
                        continue;
                    }

                    if (type.IsGenericType)
                    {
                        if (ReportGenericTypeProblems(spc, type, found.GeneratedInto))
                        {
                            brokenGenerics.Add(type);
                        }

                        continue;
                    }

                    TypeAnalyzer.AnalysisResult analysis = TypeAnalyzer.Analyze(type, found.GeneratedInto);

                    foreach (Diagnostic diag in analysis.Diagnostics)
                    {
                        spc.ReportDiagnostic(diag);
                    }

                    AddSerializer(spc, analysis.Model);
                }

                GenerateClosedGenerics(spc, found, brokenGenerics);
            });

            // ---- Enum registration pipeline ----
            // Public enums cannot carry [OptimizeAJson], so they only arrive through the assembly-level
            // [assembly: OptimizeAJson(typeof(Marker))] form. Emit one module initializer that registers
            // each with the TypeIdRegistrar by full name, so a boxed enum in a [JsonRuntimeTypeEval] slot
            // resolves via the registrar (a hard typeof reference, trim / ReadyToRun safe) rather than a
            // Type.GetType on an assembly-qualified name that a packaged app cannot bind.
            IncrementalValueProvider<ImmutableArray<INamedTypeSymbol>> assemblyEnums = context.CompilationProvider
                .Select(static (compilation, _) => CollectAssemblyMarkedEnums(compilation));

            context.RegisterSourceOutput(assemblyEnums, static (spc, enums) =>
            {
                if (enums.Length == 0)
                {
                    return;
                }
                spc.AddSource("AJsonEnumTypeIdRegistrations.g.cs", EnumRegistrationEmitter.Emit(enums));
            });
        }

        // ===========================[ Pipeline helpers ]===========================
        private static bool IsCandidateTypeDecl (SyntaxNode node)
        {
            // Class or struct declaration that carries at least one attribute.
            if (node is ClassDeclarationSyntax cls)
            {
                return cls.AttributeLists.Count > 0;
            }
            if (node is StructDeclarationSyntax str)
            {
                return str.AttributeLists.Count > 0;
            }
            if (node is RecordDeclarationSyntax rec)
            {
                return rec.AttributeLists.Count > 0;
            }
            return false;
        }

        /// <summary>
        /// Why a generated serializer, an internal class of its own, can't name this type: the type, or a type it is nested in,
        /// is private, protected, or private protected. Null when generated code can reach it.
        /// </summary>
        private static string DescribeWhyGeneratedCodeCannotReach (INamedTypeSymbol type)
        {
            for (INamedTypeSymbol current = type; current != null; current = current.ContainingType)
            {
                string access = AccessibilityGeneratedCodeCannotReach(current.DeclaredAccessibility);
                if (access != null)
                {
                    return SymbolEqualityComparer.Default.Equals(current, type)
                        ? access
                        : $"nested in {access} '{current.ToDisplayString()}'";
                }
            }

            return null;
        }

        private static string AccessibilityGeneratedCodeCannotReach (Accessibility accessibility)
        {
            switch (accessibility)
            {
                case Accessibility.Private:
                    return "private";
                case Accessibility.Protected:
                    return "protected";
                case Accessibility.ProtectedAndInternal:
                    return "private protected";
                default:
                    return null;
            }
        }

        private static void AddSerializer (SourceProductionContext spc, SerializableTypeModel model)
        {
            spc.AddSource($"AJsonSerializer_{model.MangledName}.g.cs", SerializerEmitter.Emit(model));
        }

        /// <summary>
        /// Reports what is wrong with a generic type whatever its type arguments are, which is only ever its constructors
        /// </summary>
        /// <returns>Whether anything was, so no closed use of it can be generated</returns>
        private static bool ReportGenericTypeProblems (SourceProductionContext spc, INamedTypeSymbol definition, IAssemblySymbol generatedInto)
        {
            if (definition.IsAbstract)
            {
                return false;
            }

            // Its members are left for the closed uses, since what can be generated depends on what T is
            Diagnostic[] problems = TypeAnalyzer.Analyze(definition, generatedInto).Diagnostics
                .Where(d => d.Id == Diagnostics.MissingParameterlessConstructor.Id || d.Id == Diagnostics.MultipleAJsonConstructors.Id)
                .ToArray();
            foreach (Diagnostic problem in problems)
            {
                spc.ReportDiagnostic(problem);
            }

            return problems.Length > 0;
        }

        private static void GenerateClosedGenerics (SourceProductionContext spc, OptedInTypes found, HashSet<INamedTypeSymbol> brokenGenerics)
        {
            // Every closed use says the same thing about a member that doesn't depend on T, and once is enough
            HashSet<Diagnostic> reported = new HashSet<Diagnostic>();
            foreach (ClosedGenericCollector.ClosedGeneric closed in found.ClosedGenerics)
            {
                spc.CancellationToken.ThrowIfCancellationRequested();
                if (brokenGenerics.Contains(closed.Type.OriginalDefinition))
                {
                    continue;
                }

                TypeAnalyzer.AnalysisResult analysis = TypeAnalyzer.Analyze(closed.Type, found.GeneratedInto);
                string[] errors = analysis.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.GetMessage()).ToArray();
                if (errors.Length > 0)
                {
                    spc.ReportDiagnostic(Diagnostic.Create(
                        Diagnostics.ClosedGenericNotGenerated,
                        closed.Location,
                        closed.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        string.Join("; ", errors)));
                    continue;
                }

                foreach (Diagnostic diagnostic in analysis.Diagnostics.Where(reported.Add))
                {
                    spc.ReportDiagnostic(diagnostic);
                }

                AddSerializer(spc, analysis.Model);
            }
        }

        private static INamedTypeSymbol GetTypeSymbolIfAnnotated (GeneratorSyntaxContext gsc)
        {
            INamedTypeSymbol type = gsc.SemanticModel.GetDeclaredSymbol(gsc.Node) as INamedTypeSymbol;
            if (type == null)
            {
                return null;
            }

            foreach (AttributeData attr in type.GetAttributes())
            {
                if (attr.AttributeClass?.ToDisplayString() == AttributeNames.kOptimizeAJson)
                {
                    return type;
                }
            }
            return null;
        }

        private static ImmutableArray<INamedTypeSymbol> CollectAssemblyMarkedTypes (Compilation compilation)
        {
            ImmutableArray<INamedTypeSymbol>.Builder collected = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

            foreach (AttributeData attr in compilation.Assembly.GetAttributes())
            {
                if (attr.AttributeClass?.ToDisplayString() != AttributeNames.kOptimizeAJson)
                {
                    continue;
                }
                if (attr.ConstructorArguments.Length == 0)
                {
                    continue;
                }
                if (!(attr.ConstructorArguments[0].Value is INamedTypeSymbol marker))
                {
                    continue;
                }

                IAssemblySymbol targetAssembly = marker.ContainingAssembly;
                if (targetAssembly == null)
                {
                    continue;
                }

                foreach (INamedTypeSymbol candidate in AssemblyTypeCollector.CollectPublicTypes(targetAssembly))
                {
                    collected.Add(candidate);
                }
            }

            return collected.ToImmutable();
        }

        private static ImmutableArray<INamedTypeSymbol> CollectAssemblyMarkedEnums (Compilation compilation)
        {
            HashSet<INamedTypeSymbol> seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            ImmutableArray<INamedTypeSymbol>.Builder collected = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

            foreach (AttributeData attr in compilation.Assembly.GetAttributes())
            {
                if (attr.AttributeClass?.ToDisplayString() != AttributeNames.kOptimizeAJson)
                {
                    continue;
                }
                if (attr.ConstructorArguments.Length == 0)
                {
                    continue;
                }
                if (!(attr.ConstructorArguments[0].Value is INamedTypeSymbol marker))
                {
                    continue;
                }

                IAssemblySymbol targetAssembly = marker.ContainingAssembly;
                if (targetAssembly == null)
                {
                    continue;
                }

                foreach (INamedTypeSymbol enumType in AssemblyTypeCollector.CollectPublicEnums(targetAssembly))
                {
                    if (seen.Add(enumType))
                    {
                        collected.Add(enumType);
                    }
                }
            }

            return collected.ToImmutable();
        }

        private static ImmutableArray<INamedTypeSymbol> Dedupe (
            ImmutableArray<INamedTypeSymbol> perType,
            ImmutableArray<INamedTypeSymbol> assemblyExpanded)
        {
            HashSet<INamedTypeSymbol> seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            ImmutableArray<INamedTypeSymbol>.Builder result = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

            foreach (INamedTypeSymbol t in perType)
            {
                if (t != null && seen.Add(t))
                {
                    result.Add(t);
                }
            }
            foreach (INamedTypeSymbol t in assemblyExpanded)
            {
                if (t != null && seen.Add(t))
                {
                    result.Add(t);
                }
            }

            return result.ToImmutable();
        }

        // ===========================[ Subclasses/structs ]===========================
        private sealed class OptedInTypes
        {
            public OptedInTypes (ImmutableArray<INamedTypeSymbol> types, List<ClosedGenericCollector.ClosedGeneric> closedGenerics, IAssemblySymbol generatedInto)
            {
                this.Types = types;
                this.ClosedGenerics = closedGenerics;
                this.GeneratedInto = generatedInto;
            }

            /// <summary>
            /// The types that carry [OptimizeAJson] or are in an assembly opted in whole, the generic ones still open
            /// </summary>
            public ImmutableArray<INamedTypeSymbol> Types { get; }

            public List<ClosedGenericCollector.ClosedGeneric> ClosedGenerics { get; }

            /// <summary>
            /// The assembly the code is generated into, which decides what that code can reach in another one
            /// </summary>
            public IAssemblySymbol GeneratedInto { get; }
        }
    }
}
