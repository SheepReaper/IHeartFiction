using System.Collections.Immutable;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace IHFiction.SourceGenerators;

[Generator]
public class EndpointRegistrationGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Find all classes that implement IEndpoint
        IncrementalValueProvider<ImmutableArray<ClassInfo>> endpointClasses = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (s, _) => IsClassDeclaration(s),
                transform: static (ctx, _) => GetClassDeclaration(ctx))
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .Collect();

        // Find all classes that implement IUseCase
        IncrementalValueProvider<ImmutableArray<UseCaseInfo>> useCaseClasses = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (s, _) => IsClassDeclaration(s),
                transform: static (ctx, _) => GetUseCaseDeclaration(ctx))
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .Collect();

        // Combine both collections and generate the registration code
        IncrementalValueProvider<(ImmutableArray<ClassInfo> Endpoints, ImmutableArray<UseCaseInfo> UseCases)> combined = endpointClasses
            .Combine(useCaseClasses)
            .Select(static (x, _) => (Endpoints: x.Left, UseCases: x.Right));

        context.RegisterImplementationSourceOutput(combined, static (spc, source) => Execute(spc, source.Endpoints, source.UseCases));
    }

    private static bool IsClassDeclaration(SyntaxNode node)
    {
        // Be very specific - only look for nested classes named "Endpoint" or top-level classes with interfaces
        if (node is not ClassDeclarationSyntax { BaseList: not null } cls)
        {
            return false;
        }

        // Check if it's a nested class named "Endpoint" (our endpoint pattern)

        if (cls.Identifier.ValueText == "Endpoint" && cls.Parent is ClassDeclarationSyntax)
        {

            return true;
        }

        // Check if it's a top-level class that might implement IUseCase

        return cls.Parent is not ClassDeclarationSyntax;
    }

    private static ClassInfo? GetClassDeclaration(GeneratorSyntaxContext context)
    {
        ClassDeclarationSyntax classDeclaration = (ClassDeclarationSyntax)context.Node;

        if (classDeclaration.BaseList is null)
        {
            return null;
        }


        SemanticModel semanticModel = context.SemanticModel;
        INamedTypeSymbol? classSymbol = semanticModel.GetDeclaredSymbol(classDeclaration) as INamedTypeSymbol;

        if (classSymbol is null)
        {
            return null;
        }

        // Skip abstract or interface classes

        if (classSymbol.IsAbstract || classSymbol.TypeKind == TypeKind.Interface)
        {
            return null;
        }

        // Only process classes in the IHFiction.FictionApi namespace

        string? containingNamespace = classSymbol.ContainingNamespace?.ToDisplayString();
        if (containingNamespace is null || !containingNamespace.StartsWith("IHFiction.FictionApi", StringComparison.Ordinal))
        {
            return null;
        }

        // Check if it implements IEndpoint

        bool implementsIEndpoint = classSymbol.AllInterfaces
            .Any(static i => i.Name == "IEndpoint" && i.ContainingNamespace?.ToDisplayString() == "IHFiction.FictionApi.Infrastructure");

        if (!implementsIEndpoint)
        {

            return null;
        }

        // Ensure this is a nested class named "Endpoint"

        return classSymbol.Name != "Endpoint" || classSymbol.ContainingType is null
            ? null
            : new ClassInfo(
            classSymbol.Name,
            classSymbol.ToDisplayString(),
            containingNamespace
        );
    }

    private static UseCaseInfo? GetUseCaseDeclaration(GeneratorSyntaxContext context)
    {
        ClassDeclarationSyntax classDeclaration = (ClassDeclarationSyntax)context.Node;

        if (classDeclaration.BaseList is null)
        {
            return null;
        }


        SemanticModel semanticModel = context.SemanticModel;
        INamedTypeSymbol? classSymbol = semanticModel.GetDeclaredSymbol(classDeclaration) as INamedTypeSymbol;

        if (classSymbol is null)
        {
            return null;
        }

        // Skip abstract or interface classes

        if (classSymbol.IsAbstract || classSymbol.TypeKind == TypeKind.Interface)
        {
            return null;
        }

        // Only process classes in the IHFiction.FictionApi namespace

        string? containingNamespace = classSymbol.ContainingNamespace?.ToDisplayString();
        if (containingNamespace is null || !containingNamespace.StartsWith("IHFiction.FictionApi", StringComparison.Ordinal))
        {
            return null;
        }

        // Check if it implements IUseCase

        bool implementsIUseCase = classSymbol.AllInterfaces
            .Any(static i => i.Name == "IUseCase" && i.ContainingNamespace?.ToDisplayString() == "IHFiction.FictionApi.Infrastructure");

        if (!implementsIUseCase)
        {

            return null;
        }

        // Skip nested classes (UseCase classes should be top-level)

        return classSymbol.ContainingType is not null
            ? null
            : new UseCaseInfo(
            classSymbol.Name,
            classSymbol.ToDisplayString(),
            containingNamespace
        );
    }

    private static void Execute(SourceProductionContext context, ImmutableArray<ClassInfo> endpoints, ImmutableArray<UseCaseInfo> useCases)
    {
        if (endpoints.IsEmpty && useCases.IsEmpty)
        {
            return;
        }


        string source = GenerateRegistrationCode(endpoints, useCases);
        context.AddSource("EndpointRegistration.g.cs", source);
    }

    private static string GenerateRegistrationCode(ImmutableArray<ClassInfo> endpoints, ImmutableArray<UseCaseInfo> useCases)
    {
        StringBuilder sb = new();

        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine("using Microsoft.Extensions.DependencyInjection;");
        sb.AppendLine("using Microsoft.Extensions.DependencyInjection.Extensions;");
        sb.AppendLine("using IHFiction.FictionApi.Infrastructure;");
        sb.AppendLine();

        // Add using statements for all namespaces
        IOrderedEnumerable<string> allNamespaces = endpoints.Select(static e => e.Namespace)
            .Concat(useCases.Select(static u => u.Namespace))
            .Where(static ns => !string.IsNullOrEmpty(ns))
            .Distinct()
            .OrderBy(static ns => ns);

        foreach (string ns in allNamespaces)
        {
            sb.AppendLine($"using {ns};");
        }
        sb.AppendLine();

        sb.AppendLine("namespace IHFiction.FictionApi.Extensions;");
        sb.AppendLine();
        sb.AppendLine("internal static partial class EndpointExtensions");
        sb.AppendLine("{");

        // Generate AddEndpoints method
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Registers all endpoint implementations with the dependency injection container.");
        sb.AppendLine("    /// This method is generated at compile-time and is AOT compatible.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <param name=\"services\">The service collection to add endpoints to.</param>");
        sb.AppendLine("    /// <returns>The service collection for method chaining.</returns>");
        sb.AppendLine("    private static partial void AddGeneratedEndpoints(IServiceCollection services)");
        sb.AppendLine("    {");

        foreach (ClassInfo? endpoint in endpoints.OrderBy(static e => e.FullName))
        {
            sb.AppendLine($"        services.TryAddEnumerable(ServiceDescriptor.Transient<IEndpoint, {endpoint.FullName}>());");
        }

        // sb.AppendLine("        return services;");
        sb.AppendLine("    }");
        sb.AppendLine();

        // Generate AddUseCases method
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Registers all use case implementations with the dependency injection container.");
        sb.AppendLine("    /// This method is generated at compile-time and is AOT compatible.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <param name=\"services\">The service collection to add use cases to.</param>");
        sb.AppendLine("    /// <returns>The service collection for method chaining.</returns>");
        sb.AppendLine("    private static partial void AddGeneratedUseCases(IServiceCollection services)");
        sb.AppendLine("    {");

        foreach (UseCaseInfo? useCase in useCases.OrderBy(static u => u.FullName))
        {
            sb.AppendLine($"        services.AddScoped<{useCase.FullName}>();");
        }

        // sb.AppendLine("        return services;");
        sb.AppendLine("    }");

        sb.AppendLine("}");

        return sb.ToString();
    }

    private sealed record ClassInfo(string Name, string FullName, string Namespace);
    private sealed record UseCaseInfo(string Name, string FullName, string Namespace);
}
