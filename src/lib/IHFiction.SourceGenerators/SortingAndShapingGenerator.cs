using System.Collections.Immutable;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace IHFiction.SourceGenerators;

[Generator]
public sealed class SortingAndShapingGenerator : IIncrementalGenerator
{
    private const string ShapesTypeAttributeMetadataMask = "IHFiction.SharedKernel.DataShaping.ShapesTypeAttribute";
    private const string SortableAttributeFullName = "IHFiction.SharedKernel.Sorting.SortableAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<ImmutableArray<DiscoveredTypeMetadata>> candidates = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsCandidateTypeDeclaration(node),
                transform: static (ctx, _) => InspectTypeDeclaration(ctx))
            .Where(static info => info is not null)
            .Select(static (info, _) => info!)
            .Collect();

        context.RegisterImplementationSourceOutput(candidates, static (spc, items) => Execute(spc, items));
    }

    private static bool IsCandidateTypeDeclaration(SyntaxNode node)
    {
        return node is TypeDeclarationSyntax and (ClassDeclarationSyntax or RecordDeclarationSyntax or StructDeclarationSyntax);
    }

    private static DiscoveredTypeMetadata? InspectTypeDeclaration(GeneratorSyntaxContext context)
    {
        TypeDeclarationSyntax typeDeclaration = (TypeDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(typeDeclaration) is not INamedTypeSymbol typeSymbol)
        {
            return null;
        }

        if (typeSymbol.IsAbstract || typeSymbol.TypeKind == TypeKind.Interface || typeSymbol.IsGenericType)
        {
            return null;
        }

        string? containingNamespace = typeSymbol.ContainingNamespace?.ToDisplayString();
        if (containingNamespace is null || !containingNamespace.StartsWith("IHFiction.FictionApi", StringComparison.Ordinal))
        {
            return null;
        }

        List<ShapedTypeInfo> shapedTargets = ExtractShapedTargetTypes(typeSymbol);
        List<SortablePropertyInfo> sortableMappings = ExtractSortableMappings(typeSymbol);

        if (shapedTargets.Count == 0 && sortableMappings.Count == 0)
        {
            return null;
        }

        string? sortableOwnerTypeName = sortableMappings.Count > 0
            ? typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            : null;

        return new DiscoveredTypeMetadata(
            [.. shapedTargets],
            sortableOwnerTypeName,
            [.. sortableMappings]);
    }

    private static List<ShapedTypeInfo> ExtractShapedTargetTypes(INamedTypeSymbol typeSymbol)
    {
        List<ShapedTypeInfo> results = [];

        foreach (ISymbol member in typeSymbol.GetMembers())
        {
            foreach (AttributeData attribute in member.GetAttributes())
            {
                INamedTypeSymbol? targetType = TryGetShapedTargetType(attribute);
                if (targetType is not null)
                {
                    results.Add(BuildShapedTypeInfo(targetType));
                }
            }
        }

        foreach (IMethodSymbol ctor in typeSymbol.InstanceConstructors)
        {
            foreach (IParameterSymbol param in ctor.Parameters)
            {
                foreach (AttributeData attribute in param.GetAttributes())
                {
                    INamedTypeSymbol? targetType = TryGetShapedTargetType(attribute);
                    if (targetType is not null)
                    {
                        results.Add(BuildShapedTypeInfo(targetType));
                    }
                }
            }
        }

        return results;
    }

    private static INamedTypeSymbol? TryGetShapedTargetType(AttributeData attribute)
    {
        INamedTypeSymbol? attrClass = attribute.AttributeClass;
        if (attrClass is null)
        {
            return null;
        }

        string display = attrClass.OriginalDefinition.ToDisplayString();
        return display.StartsWith(ShapesTypeAttributeMetadataMask, StringComparison.Ordinal)
            ? GetShapedTargetType(attrClass, attribute)
            : null;
    }

    private static INamedTypeSymbol? GetShapedTargetType(INamedTypeSymbol attrClass, AttributeData attribute)
    {
        return attrClass.IsGenericType && attrClass.TypeArguments.Length == 1 && attrClass.TypeArguments[0] is INamedTypeSymbol genericTarget
            ? genericTarget
            : GetConstructorTargetType(attribute);
    }


    private static INamedTypeSymbol? GetConstructorTargetType(AttributeData attribute)
    {
        return attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol typeofTarget
            ? typeofTarget
            : null;
    }

    private static ShapedTypeInfo BuildShapedTypeInfo(INamedTypeSymbol targetType)
    {
        string fullName = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        ImmutableArray<string> properties = [.. GetPublicInstanceProperties(targetType)
            .Select(static p => p.Name)
            .Distinct(StringComparer.Ordinal)];

        return new ShapedTypeInfo(fullName, properties);
    }

    private static IEnumerable<IPropertySymbol> GetPublicInstanceProperties(INamedTypeSymbol typeSymbol)
    {
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        INamedTypeSymbol? current = typeSymbol;

        while (current is not null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (IPropertySymbol member in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (member.DeclaredAccessibility == Accessibility.Public &&
                    !member.IsStatic &&
                    !member.IsIndexer &&
                    member.GetMethod is not null &&
                    seen.Add(member.Name))
                {
                    yield return member;
                }
            }

            current = current.BaseType;
        }
    }

    private static List<SortablePropertyInfo> ExtractSortableMappings(INamedTypeSymbol typeSymbol)
    {
        List<SortablePropertyInfo> mappings = [];
        HashSet<string> seenFields = [with(StringComparer.OrdinalIgnoreCase)];

        // 1. Check public instance properties for [Sortable]
        foreach (IPropertySymbol prop in typeSymbol.GetMembers().OfType<IPropertySymbol>())
        {
            if (prop.DeclaredAccessibility != Accessibility.Public || prop.IsStatic)
            {
                continue;
            }

            AttributeData? sortableAttr = prop.GetAttributes().FirstOrDefault(IsSortableAttribute);
            if (sortableAttr is not null && seenFields.Add(prop.Name))
            {
                mappings.Add(ParseSortableAttribute(prop.Name, sortableAttr));
            }
        }

        // 2. Check record primary constructor parameters for [Sortable] (in case [Sortable] was applied without `property:`)
        foreach (IMethodSymbol ctor in typeSymbol.InstanceConstructors)
        {
            foreach (IParameterSymbol param in ctor.Parameters)
            {
                AttributeData? sortableAttr = param.GetAttributes().FirstOrDefault(IsSortableAttribute);
                if (sortableAttr is not null && seenFields.Add(param.Name))
                {
                    mappings.Add(ParseSortableAttribute(param.Name, sortableAttr));
                }
            }
        }

        return mappings;
    }

    private static bool IsSortableAttribute(AttributeData attribute)
    {
        return attribute.AttributeClass?.ToDisplayString() == SortableAttributeFullName;
    }

    private static SortablePropertyInfo ParseSortableAttribute(string memberName, AttributeData attribute)
    {
        string? targetProperty = null;
        bool reverse = false;

        if (attribute.ConstructorArguments.Length >= 1 && attribute.ConstructorArguments[0].Value is string ctorTarget && !string.IsNullOrWhiteSpace(ctorTarget))
        {
            targetProperty = ctorTarget;
        }

        if (attribute.ConstructorArguments.Length >= 2 && attribute.ConstructorArguments[1].Value is bool ctorReverse)
        {
            reverse = ctorReverse;
        }

        foreach (KeyValuePair<string, TypedConstant> namedArg in attribute.NamedArguments)
        {
            if (namedArg.Key == "TargetProperty" && namedArg.Value.Value is string namedTarget && !string.IsNullOrWhiteSpace(namedTarget))
            {
                targetProperty = namedTarget;
            }
            else if (namedArg.Key == "Reverse" && namedArg.Value.Value is bool namedReverse)
            {
                reverse = namedReverse;
            }
        }

        return new SortablePropertyInfo(
            SortField: memberName,
            PropertyName: targetProperty ?? memberName,
            Reverse: reverse);
    }

    private static void Execute(SourceProductionContext context, ImmutableArray<DiscoveredTypeMetadata> discovered)
    {
        if (discovered.IsEmpty)
        {
            return;
        }

        List<ShapedTypeInfo> shapedTypes = [.. discovered
            .SelectMany(static d => d.ShapedTypes)
            .GroupBy(static s => s.FullTypeName, StringComparer.Ordinal)
            .Select(static g => g.First())
            .OrderBy(static s => s.FullTypeName, StringComparer.Ordinal)];

        List<DiscoveredTypeMetadata> sortableTypes = [.. discovered
            .Where(static d => d.SortableOwnerTypeName is not null && !d.SortableProperties.IsEmpty)
            .GroupBy(static d => d.SortableOwnerTypeName, StringComparer.Ordinal)
            .Select(static g => g.First())
            .OrderBy(static d => d.SortableOwnerTypeName, StringComparer.Ordinal)];

        if (shapedTypes.Count == 0 && sortableTypes.Count == 0)
        {
            return;
        }

        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Runtime.CompilerServices;");
        sb.AppendLine("using IHFiction.SharedKernel.DataShaping;");
        sb.AppendLine("using IHFiction.SharedKernel.Sorting;");
        sb.AppendLine();
        sb.AppendLine("namespace IHFiction.FictionApi.Generated;");
        sb.AppendLine();
        sb.AppendLine("internal static class SortingAndShapingInitializer");
        sb.AppendLine("{");
        sb.AppendLine("    [ModuleInitializer]");
        sb.AppendLine("    internal static void Initialize()");
        sb.AppendLine("    {");

        foreach (ShapedTypeInfo shaped in shapedTypes)
        {
            string propsLiteral = string.Join(", ", shaped.PropertyNames.Select(static p => $"\"{p}\""));
            sb.AppendLine($"        DataShapingService.RegisterShaper<{shaped.FullTypeName}>(");
            sb.AppendLine($"            new string[] {{ {propsLiteral} }},");
            sb.AppendLine("            static (source, activeFields, target) =>");
            sb.AppendLine("            {");

            foreach (string prop in shaped.PropertyNames)
            {
                sb.AppendLine($"                if (activeFields is null || activeFields.Contains(\"{prop}\"))");
                sb.AppendLine("                {");
                sb.AppendLine($"                    target[\"{prop}\"] = source.{prop};");
                sb.AppendLine("                }");
            }

            sb.AppendLine("            });");
            sb.AppendLine();
        }

        foreach (DiscoveredTypeMetadata sortable in sortableTypes)
        {
            sb.AppendLine($"        SortMappingRegistry.Register<{sortable.SortableOwnerTypeName}>(");
            sb.AppendLine("            new SortMapping[]");
            sb.AppendLine("            {");

            foreach (SortablePropertyInfo mapping in sortable.SortableProperties)
            {
                string reverseLiteral = mapping.Reverse ? "true" : "false";
                sb.AppendLine($"                new SortMapping(\"{mapping.SortField}\", \"{mapping.PropertyName}\", {reverseLiteral}),");
            }

            sb.AppendLine("            });");
            sb.AppendLine();
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");

        context.AddSource("SortingAndShapingRegistration.g.cs", sb.ToString());
    }

    private sealed record DiscoveredTypeMetadata(
        ImmutableArray<ShapedTypeInfo> ShapedTypes,
        string? SortableOwnerTypeName,
        ImmutableArray<SortablePropertyInfo> SortableProperties);

    private sealed record ShapedTypeInfo(
        string FullTypeName,
        ImmutableArray<string> PropertyNames);

    private sealed record SortablePropertyInfo(
        string SortField,
        string PropertyName,
        bool Reverse);
}
