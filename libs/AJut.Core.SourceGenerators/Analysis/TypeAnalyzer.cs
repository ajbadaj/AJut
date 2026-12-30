namespace AJut.Text.AJson.SourceGenerators.Analysis
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Collections.Immutable;
    using System.Linq;
    using AJut.Text.AJson.SourceGenerators.Model;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.CSharp.Syntax;

    /// <summary>
    /// Pure analysis - takes an INamedTypeSymbol, returns a SerializableTypeModel plus any
    /// diagnostics. No source emission, no Roslyn driver dependency. Unit-testable directly
    /// against a hand-built CSharpCompilation.
    /// </summary>
    internal static class TypeAnalyzer
    {
        public sealed record AnalysisResult (SerializableTypeModel Model, ImmutableArray<Diagnostic> Diagnostics);

        /// <param name="typeSymbol">The type to analyze</param>
        /// <param name="generatedInto">The assembly the serializer is generated into, or null for the type's own</param>
        public static AnalysisResult Analyze (INamedTypeSymbol typeSymbol, IAssemblySymbol generatedInto = null)
        {
            ImmutableArray<Diagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
            string fullyQualified = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string mangled = typeSymbol.IsGenericType ? MangleGenericName(fullyQualified) : MangleName(fullyQualified);

            // ---- [JsonPropertyAsSelf] on the type ----
            string asSelfPropName = string.Empty;
            AttributeData asSelfAttr = typeSymbol.GetAttributes().FirstOrDefault(
                a => SameAttribute(a, AttributeNames.kPropertyAsSelf)
            );
            if (asSelfAttr != null && asSelfAttr.ConstructorArguments.Length > 0)
            {
                asSelfPropName = asSelfAttr.ConstructorArguments[0].Value as string ?? string.Empty;
            }

            IAssemblySymbol callingAssembly = generatedInto ?? typeSymbol.ContainingAssembly;

            // ---- Member walk: public properties and fields ----
            List<ISymbol> instanceMembers = EnumerateInstanceMembers(typeSymbol).ToList();
            IPropertySymbol[] publicProperties = instanceMembers
                .OfType<IPropertySymbol>()
                .Where(p => !p.IsIndexer && p.DeclaredAccessibility == Accessibility.Public)
                .ToArray();

            List<FieldBehindAProperty> fieldsBehindProperties = new List<FieldBehindAProperty>();
            List<PropertyModel> propertyModels = new List<PropertyModel>();
            Dictionary<string, ISymbol> memberSymbols = new Dictionary<string, ISymbol>();
            foreach (ISymbol memberSymbol in instanceMembers)
            {
                if (memberSymbol.DeclaredAccessibility != Accessibility.Public)
                {
                    continue;
                }
                if (HasAttribute(memberSymbol, AttributeNames.kIgnore))
                {
                    continue;
                }

                PropertyModel memberModel = null;
                if (memberSymbol is IPropertySymbol propSymbol)
                {
                    if (propSymbol.IsIndexer)
                    {
                        continue;
                    }

                    bool isWrittenAsTheType = propSymbol.Name == asSelfPropName;
                    memberModel = AnalyzeProperty(typeSymbol, propSymbol, callingAssembly, isWrittenAsTheType, diagnostics);
                }
                else if (memberSymbol is IFieldSymbol fieldSymbol)
                {
                    // The same rule as the reflection path: a public field with a property of the same name in front of it,
                    //  ignoring a leading underscore and case, is that property's storage, and the property stands for it as long
                    //  as it comes back by itself, which takes knowing the constructor route
                    IPropertySymbol[] inFront = FindPropertiesInFrontOf(fieldSymbol, publicProperties);
                    if (inFront.Length > 0)
                    {
                        fieldsBehindProperties.Add(new FieldBehindAProperty(fieldSymbol, inFront, propertyModels.Count));
                        continue;
                    }

                    memberModel = AnalyzeField(typeSymbol, fieldSymbol, diagnostics);
                }

                if (memberModel == null)
                {
                    continue;
                }

                propertyModels.Add(memberModel);
                if (!memberSymbols.ContainsKey(memberModel.Name))
                {
                    memberSymbols.Add(memberModel.Name, memberSymbol);
                }
            }

            // ---- Construction route (AJSON001, AJSON005) ----
            // In order: a non-private parameterless constructor, or a value type's default when it marks no constructor; then the
            //  one constructor marked [AJsonConstructor]; then a record's positional constructor. The reflection path follows the
            //  same rules (AJsonConstructorRoute).
            IMethodSymbol[] markedConstructors = typeSymbol.InstanceConstructors.Where(c => HasAttribute(c, AttributeNames.kAJsonConstructor)).ToArray();
            if (markedConstructors.Length > 1)
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.MultipleAJsonConstructors,
                    typeSymbol.Locations.FirstOrDefault(),
                    typeSymbol.Name,
                    markedConstructors.Length));
            }

            // Roslyn lists a struct's implicit parameterless constructor too, which is why a value type is decided on its own
            IMethodSymbol parameterless = typeSymbol.InstanceConstructors.FirstOrDefault(
                c => c.Parameters.Length == 0
                    && c.DeclaredAccessibility != Accessibility.Private
                    && !(typeSymbol.IsValueType && c.IsImplicitlyDeclared)
            );

            // The reflection path chooses a protected one too, over a marked constructor, and then can't build with it. Calling it
            //  here through an UnsafeAccessor would make a type that only loads when it is generated. A [JsonPropertyAsSelf] type
            //  whose one property has no setter is never built by the generated reader, so its constructor doesn't matter.
            bool isNeverBuilt = (asSelfPropName.Length > 0) && !propertyModels.Any(p => (p.Name == asSelfPropName) && p.HasSetter);
            string whyNotCallable = (parameterless == null) || isNeverBuilt
                ? null
                : DescribeWhyGeneratedCodeCannotCall(parameterless, callingAssembly);
            bool buildsWithParameterless = (parameterless != null && whyNotCallable == null)
                || (typeSymbol.IsValueType && markedConstructors.Length == 0);

            IMethodSymbol routeConstructor = null;
            if (whyNotCallable != null)
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.MissingParameterlessConstructor,
                    typeSymbol.Locations.FirstOrDefault(),
                    typeSymbol.Name,
                    $"its parameterless constructor is {whyNotCallable}, which AJson can't call - make it public, or make it private and mark the constructor to use with [AJsonConstructor]"));
            }
            else if (!buildsWithParameterless)
            {
                if (markedConstructors.Length == 1)
                {
                    routeConstructor = markedConstructors[0];
                }
                else if (markedConstructors.Length == 0 && typeSymbol.IsRecord)
                {
                    routeConstructor = FindPositionalRecordConstructor(typeSymbol, propertyModels);
                }

                // More than one marked constructor already has AJSON005
                if (routeConstructor == null && markedConstructors.Length < 2)
                {
                    diagnostics.Add(Diagnostic.Create(
                        Diagnostics.MissingParameterlessConstructor,
                        typeSymbol.Locations.FirstOrDefault(),
                        typeSymbol.Name,
                        "it has no parameterless constructor, no constructor marked [AJsonConstructor], and is not a record with a positional constructor"));
                }
                // [JsonPropertyAsSelf] reads the json as the one property's value, and both paths build the type around it with a
                //  parameterless constructor, so a constructor route does not help it
                else if (asSelfPropName.Length > 0)
                {
                    diagnostics.Add(Diagnostic.Create(
                        Diagnostics.MissingParameterlessConstructor,
                        typeSymbol.Locations.FirstOrDefault(),
                        typeSymbol.Name,
                        "[JsonPropertyAsSelf] builds it with a parameterless constructor, and it has none"));
                }
            }

            // Asked before any field behind a property is added, since those don't count, the same as in the emitter
            bool readerSetsAnything = propertyModels.Any(p => p.HasSetter || p.IsGetOnlyCollection);
            IReadOnlyList<ConstructorParameterModel> constructorParameters = routeConstructor == null
                ? Array.Empty<ConstructorParameterModel>()
                : AnalyzeConstructorParameters(typeSymbol, routeConstructor, propertyModels, memberSymbols, diagnostics);

            // Only now, so no constructor parameter is matched to one of these. From the last to the first, so each index still
            //  holds when its turn comes.
            bool[] isSaved = fieldsBehindProperties.Select(f => IsSavedInPlaceOfItsProperty(f, propertyModels, constructorParameters)).ToArray();
            for (int index = fieldsBehindProperties.Count - 1; index >= 0; --index)
            {
                if (isSaved[index])
                {
                    PropertyModel fieldModel = AnalyzeField(typeSymbol, fieldsBehindProperties[index].Field, diagnostics);
                    propertyModels.Insert(fieldsBehindProperties[index].ModelIndex, fieldModel with { IsBehindAProperty = true });
                }
            }

            // The compiler refuses new for a type with required members unless they are all set in the initializer (CS9035), or the
            //  constructor says it sets them with [SetsRequiredMembers]. The json decides which are set here, and a key it doesn't
            //  have is no error, so the constructor is called through an UnsafeAccessor instead. The runtime knows nothing of
            //  required members, which is why the reflection path builds the type without a word. A struct with no parameterless
            //  constructor of its own has nothing to call, and is its default.
            IMethodSymbol constructorToCall = routeConstructor ?? (buildsWithParameterless ? parameterless : null);
            bool leavesRequiredMembersUnset = HasRequiredMembers(typeSymbol)
                && (constructorToCall == null || !HasAttribute(constructorToCall, AttributeNames.kSetsRequiredMembers));
            bool constructsThroughAccessor = (constructorToCall != null)
                && (leavesRequiredMembersUnset || (routeConstructor != null && routeConstructor.DeclaredAccessibility != Accessibility.Public));
            MarkMembersDeclaredAgain(propertyModels, constructorParameters, readerSetsAnything);

            SerializableTypeModel model = new SerializableTypeModel
            {
                FullyQualifiedTypeName = fullyQualified,
                ContainingNamespace = typeSymbol.ContainingNamespace?.IsGlobalNamespace == false
                    ? typeSymbol.ContainingNamespace.ToDisplayString()
                    : string.Empty,
                MangledName = mangled,
                IsValueType = typeSymbol.IsValueType,
                HasParameterlessConstructor = buildsWithParameterless,
                HasConstructorRoute = routeConstructor != null,
                ConstructsThroughAccessor = constructsThroughAccessor,
                ConstructsAsDefault = leavesRequiredMembersUnset && buildsWithParameterless && constructorToCall == null,
                GenericConstructor = constructsThroughAccessor
                    ? AnalyzeGenericDeclarer(typeSymbol, constructorToCall.OriginalDefinition.Parameters.Select(p => p.Type))
                    : null,
                ConstructorParameters = constructorParameters,
                PropertyAsSelfName = asSelfPropName,
                Properties = propertyModels,
            };

            return new AnalysisResult(model, diagnostics.ToImmutable());
        }

        // ===========================[ Construction route ]===========================
        /// <summary>
        /// The accessibility that keeps generated code from calling a constructor with new, or null when it can call it
        /// </summary>
        private static string DescribeWhyGeneratedCodeCannotCall (IMethodSymbol constructor, IAssemblySymbol generatedInto)
        {
            switch (constructor.DeclaredAccessibility)
            {
                case Accessibility.Protected:
                    return "protected";
                case Accessibility.ProtectedAndInternal:
                    return "private protected";

                // The internal half counts in the assembly that declares it, and in one it names with InternalsVisibleTo
                case Accessibility.ProtectedOrInternal when !IsInternalReachableFrom(constructor.ContainingAssembly, generatedInto):
                    return "protected internal in another assembly";
                default:
                    return null;
            }
        }

        private static bool IsInternalReachableFrom (IAssemblySymbol declaring, IAssemblySymbol generatedInto)
        {
            return SymbolEqualityComparer.Default.Equals(declaring, generatedInto) || declaring.GivesAccessTo(generatedInto);
        }

        /// <summary>
        /// Whether <paramref name="type"/> or a type it derives from has a member marked required, whoever can see it
        /// </summary>
        private static bool HasRequiredMembers (INamedTypeSymbol type)
        {
            for (INamedTypeSymbol tier = type; tier != null; tier = tier.BaseType)
            {
                if (tier.GetMembers().Any(m => (m is IPropertySymbol { IsRequired: true }) || (m is IFieldSymbol { IsRequired: true })))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A record's positional (primary) constructor. In source it is the constructor the record declaration itself declares.
        /// A record from a referenced assembly has no syntax, so there it is the single public constructor, other than the copy
        /// constructor, whose every parameter matches a property.
        /// </summary>
        private static IMethodSymbol FindPositionalRecordConstructor (INamedTypeSymbol typeSymbol, List<PropertyModel> properties)
        {
            foreach (IMethodSymbol constructor in typeSymbol.InstanceConstructors)
            {
                if (constructor.Parameters.Length == 0 || IsCopyConstructor(constructor, typeSymbol))
                {
                    continue;
                }

                foreach (SyntaxReference reference in constructor.DeclaringSyntaxReferences)
                {
                    if (reference.GetSyntax() is RecordDeclarationSyntax)
                    {
                        return constructor;
                    }
                }
            }

            if (!typeSymbol.DeclaringSyntaxReferences.IsEmpty)
            {
                return null;
            }

            IMethodSymbol found = null;
            foreach (IMethodSymbol constructor in typeSymbol.InstanceConstructors)
            {
                if (constructor.DeclaredAccessibility != Accessibility.Public
                    || constructor.Parameters.Length == 0
                    || IsCopyConstructor(constructor, typeSymbol))
                {
                    continue;
                }

                if (!constructor.Parameters.All(p => FindMatchingProperty(properties, p.Name) != null))
                {
                    continue;
                }

                if (found != null)
                {
                    return null;
                }

                found = constructor;
            }

            return found;
        }

        private static bool IsCopyConstructor (IMethodSymbol constructor, INamedTypeSymbol typeSymbol)
        {
            return constructor.Parameters.Length == 1
                && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, typeSymbol);
        }

        /// <summary>
        /// Matches each parameter to its property and works out what it is passed when the json has no key for it (AJSON006, AJSON007)
        /// </summary>
        private static List<ConstructorParameterModel> AnalyzeConstructorParameters (
            INamedTypeSymbol typeSymbol,
            IMethodSymbol constructor,
            List<PropertyModel> properties,
            Dictionary<string, ISymbol> memberSymbols,
            ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            List<ConstructorParameterModel> output = new List<ConstructorParameterModel>(constructor.Parameters.Length);
            foreach (IParameterSymbol parameter in constructor.Parameters)
            {
                string parameterFqn = ToFullyQualified(parameter.Type);
                PropertyModel matched = FindMatchingProperty(properties, parameter.Name);
                if (matched == null)
                {
                    diagnostics.Add(Diagnostic.Create(
                        Diagnostics.UnmatchedConstructorParameter,
                        parameter.Locations.FirstOrDefault(),
                        typeSymbol.Name,
                        parameter.Name));
                }

                // A key the json does not have is never an error, since nulls are never written. The value passed is the one the
                //  writer leaves out, when the matched property has [JsonOmitIfDefault]: its explicit value, or the type's default for
                //  the bare attribute. Otherwise the parameter's own default, then the type's default. Each is cast to the parameter's
                //  type, which turns an enum's stored number back into the enum and narrows a number written wider than the
                //  parameter. A default registered with JsonBuilderSettings.RegisterDefaultEquivalent cannot be passed, since the
                //  reader never sees the writer's settings.
                string missingValue;
                if (matched != null && matched.HasOmitIfDefault)
                {
                    bool declaredDefaultDiffers;
                    string omitArgument;
                    string omittedAt;
                    if (matched.HasExplicitOmitDefault)
                    {
                        missingValue = $"({parameterFqn})({matched.ExplicitOmitDefaultLiteral})";
                        declaredDefaultDiffers = parameter.HasExplicitDefaultValue
                            && DefaultsDiffer(GetExplicitOmitValue(memberSymbols[matched.Name]), parameter.ExplicitDefaultValue, parameter.Type);
                        omitArgument = $"({matched.ExplicitOmitDefaultLiteral})";
                        omittedAt = matched.ExplicitOmitDefaultLiteral;
                    }
                    else
                    {
                        missingValue = $"default({parameterFqn})";
                        declaredDefaultDiffers = parameter.HasExplicitDefaultValue && !IsDefaultConstant(parameter.ExplicitDefaultValue);
                        omitArgument = string.Empty;
                        omittedAt = $"default({parameter.Type.ToDisplayString()})";
                    }

                    if (declaredDefaultDiffers)
                    {
                        diagnostics.Add(Diagnostic.Create(
                            Diagnostics.ConstructorDefaultDiffersFromOmitDefault,
                            parameter.Locations.FirstOrDefault(),
                            typeSymbol.Name,
                            parameter.Name,
                            parameter.ExplicitDefaultValue == null ? "null" : FormatConstant(parameter.ExplicitDefaultValue),
                            matched.Name,
                            omitArgument,
                            omittedAt));
                    }
                }
                else if (parameter.HasExplicitDefaultValue && parameter.ExplicitDefaultValue != null)
                {
                    missingValue = $"({parameterFqn})({FormatConstant(parameter.ExplicitDefaultValue)})";
                }
                else
                {
                    missingValue = $"default({parameterFqn})";
                }

                output.Add(new ConstructorParameterModel
                {
                    Name = parameter.Name,
                    TypeFullName = parameterFqn,
                    PropertyName = matched?.Name ?? string.Empty,
                    MissingValueExpression = missingValue,
                });
            }

            return output;
        }

        /// <summary>
        /// The property a constructor parameter fills: the same name, preferring an exact match over one that differs only by case
        /// </summary>
        private static PropertyModel FindMatchingProperty (List<PropertyModel> properties, string parameterName)
        {
            PropertyModel caseInsensitiveMatch = null;
            foreach (PropertyModel property in properties)
            {
                if (property.Name == parameterName)
                {
                    return property;
                }

                if (caseInsensitiveMatch == null && string.Equals(property.Name, parameterName, StringComparison.OrdinalIgnoreCase))
                {
                    caseInsensitiveMatch = property;
                }
            }

            return caseInsensitiveMatch;
        }

        private static object GetExplicitOmitValue (ISymbol memberSymbol)
        {
            AttributeData omitAttr = memberSymbol.GetAttributes().FirstOrDefault(a => SameAttribute(a, AttributeNames.kOmitIfDefault));
            return omitAttr != null && omitAttr.ConstructorArguments.Length > 0 ? omitAttr.ConstructorArguments[0].Value : null;
        }

        /// <summary>
        /// Whether two constant values end up different once they are the parameter's type. Numbers are compared as that type (an
        /// int 5 and a long 5 are the same, as are 0.1 and 0.1f for a float), and an enum as its stored number.
        /// </summary>
        private static bool DefaultsDiffer (object omitValue, object declaredDefault, ITypeSymbol parameterType)
        {
            if (omitValue == null || declaredDefault == null)
            {
                return (omitValue == null) != (declaredDefault == null);
            }

            if (!IsNumberValue(omitValue) || !IsNumberValue(declaredDefault))
            {
                return !omitValue.Equals(declaredDefault);
            }

            ITypeSymbol target = parameterType;
            if (target is INamedTypeSymbol named && named.ConstructedFrom?.SpecialType == SpecialType.System_Nullable_T)
            {
                target = named.TypeArguments[0];
            }

            switch (target.SpecialType)
            {
                case SpecialType.System_Single:
                    return !((float)Convert.ToDouble(omitValue, CultureInfo.InvariantCulture)).Equals((float)Convert.ToDouble(declaredDefault, CultureInfo.InvariantCulture));
                case SpecialType.System_Double:
                    return !Convert.ToDouble(omitValue, CultureInfo.InvariantCulture).Equals(Convert.ToDouble(declaredDefault, CultureInfo.InvariantCulture));
            }

            // Whole numbers and decimals compare exactly as decimal, which holds every value either can have
            if (!(omitValue is float || omitValue is double || declaredDefault is float || declaredDefault is double))
            {
                return Convert.ToDecimal(omitValue, CultureInfo.InvariantCulture) != Convert.ToDecimal(declaredDefault, CultureInfo.InvariantCulture);
            }

            return !Convert.ToDouble(omitValue, CultureInfo.InvariantCulture).Equals(Convert.ToDouble(declaredDefault, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Whether a declared parameter default is the type's default, which is what a bare [JsonOmitIfDefault] leaves out
        /// </summary>
        private static bool IsDefaultConstant (object value)
        {
            switch (value)
            {
                case null: return true;
                case bool b: return !b;
                case char c: return c == '\0';
                case float f: return f == 0f;
                case double d: return d == 0d;
            }

            return IsNumberValue(value) && Convert.ToDecimal(value, CultureInfo.InvariantCulture) == 0m;
        }

        private static bool IsNumberValue (object value)
        {
            switch (value)
            {
                case sbyte _:
                case byte _:
                case short _:
                case ushort _:
                case int _:
                case uint _:
                case long _:
                case ulong _:
                case float _:
                case double _:
                case decimal _:
                    return true;
            }

            return false;
        }

        // ===========================[ Member analysis ]===========================
        /// <param name="owningType">The type being analyzed</param>
        /// <param name="propSymbol">The public property</param>
        /// <param name="callingAssembly">The assembly the generated code goes in</param>
        /// <param name="isWrittenAsTheType">Whether this is the property the type's [JsonPropertyAsSelf] names</param>
        /// <param name="diagnostics">Where AJSON002 and AJSON003 go</param>
        private static PropertyModel AnalyzeProperty (
            INamedTypeSymbol owningType,
            IPropertySymbol propSymbol,
            IAssemblySymbol callingAssembly,
            bool isWrittenAsTheType,
            ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            // An accessor only a derived class can call is one the property doesn't have, as far as generated code goes, which is
            //  how the reflection path takes it. Two setters are called through an UnsafeAccessor instead, which can call any: an
            //  init-only one, and the one a [JsonPropertyAsSelf] type is read through, which reflection sets however it is declared.
            IMethodSymbol setter = propSymbol.SetMethod;
            bool canCallSetter = CanGeneratedCodeCall(setter, callingAssembly);
            bool hasSetter = canCallSetter
                || (setter != null && setter.DeclaredAccessibility != Accessibility.Private && (setter.IsInitOnly || isWrittenAsTheType));
            bool isSetThroughAccessor = hasSetter && (setter.IsInitOnly || !canCallSetter);
            return AnalyzeMember(
                owningType,
                propSymbol,
                propSymbol.Type,
                CanGeneratedCodeCall(propSymbol.GetMethod, callingAssembly),
                hasSetter,
                isSetThroughAccessor,
                isSetThroughAccessor && canCallSetter,
                setter?.ContainingType ?? propSymbol.ContainingType,
                setter?.MetadataName ?? string.Empty,
                isSetThroughAccessor
                    ? AnalyzeGenericDeclarer(propSymbol.ContainingType, new[] { propSymbol.OriginalDefinition.Type })
                    : null,
                diagnostics
            );
        }

        private static bool CanGeneratedCodeCall (IMethodSymbol accessor, IAssemblySymbol callingAssembly)
        {
            switch (accessor?.DeclaredAccessibility)
            {
                case Accessibility.Public:
                    return true;

                // The internal half counts in the assembly that declares it, and in one it names with InternalsVisibleTo
                case Accessibility.Internal:
                case Accessibility.ProtectedOrInternal:
                    return IsInternalReachableFrom(accessor.ContainingAssembly, callingAssembly);

                default:
                    return false;
            }
        }

        private static PropertyModel AnalyzeField (
            INamedTypeSymbol owningType,
            IFieldSymbol fieldSymbol,
            ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            // A field can always be read, and set unless it is readonly, since only its own type's constructor can set one of
            //  those. Generated code reads and assigns a field with the same syntax as a property, so it gets the same model.
            return AnalyzeMember(
                owningType,
                fieldSymbol,
                fieldSymbol.Type,
                hasGetter: true,
                hasSetter: !fieldSymbol.IsReadOnly,
                isSetThroughAccessor: false,
                canBeSetInInitializer: false,
                setterDeclaringType: fieldSymbol.ContainingType,
                setterName: string.Empty,
                genericSetter: null,
                diagnostics: diagnostics
            );
        }

        /// <param name="owningType">The type being analyzed</param>
        /// <param name="memberSymbol">The public property or field</param>
        /// <param name="declaredType">The member's type</param>
        /// <param name="hasGetter">Whether generated code can read it</param>
        /// <param name="hasSetter">Whether generated code can set it, init-only included</param>
        /// <param name="isSetThroughAccessor">Whether it can only be set through an UnsafeAccessor for its setter</param>
        /// <param name="canBeSetInInitializer">Whether an object initializer in generated code can set it all the same</param>
        /// <param name="setterDeclaringType">The type that declares the setter, which an UnsafeAccessor for it takes as its target</param>
        /// <param name="setterName">The setter's metadata name, for the UnsafeAccessor</param>
        /// <param name="genericSetter">How to declare the UnsafeAccessor when the setter's type is generic, null otherwise</param>
        /// <param name="diagnostics">Where AJSON002 and AJSON003 go</param>
        private static PropertyModel AnalyzeMember (
            INamedTypeSymbol owningType,
            ISymbol memberSymbol,
            ITypeSymbol declaredType,
            bool hasGetter,
            bool hasSetter,
            bool isSetThroughAccessor,
            bool canBeSetInInitializer,
            ITypeSymbol setterDeclaringType,
            string setterName,
            GenericDeclarerModel genericSetter,
            ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            string jsonKey = memberSymbol.Name;
            AttributeData aliasAttr = memberSymbol.GetAttributes().FirstOrDefault(
                a => SameAttribute(a, AttributeNames.kPropertyAlias)
            );
            if (aliasAttr != null && aliasAttr.ConstructorArguments.Length > 0)
            {
                string aliasValue = aliasAttr.ConstructorArguments[0].Value as string;
                if (!string.IsNullOrEmpty(aliasValue))
                {
                    jsonKey = aliasValue;
                }
            }

            // Nullable<T> unwrap.
            ITypeSymbol underlying = declaredType;
            bool isNullableValueType = false;
            if (declaredType is INamedTypeSymbol named
                && named.IsGenericType
                && named.ConstructedFrom?.SpecialType == SpecialType.System_Nullable_T)
            {
                underlying = named.TypeArguments[0];
                isNullableValueType = true;
            }

            string typeFqn = ToFullyQualified(declaredType);
            string underlyingFqn = ToFullyQualified(underlying);

            // [JsonRuntimeTypeEval] short-circuits the kind decision.
            AttributeData runtimeAttr = memberSymbol.GetAttributes().FirstOrDefault(
                a => SameAttribute(a, AttributeNames.kRuntimeTypeEval)
            );

            ePropertyKind kind;
            string elementFqn = string.Empty;
            string dictKeyFqn = string.Empty;
            string dictValueFqn = string.Empty;
            string dictToBuildFqn = string.Empty;
            string runtimeFlagLiteral = string.Empty;

            if (runtimeAttr != null)
            {
                kind = ePropertyKind.RuntimeTypeEval;
                runtimeFlagLiteral = ResolveRuntimeFlagLiteral(runtimeAttr);
            }
            else
            {
                kind = ClassifyType(underlying, out elementFqn, out dictKeyFqn, out dictValueFqn, out dictToBuildFqn);
                if (kind == ePropertyKind.Unsupported)
                {
                    diagnostics.Add(Diagnostic.Create(
                        Diagnostics.UnsupportedPropertyType,
                        memberSymbol.Locations.FirstOrDefault(),
                        owningType.Name,
                        memberSymbol.Name,
                        underlying.ToDisplayString()));
                }
            }

            // [JsonOmitIfDefault] capture + AJSON003 (type mismatch on the explicit value).
            bool hasOmit = false;
            bool hasExplicitOmit = false;
            string explicitLiteral = string.Empty;
            AttributeData omitAttr = memberSymbol.GetAttributes().FirstOrDefault(
                a => SameAttribute(a, AttributeNames.kOmitIfDefault)
            );
            if (omitAttr != null)
            {
                hasOmit = true;
                if (omitAttr.ConstructorArguments.Length > 0)
                {
                    TypedConstant arg = omitAttr.ConstructorArguments[0];
                    if (arg.Kind != TypedConstantKind.Error && arg.Value != null)
                    {
                        hasExplicitOmit = true;
                        explicitLiteral = ToLiteralExpression(arg, underlying);

                        // AJSON003 - the literal must be assignable to the property's type. Enums
                        // are stored as their underlying integer; coerce the comparison to the
                        // enum type via Enum.ToObject in the emitted check, but still verify the
                        // attribute argument is the same enum or its underlying numeric type.
                        if (!IsCompatibleExplicitDefault(arg, underlying))
                        {
                            diagnostics.Add(Diagnostic.Create(
                                Diagnostics.OmitIfDefaultTypeMismatch,
                                omitAttr.ApplicationSyntaxReference?.GetSyntax().GetLocation()
                                    ?? memberSymbol.Locations.FirstOrDefault(),
                                owningType.Name,
                                memberSymbol.Name,
                                arg.Type?.ToDisplayString() ?? "<null>",
                                underlying.ToDisplayString()));
                        }
                    }
                }
            }

            // [JsonIncludeReadOnlyInWrite] capture + AJSON009 (a name that isn't there). An attribute argument carries an enum as
            //  its number, and the generator targets netstandard2.0 without a reference to AJut.Core, so it can't name the enum.
            const int kAllowedPropertiesDerivedTypes = 1;
            AttributeData includeAttr = FindIncludeReadOnlyInWrite(memberSymbol);
            List<string> includeNames = new List<string>();
            bool allowsDerivedTypes = false;
            if (includeAttr != null)
            {
                foreach (TypedConstant arg in includeAttr.ConstructorArguments)
                {
                    if (arg.Kind == TypedConstantKind.Array)
                    {
                        foreach (TypedConstant item in arg.Values)
                        {
                            if (item.Value is string name && !string.IsNullOrWhiteSpace(name))
                            {
                                includeNames.Add(name);
                            }
                        }
                    }
                    else if (arg.Kind == TypedConstantKind.Enum && arg.Value is int allowed)
                    {
                        allowsDerivedTypes = allowed == kAllowedPropertiesDerivedTypes;
                    }
                }

                foreach (string includeName in includeNames)
                {
                    string problem = FindReadOnlyIncludeProblem(declaredType, includeName, allowsDerivedTypes);
                    if (problem != null)
                    {
                        diagnostics.Add(Diagnostic.Create(
                            Diagnostics.UnmatchedReadOnlyInclude,
                            includeAttr.ApplicationSyntaxReference?.GetSyntax().GetLocation()
                                ?? memberSymbol.Locations.FirstOrDefault(),
                            owningType.Name,
                            memberSymbol.Name,
                            includeName,
                            problem));
                    }
                }
            }

            return new PropertyModel
            {
                Name = memberSymbol.Name,
                ReachedThroughTypeFullName = IsBehindOneDeclaredAgain(owningType, memberSymbol) ? ToFullyQualified(memberSymbol.ContainingType) : string.Empty,
                JsonKey = jsonKey,
                TypeFullName = typeFqn,
                UnderlyingTypeFullName = underlyingFqn,
                Kind = kind,
                IsNullable = isNullableValueType,
                IsValueType = underlying.IsValueType,
                HasSetter = hasSetter,
                IsSetThroughAccessor = isSetThroughAccessor,
                CanBeSetInInitializer = canBeSetInInitializer,
                DeclaringTypeFullName = ToFullyQualified(setterDeclaringType),
                SetterName = setterName,
                GenericSetter = genericSetter,
                HasGetter = hasGetter,
                IsGetOnlyCollection = hasGetter && !hasSetter && IsCollectionWithAdd(declaredType),
                IsUsuallyQuoted = IsUsuallyQuoted(underlying, kind),
                HasOmitIfDefault = hasOmit,
                HasExplicitOmitDefault = hasExplicitOmit,
                ExplicitOmitDefaultLiteral = explicitLiteral,
                ElementTypeFullName = elementFqn,
                DictionaryKeyTypeFullName = dictKeyFqn,
                DictionaryValueTypeFullName = dictValueFqn,
                DictionaryTypeToBuildFullName = dictToBuildFqn,
                RuntimeTypeEvalFlagLiteral = runtimeFlagLiteral,
                HasIncludeReadOnlyInWrite = includeAttr != null,
                ReadOnlyIncludeNames = includeNames.ToArray(),
                ReadOnlyIncludesAllowDerivedTypes = allowsDerivedTypes,
            };
        }

        // ===========================[ Accessors for members of generic types ]===========================
        /// <summary>
        /// What an accessor for a member of <paramref name="declaringType"/> needs when that type is generic, or is nested in a
        /// generic type. Null otherwise.
        /// </summary>
        /// <param name="declaringType">The type that declares the member, closed</param>
        /// <param name="declaredValueTypes">The types of the values the member takes, from the generic type's own declaration</param>
        private static GenericDeclarerModel AnalyzeGenericDeclarer (INamedTypeSymbol declaringType, IEnumerable<ITypeSymbol> declaredValueTypes)
        {
            List<ITypeParameterSymbol> typeParameters = new List<ITypeParameterSymbol>();
            List<ITypeSymbol> typeArguments = new List<ITypeSymbol>();
            for (INamedTypeSymbol current = declaringType; current != null; current = current.ContainingType)
            {
                // Walked from the inside out, and wanted from the outside in. The parameters come from the definition, since a type
                //  nested in an Outer<string> has copies of its own, which don't match the ones the definition's members name.
                typeParameters.InsertRange(0, current.OriginalDefinition.TypeParameters);
                typeArguments.InsertRange(0, current.TypeArguments);
            }

            if (typeParameters.Count == 0)
            {
                return null;
            }

            return new GenericDeclarerModel
            {
                TypeParameters = string.Join(", ", typeParameters.Select((_, index) => TypeParameterName(index))),
                TypeArguments = string.Join(", ", typeArguments.Select(ToFullyQualified)),
                Constraints = string.Concat(typeParameters.Select((p, index) => DescribeConstraints(p, index, typeParameters))),
                TypeFullName = ToFullyQualified(declaringType.OriginalDefinition, typeParameters),
                ValueTypeFullNames = declaredValueTypes.Select(t => ToFullyQualified(t, typeParameters)).ToArray(),
            };
        }

        /// <summary>
        /// The where clause that repeats a type parameter's constraints, with a space before it, or an empty string when it has none
        /// </summary>
        private static string DescribeConstraints (ITypeParameterSymbol typeParameter, int index, List<ITypeParameterSymbol> typeParameters)
        {
            List<string> constraints = new List<string>();

            // The order C# asks for: one of these first, then types, then new(). An unmanaged type parameter also says it is a
            //  value type, and neither it nor a struct may name new().
            if (typeParameter.HasUnmanagedTypeConstraint)
            {
                constraints.Add("unmanaged");
            }
            else if (typeParameter.HasValueTypeConstraint)
            {
                constraints.Add("struct");
            }
            else if (typeParameter.HasReferenceTypeConstraint)
            {
                constraints.Add("class");
            }
            else if (typeParameter.HasNotNullConstraint)
            {
                constraints.Add("notnull");
            }

            constraints.AddRange(typeParameter.ConstraintTypes.Select(t => ToFullyQualified(t, typeParameters)));
            if (typeParameter.HasConstructorConstraint)
            {
                constraints.Add("new()");
            }

            return constraints.Count == 0 ? string.Empty : $" where {TypeParameterName(index)} : {string.Join(", ", constraints)}";
        }

        private static string TypeParameterName (int index) => $"T{index}";

        // ===========================[ JsonIncludeReadOnlyInWrite ]===========================
        /// <summary>
        /// The member's [JsonIncludeReadOnlyInWrite], or the one on a property it overrides, since the reflection path reads it with
        /// inherit on and an override is where a get-only constant usually lives
        /// </summary>
        private static AttributeData FindIncludeReadOnlyInWrite (ISymbol memberSymbol)
        {
            for (ISymbol current = memberSymbol; current != null; current = (current as IPropertySymbol)?.OverriddenProperty)
            {
                AttributeData found = current.GetAttributes().FirstOrDefault(a => SameAttribute(a, AttributeNames.kIncludeReadOnlyInWrite));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// What's wrong with a [JsonIncludeReadOnlyInWrite] name on a member of <paramref name="declaredType"/>, or null when it
        /// names a member that's there. Each part is looked for on the type the part before it leads to, stepping into a
        /// collection's items and a dictionary's values the way the writer does.
        /// </summary>
        /// <param name="allowsDerivedTypes">
        /// True for eAllowedProperties.DerivedTypes: a name the declared type doesn't have may be on a subtype, which only the
        /// runtime type shows, so it isn't reported
        /// </param>
        private static string FindReadOnlyIncludeProblem (ITypeSymbol declaredType, string path, bool allowsDerivedTypes)
        {
            ITypeSymbol current = declaredType;
            foreach (string rawPart in path.Split('.'))
            {
                string part = rawPart.Trim();
                if (part.Length == 0)
                {
                    break;
                }

                current = ItemTypeOf(UnwrapNullable(current));
                if (IsWrittenAsOneValue(current))
                {
                    return $"'{current.ToDisplayString()}' is written as one value, so it has no members to add";
                }

                ITypeSymbol memberType = FindReadableMemberType(current, part);
                if (memberType == null)
                {
                    return allowsDerivedTypes
                        ? null
                        : $"'{current.ToDisplayString()}' has no public property or field named '{part}' - pass eAllowedProperties.DerivedTypes if it is only on a subtype";
                }

                current = memberType;
            }

            return null;
        }

        /// <summary>
        /// The type of a collection's items or a dictionary's values, through any depth of nesting, or the type itself when it is
        /// neither. A string is not a collection here, since it is written as one value.
        /// </summary>
        private static ITypeSymbol ItemTypeOf (ITypeSymbol type)
        {
            while (true)
            {
                if (type is IArrayTypeSymbol array)
                {
                    type = UnwrapNullable(array.ElementType);
                    continue;
                }

                if (!(type is INamedTypeSymbol named) || named.SpecialType == SpecialType.System_String)
                {
                    return type;
                }

                INamedTypeSymbol dictionary = FindSelfOrInterface(named, "IDictionary`2") ?? FindSelfOrInterface(named, "IReadOnlyDictionary`2");
                if (dictionary != null)
                {
                    type = UnwrapNullable(dictionary.TypeArguments[1]);
                    continue;
                }

                INamedTypeSymbol enumerable = FindSelfOrInterface(named, "IEnumerable`1");
                if (enumerable != null)
                {
                    type = UnwrapNullable(enumerable.TypeArguments[0]);
                    continue;
                }

                return type;
            }
        }

        /// <summary>
        /// <paramref name="type"/> itself or the interface it implements that is made from the System.Collections.Generic type of
        /// that metadata name ("IDictionary`2")
        /// </summary>
        private static INamedTypeSymbol FindSelfOrInterface (INamedTypeSymbol type, string metadataName)
        {
            if (type.IsGenericType && IsGenericCollectionsType(type, metadataName))
            {
                return type;
            }

            return type.AllInterfaces.FirstOrDefault(i => IsGenericCollectionsType(i, metadataName));
        }

        private static ITypeSymbol UnwrapNullable (ITypeSymbol type)
        {
            return (type is INamedTypeSymbol named && named.IsGenericType && named.ConstructedFrom?.SpecialType == SpecialType.System_Nullable_T)
                ? named.TypeArguments[0]
                : type;
        }

        private static bool IsWrittenAsOneValue (ITypeSymbol type)
        {
            return (type.TypeKind == TypeKind.Enum) || IsSimpleSpecialType(type.SpecialType) || IsParsableOfItself(type);
        }

        /// <summary>
        /// The type of the public instance property (with a getter, not an indexer) or field named <paramref name="name"/> on
        /// <paramref name="type"/>, its base types, or for an interface the interfaces it extends; null when there is none
        /// </summary>
        private static ITypeSymbol FindReadableMemberType (ITypeSymbol type, string name)
        {
            IEnumerable<ITypeSymbol> tiers = type.TypeKind == TypeKind.Interface
                ? new[] { type }.Concat(type.AllInterfaces)
                : _BaseChain(type);

            foreach (ITypeSymbol tier in tiers)
            {
                foreach (ISymbol member in tier.GetMembers(name))
                {
                    if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public)
                    {
                        continue;
                    }

                    if (member is IPropertySymbol property && !property.IsIndexer && property.GetMethod != null)
                    {
                        return property.Type;
                    }

                    if (member is IFieldSymbol field && !field.IsConst)
                    {
                        return field.Type;
                    }
                }
            }

            return null;

            static IEnumerable<ITypeSymbol> _BaseChain (ITypeSymbol _type)
            {
                for (ITypeSymbol tier = _type; tier != null; tier = tier.BaseType)
                {
                    yield return tier;
                }
            }
        }

        // ===========================[ Type classification ]===========================
        private static ePropertyKind ClassifyType (
            ITypeSymbol type,
            out string elementFqn,
            out string dictKeyFqn,
            out string dictValueFqn,
            out string dictToBuildFqn)
        {
            elementFqn = string.Empty;
            dictKeyFqn = string.Empty;
            dictValueFqn = string.Empty;
            dictToBuildFqn = string.Empty;

            if (type.TypeKind == TypeKind.Enum)
            {
                return ePropertyKind.Enum;
            }

            if (IsSimpleSpecialType(type.SpecialType))
            {
                return ePropertyKind.SimpleValue;
            }

            if (IsParsableOfItself(type))
            {
                return ePropertyKind.Parsable;
            }

            // Array
            if (type is IArrayTypeSymbol arrType)
            {
                elementFqn = ToFullyQualified(arrType.ElementType);
                return ePropertyKind.Collection;
            }

            // Dictionaries, including a type of its own that derives from one, then other generic collections
            if (type is INamedTypeSymbol named)
            {
                // A member typed as one of the dictionary interfaces is built as the Dictionary the reflection path builds for it
                if ((named.TypeKind == TypeKind.Interface)
                    && (IsGenericCollectionsType(named, "IDictionary`2") || IsGenericCollectionsType(named, "IReadOnlyDictionary`2")))
                {
                    dictKeyFqn = ToFullyQualified(named.TypeArguments[0]);
                    dictValueFqn = ToFullyQualified(named.TypeArguments[1]);
                    dictToBuildFqn = $"global::System.Collections.Generic.Dictionary<{dictKeyFqn}, {dictValueFqn}>";
                    return ePropertyKind.Dictionary;
                }

                INamedTypeSymbol dictIface = FindConstructedInterface(named, "System.Collections.Generic.IDictionary`2");
                if (dictIface != null)
                {
                    dictKeyFqn = ToFullyQualified(dictIface.TypeArguments[0]);
                    dictValueFqn = ToFullyQualified(dictIface.TypeArguments[1]);
                    dictToBuildFqn = CanBeBuiltWithNew(named) ? ToFullyQualified(named) : string.Empty;
                    return ePropertyKind.Dictionary;
                }

                INamedTypeSymbol enumerableIface = named.IsGenericType ? FindConstructedInterface(named, "System.Collections.Generic.IEnumerable`1") : null;
                if (enumerableIface != null)
                {
                    elementFqn = ToFullyQualified(enumerableIface.TypeArguments[0]);
                    return ePropertyKind.Collection;
                }
            }

            // Reference types we know how to recurse into are anything not abstract / interface.
            if (type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct)
            {
                if (type.IsAbstract)
                {
                    return ePropertyKind.Unsupported;
                }
                return ePropertyKind.ComplexReference;
            }

            return ePropertyKind.Unsupported;
        }

        /// <summary>
        /// Whether <paramref name="type"/> is made from the System.Collections.Generic type of that metadata name ("IDictionary`2")
        /// </summary>
        private static bool IsGenericCollectionsType (INamedTypeSymbol type, string metadataName)
        {
            INamedTypeSymbol definition = type.OriginalDefinition;
            return (definition.MetadataName == metadataName)
                && (definition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic");
        }

        /// <summary>
        /// Whether generated code can build <paramref name="type"/> with new(): a struct, or a class that is not abstract and has
        /// a public parameterless constructor. One with required members its constructor doesn't say it sets can't be (CS9040).
        /// </summary>
        private static bool CanBeBuiltWithNew (INamedTypeSymbol type)
        {
            if (type.IsAbstract)
            {
                return false;
            }

            IMethodSymbol parameterless = type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public);
            bool hasConstructor = (type.TypeKind == TypeKind.Struct) || ((type.TypeKind == TypeKind.Class) && parameterless != null);
            return hasConstructor
                && (!HasRequiredMembers(type) || (parameterless != null && HasAttribute(parameterless, AttributeNames.kSetsRequiredMembers)));
        }

        private static bool IsSimpleSpecialType (SpecialType st)
        {
            switch (st)
            {
                case SpecialType.System_String:
                case SpecialType.System_Boolean:
                case SpecialType.System_Char:
                case SpecialType.System_SByte:
                case SpecialType.System_Byte:
                case SpecialType.System_Int16:
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_Decimal:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The same test as the reflection path's parsable fallback: implements IFormattable, and IParsable of itself. There is
        /// no list of known types here: which of these AJson writes as text, and how, is the runtime converter table's call, so
        /// the generator and the reflection path cannot drift apart over it.
        /// </summary>
        private static bool IsParsableOfItself (ITypeSymbol type)
        {
            bool isFormattable = false;
            bool isParsable = false;
            foreach (INamedTypeSymbol implemented in type.AllInterfaces)
            {
                string name = implemented.OriginalDefinition.ToDisplayString();
                if (name == "System.IFormattable")
                {
                    isFormattable = true;
                }
                else if (name == "System.IParsable<TSelf>"
                    && SymbolEqualityComparer.Default.Equals(implemented.TypeArguments[0], type))
                {
                    isParsable = true;
                }
            }

            return isFormattable && isParsable;
        }

        /// <summary>
        /// The same test as the reflection path: any ICollection&lt;T&gt; but an array, which the reader can clear and Add to
        /// </summary>
        private static bool IsCollectionWithAdd (ITypeSymbol type)
        {
            if (type is IArrayTypeSymbol)
            {
                return false;
            }

            return (type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T)
                || type.AllInterfaces.Any(i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T);
        }

        private static bool IsUsuallyQuoted (ITypeSymbol type, ePropertyKind kind)
        {
            if (kind == ePropertyKind.Enum)
            {
                return true;
            }
            if (kind == ePropertyKind.SimpleValue)
            {
                switch (type.SpecialType)
                {
                    case SpecialType.System_String:
                    case SpecialType.System_Char:
                        return true;
                }
                return false;
            }
            return false;
        }

        // ===========================[ Helpers ]===========================
        private static IEnumerable<ISymbol> EnumerateInstanceMembers (INamedTypeSymbol typeSymbol)
        {
            // Walk most-derived first, then bases. Within each tier, the fields and then the
            // properties, each in source order (Roslyn returns members in declaration order). That
            // matches the reflection path for members with no explicit order, where every field's
            // MetadataToken is below every property's. Mirrors TypeMetadataExtensionRegistrar for the
            // attributes-only case; runtime-registered orderings are only honored on the
            // reflection path.
            List<INamedTypeSymbol> chain = new List<INamedTypeSymbol>();
            INamedTypeSymbol current = typeSymbol;
            while (current != null && current.SpecialType != SpecialType.System_Object)
            {
                chain.Add(current);
                current = current.BaseType;
            }

            foreach (INamedTypeSymbol tier in chain)
            {
                ImmutableArray<ISymbol> tierMembers = tier.GetMembers();
                foreach (ISymbol member in tierMembers)
                {
                    // An auto-property's backing field is implicitly declared, and a const is static
                    if (member is IFieldSymbol field && !field.IsStatic && !field.IsConst && !field.IsImplicitlyDeclared)
                    {
                        yield return field;
                    }
                }

                foreach (ISymbol member in tierMembers)
                {
                    if (member is IPropertySymbol prop && !prop.IsStatic)
                    {
                        yield return prop;
                    }
                }
            }
        }

        /// <summary>
        /// Whether a class more derived than the one declaring <paramref name="memberSymbol"/> has another member of its name,
        /// declared with new, so that the name on an <paramref name="owningType"/> means that one
        /// </summary>
        private static bool IsBehindOneDeclaredAgain (INamedTypeSymbol owningType, ISymbol memberSymbol)
        {
            for (INamedTypeSymbol tier = owningType; tier != null && !SymbolEqualityComparer.Default.Equals(tier, memberSymbol.ContainingType); tier = tier.BaseType)
            {
                if (tier.GetMembers(memberSymbol.Name).Any(m => !m.IsOverride && !_IsIgnoredOneOfTheSameType(m)))
                {
                    return true;
                }
            }

            return false;

            // Reflection lists only the derived one when both have the one type, so an ignored one leaves nothing to save there,
            //  while a generated serializer writes its value under the base's. That is left as it has always been.
            bool _IsIgnoredOneOfTheSameType (ISymbol _member)
            {
                return _member is IPropertySymbol _derived
                    && memberSymbol is IPropertySymbol _base
                    && HasAttribute(_derived, AttributeNames.kIgnore)
                    && SymbolEqualityComparer.Default.Equals(_derived.Type, _base.Type);
            }
        }

        /// <summary>
        /// Marks each member that has another in front of it, declared again with new by a more derived class, and whether that
        /// one is saved in its place. The rule is the reflection path's (JsonHelper.MemberSet): it has the same name and json key,
        /// and comes back.
        /// </summary>
        /// <param name="propertyModels">Every member, in member order, which puts the most derived class first</param>
        /// <param name="constructorParameters">What the type's constructor route takes</param>
        /// <param name="readerSetsAnything">Whether the reader can set or fill any member, or only a constructor can</param>
        private static void MarkMembersDeclaredAgain (List<PropertyModel> propertyModels, IReadOnlyList<ConstructorParameterModel> constructorParameters, bool readerSetsAnything)
        {
            for (int index = 1; index < propertyModels.Count; ++index)
            {
                PropertyModel model = propertyModels[index];
                PropertyModel[] inFront = propertyModels.Take(index).Where(p => p.Name == model.Name).ToArray();
                if (model.ReachedThroughTypeFullName.Length > 0 && inFront.Length > 0)
                {
                    propertyModels[index] = model with
                    {
                        IsBehindAnotherMember = true,
                        IsReplacedByOneDeclaredAgain = inFront.Any(p => p.JsonKey == model.JsonKey && _IsSaved(p)),
                    };
                }
            }

            bool _IsSaved (PropertyModel _property)
            {
                return _property.HasGetter
                    && (_property.HasSetter
                        || _property.IsGetOnlyCollection
                        || !readerSetsAnything
                        || (!_property.IsBehindAnotherMember && constructorParameters.Any(p => p.PropertyName == _property.Name)));
            }
        }

        /// <summary>
        /// The type of each public member AJson reads or writes, bases included
        /// </summary>
        public static IEnumerable<ITypeSymbol> EnumerateSerializedMemberTypes (INamedTypeSymbol typeSymbol)
        {
            return EnumerateInstanceMembers(typeSymbol)
                .Where(m => (m.DeclaredAccessibility == Accessibility.Public) && !HasAttribute(m, AttributeNames.kIgnore))
                .Select(m => m is IPropertySymbol property ? property.Type : ((IFieldSymbol)m).Type);
        }

        private static IPropertySymbol[] FindPropertiesInFrontOf (IFieldSymbol field, IPropertySymbol[] properties)
        {
            string name = field.Name.TrimStart('_');
            return Array.FindAll(properties, p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Whether a field behind a property is saved after all, by the reflection path's rule (JsonHelper.ComputeDataMembers): no
        /// property in front of it comes back by itself or is ignored, and the field itself can be read back
        /// </summary>
        private static bool IsSavedInPlaceOfItsProperty (FieldBehindAProperty behind, List<PropertyModel> propertyModels, IReadOnlyList<ConstructorParameterModel> constructorParameters)
        {
            if (behind.Field.IsReadOnly && !IsCollectionWithAdd(behind.Field.Type))
            {
                return false;
            }

            if (behind.PropertiesInFront.Any(p => HasAttribute(p, AttributeNames.kIgnore)))
            {
                return false;
            }

            return !propertyModels.Any(p => behind.PropertiesInFront.Any(f => f.Name == p.Name) && _ComesBackByItself(p));

            bool _ComesBackByItself (PropertyModel _property)
            {
                return _property.HasGetter
                    && (_property.HasSetter || _property.IsGetOnlyCollection || constructorParameters.Any(p => p.PropertyName == _property.Name));
            }
        }

        private static bool HasAttribute (ISymbol symbol, string fullyQualifiedAttrName)
        {
            return symbol.GetAttributes().Any(a => SameAttribute(a, fullyQualifiedAttrName));
        }

        private static bool SameAttribute (AttributeData attribute, string fullyQualifiedAttrName)
        {
            INamedTypeSymbol cls = attribute.AttributeClass;
            if (cls == null)
            {
                return false;
            }
            return cls.ToDisplayString() == fullyQualifiedAttrName;
        }

        private static string ToFullyQualified (ITypeSymbol type)
        {
            return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        }

        /// <summary>
        /// The type's full name, with each of <paramref name="typeParameters"/> in it written as its <see cref="TypeParameterName"/>
        /// </summary>
        private static string ToFullyQualified (ITypeSymbol type, List<ITypeParameterSymbol> typeParameters)
        {
            return string.Concat(type.ToDisplayParts(SymbolDisplayFormat.FullyQualifiedFormat).Select(part =>
            {
                int index = part.Symbol is ITypeParameterSymbol typeParameter
                    ? typeParameters.FindIndex(p => SymbolEqualityComparer.Default.Equals(p, typeParameter))
                    : -1;
                return index < 0 ? part.ToString() : TypeParameterName(index);
            }));
        }

        private static INamedTypeSymbol FindConstructedInterface (INamedTypeSymbol type, string ifaceFqn)
        {
            if (type.ConstructedFrom?.ToDisplayString() == ifaceFqn.Replace("`1", "<>").Replace("`2", "<,>"))
            {
                return type;
            }
            foreach (INamedTypeSymbol iface in type.AllInterfaces)
            {
                INamedTypeSymbol constructed = iface.ConstructedFrom;
                string metadataName = constructed?.MetadataName;
                if (metadataName != null
                    && (metadataName == "IDictionary`2" || metadataName == "IEnumerable`1"))
                {
                    string ns = constructed.ContainingNamespace?.ToDisplayString();
                    if (ns == "System.Collections.Generic"
                        && (constructed.MetadataName == ifaceFqn.Substring(ifaceFqn.LastIndexOf('.') + 1)))
                    {
                        return iface;
                    }
                }
            }
            return null;
        }

        private static string ResolveRuntimeFlagLiteral (AttributeData runtimeAttr)
        {
            if (runtimeAttr.ConstructorArguments.Length == 0)
            {
                return "global::AJut.Text.AJson.eTypeIdInfo.Any";
            }
            TypedConstant arg = runtimeAttr.ConstructorArguments[0];
            if (arg.Kind != TypedConstantKind.Enum)
            {
                return "global::AJut.Text.AJson.eTypeIdInfo.Any";
            }

            // Roslyn stores enum constants as their underlying integer plus the enum type symbol.
            return $"(global::AJut.Text.AJson.eTypeIdInfo){arg.Value}";
        }

        private static string ToLiteralExpression (TypedConstant arg, ITypeSymbol propertyType)
        {
            if (arg.Value == null)
            {
                return "null";
            }

            if (arg.Kind == TypedConstantKind.Enum && propertyType.TypeKind == TypeKind.Enum)
            {
                // Cast the underlying integer back to the property's enum type.
                return $"(global::{propertyType.ToDisplayString()}){arg.Value}";
            }

            return FormatConstant(arg.Value);
        }

        /// <summary>
        /// A constant (an attribute argument, or a parameter's declared default) as C# source
        /// </summary>
        private static string FormatConstant (object value)
        {
            // Numbers are written invariant, since the generator runs inside the build under whatever culture the build machine has
            //  (2.5 is "2,5" in some), and with the suffix of their own type, since a bare fractional literal is a double and does
            //  not convert to a float in the omit check's EqualityComparer<float>.Equals call.
            switch (value)
            {
                case string s: return SymbolDisplay.FormatLiteral(s, quote: true);
                case char c: return SymbolDisplay.FormatLiteral(c, quote: true);
                case bool b: return b ? "true" : "false";
                case float f: return FormatFloatLiteral(f);
                case double d: return FormatDoubleLiteral(d);
                case decimal m: return m.ToString(CultureInfo.InvariantCulture) + "M";
                case long l: return l.ToString(CultureInfo.InvariantCulture) + "L";
                case ulong ul: return ul.ToString(CultureInfo.InvariantCulture) + "UL";
                case uint ui: return ui.ToString(CultureInfo.InvariantCulture) + "U";
                case IFormattable formattable: return formattable.ToString(null, CultureInfo.InvariantCulture);
            }

            return value.ToString();
        }

        private static string FormatFloatLiteral (float value)
        {
            if (float.IsNaN(value))
            {
                return "float.NaN";
            }
            if (float.IsInfinity(value))
            {
                return value > 0 ? "float.PositiveInfinity" : "float.NegativeInfinity";
            }

            return value.ToString("R", CultureInfo.InvariantCulture) + "F";
        }

        private static string FormatDoubleLiteral (double value)
        {
            if (double.IsNaN(value))
            {
                return "double.NaN";
            }
            if (double.IsInfinity(value))
            {
                return value > 0 ? "double.PositiveInfinity" : "double.NegativeInfinity";
            }

            return value.ToString("R", CultureInfo.InvariantCulture) + "D";
        }

        private static bool IsCompatibleExplicitDefault (TypedConstant arg, ITypeSymbol propertyType)
        {
            if (arg.Type == null || propertyType == null)
            {
                return true;
            }

            // Enum-typed argument must match the property's enum type (or be its underlying integer).
            if (propertyType.TypeKind == TypeKind.Enum)
            {
                if (arg.Type.TypeKind == TypeKind.Enum)
                {
                    return SymbolEqualityComparer.Default.Equals(arg.Type, propertyType);
                }
                INamedTypeSymbol underlying = (propertyType as INamedTypeSymbol)?.EnumUnderlyingType;
                if (underlying != null)
                {
                    return SymbolEqualityComparer.Default.Equals(arg.Type, underlying);
                }
                return false;
            }

            if (SymbolEqualityComparer.Default.Equals(arg.Type, propertyType))
            {
                return true;
            }

            // Allow numeric implicit-convertible cases (int default for a long property, etc.).
            if (IsNumericSpecial(propertyType.SpecialType) && IsNumericSpecial(arg.Type.SpecialType))
            {
                return true;
            }

            return false;
        }

        private static bool IsNumericSpecial (SpecialType st)
        {
            switch (st)
            {
                case SpecialType.System_SByte:
                case SpecialType.System_Byte:
                case SpecialType.System_Int16:
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_Decimal:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// A closed generic type's name as an identifier, with a hash of the whole name on the end
        /// </summary>
        private static string MangleGenericName (string fullyQualified)
        {
            // Two reasons for the hash. Box<One.Two> and Box<One_Two> mangle to the same identifier, and two files of the same name
            //  stop the whole generator. And type arguments nest, so the name is cut to a length a file path can hold.
            //
            // It is an FNV-1a hash (http://www.isthe.com/chongo/tech/comp/fnv/), since string.GetHashCode differs from one run to
            //  the next, and a generated file's name shouldn't.
            const int kLongestName = 100;
            const uint kFnvOffsetBasis = 2166136261;
            const uint kFnvPrime = 16777619;

            uint hash = kFnvOffsetBasis;
            foreach (char c in fullyQualified)
            {
                hash = unchecked((hash ^ c) * kFnvPrime);
            }

            string mangled = MangleName(fullyQualified);
            string shortened = mangled.Length > kLongestName ? mangled.Substring(0, kLongestName) : mangled;
            return $"{shortened}_{hash.ToString("x8", CultureInfo.InvariantCulture)}";
        }

        private static string MangleName (string fullyQualified)
        {
            // Strip "global::" prefix and replace separators - the result is a legal identifier.
            string trimmed = fullyQualified.StartsWith("global::") ? fullyQualified.Substring("global::".Length) : fullyQualified;
            char[] chars = trimmed.ToCharArray();
            for (int i = 0; i < chars.Length; ++i)
            {
                char c = chars[i];
                if (!(char.IsLetterOrDigit(c) || c == '_'))
                {
                    chars[i] = '_';
                }
            }
            return new string(chars);
        }

        // ===========================[ Subclasses/structs ]===========================
        /// <summary>
        /// A public field with a property of the same name in front of it
        /// </summary>
        /// <param name="Field">The field</param>
        /// <param name="PropertiesInFront">Every property of its name, a base's included</param>
        /// <param name="ModelIndex">Where its model goes among the other members' if it is saved, to keep the member order</param>
        private sealed record FieldBehindAProperty (IFieldSymbol Field, IPropertySymbol[] PropertiesInFront, int ModelIndex);
    }
}
