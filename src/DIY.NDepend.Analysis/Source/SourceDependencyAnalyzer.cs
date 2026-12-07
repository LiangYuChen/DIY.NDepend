using DIY.NDepend.Analysis.Discovery;
using DIY.NDepend.Core.CodeModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DIY.NDepend.Analysis.Source;

internal static class SourceDependencyAnalyzer
{
    private static readonly Lazy<MetadataReference[]> RuntimeReferences = new(() =>
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .ToArray());

    public static void Analyze(
        IReadOnlyList<DiscoveredProject> projects,
        IReadOnlyDictionary<string, AssemblyModel> projectAssemblies,
        IReadOnlyDictionary<string, List<SourceFileAnalysisResult>> sourceProjects,
        CancellationToken ct)
    {
        if (sourceProjects.Count == 0) return;

        var projectsByPath = projects.ToDictionary(p => p.ProjectFilePath, StringComparer.OrdinalIgnoreCase);
        var compilations = new Dictionary<string, CSharpCompilation>(StringComparer.OrdinalIgnoreCase);
        var references = new Dictionary<string, MetadataReference>(StringComparer.OrdinalIgnoreCase);
        var activeProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var typesByAssembly = projectAssemblies.Values.GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key,
                g => g.SelectMany(a => a.NamespacesList).SelectMany(n => n.TypesList)
                    .ToLookup(t => t.FullName, StringComparer.Ordinal),
                StringComparer.OrdinalIgnoreCase);

        CSharpCompilation GetCompilation(string path)
        {
            ct.ThrowIfCancellationRequested();
            if (compilations.TryGetValue(path, out var existing)) return existing;

            activeProjects.Add(path);
            var project = projectsByPath[path];
            var projectReferences = new List<MetadataReference>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { path };
            var pending = new Stack<string>(project.ProjectReferences);
            while (pending.TryPop(out var dependency))
            {
                if (!seenPaths.Add(dependency) || activeProjects.Contains(dependency) ||
                    !projectAssemblies.TryGetValue(dependency, out var referencedAssembly)) continue;

                if (!references.TryGetValue(dependency, out var reference))
                {
                    reference = sourceProjects.ContainsKey(dependency)
                        ? GetCompilation(dependency).ToMetadataReference()
                        : MetadataReference.CreateFromFile(referencedAssembly.FilePath);
                    references[dependency] = reference;
                }
                projectReferences.Add(reference);
                foreach (var transitive in projectsByPath[dependency].ProjectReferences)
                {
                    pending.Push(transitive);
                }
            }

            var trees = sourceProjects[path].Select(f => f.SyntaxTree).OfType<SyntaxTree>();
            var compilation = CSharpCompilation.Create(projectAssemblies[path].Name, trees,
                RuntimeReferences.Value.Concat(projectReferences),
                new CSharpCompilationOptions(project.OutputType.Equals("Library", StringComparison.OrdinalIgnoreCase)
                    ? OutputKind.DynamicallyLinkedLibrary : OutputKind.ConsoleApplication));
            compilations.Add(path, compilation);
            activeProjects.Remove(path);
            return compilation;
        }

        foreach (var path in sourceProjects.Keys)
        {
            var assembly = projectAssemblies[path];
            foreach (var reference in projectsByPath[path].ProjectReferences)
            {
                if (projectAssemblies.TryGetValue(reference, out var referencedAssembly))
                {
                    assembly.RawReferencedAssemblyNames.Add(referencedAssembly.Name);
                }
            }

            var compilation = GetCompilation(path);
            var ownTypes = assembly.NamespacesList.SelectMany(n => n.TypesList)
                .ToDictionary(t => t.FullName, StringComparer.Ordinal);
            foreach (var tree in compilation.SyntaxTrees)
            {
                ct.ThrowIfCancellationRequested();
                var model = compilation.GetSemanticModel(tree);
                var root = tree.GetRoot(ct);
                foreach (var declaration in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                {
                    var symbol = model.GetDeclaredSymbol(declaration, ct);
                    if (symbol is null || !ownTypes.TryGetValue(GetTypeName(symbol), out var owner)) continue;
                    var members = declaration.DescendantNodes(node => node == declaration || node is not BaseTypeDeclarationSyntax);
                    AddDependencies(model, members, owner, typesByAssembly, ct);
                }

                if (ownTypes.TryGetValue("Program", out var program) && root is CompilationUnitSyntax unit)
                {
                    foreach (var statement in unit.Members.OfType<GlobalStatementSyntax>())
                    {
                        AddDependencies(model, statement.DescendantNodes(), program, typesByAssembly, ct);
                    }
                }
            }
        }
    }

    private static void AddDependencies(SemanticModel model, IEnumerable<SyntaxNode> nodes, TypeModel owner,
        IReadOnlyDictionary<string, ILookup<string, TypeModel>> typesByAssembly, CancellationToken ct)
    {
        foreach (var name in nodes.OfType<SimpleNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(name, ct).Symbol;
            var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            if (type is null || type.TypeKind == TypeKind.Error ||
                !typesByAssembly.TryGetValue(type.ContainingAssembly.Name, out var types)) continue;

            // Skip ambiguous model identities instead of attributing the usage to an arbitrary type.
            var candidates = types[GetTypeName(type)].Take(2).ToArray();
            if (candidates.Length == 1 && !ReferenceEquals(candidates[0], owner))
            {
                owner.SourceTypeDependencies.Add(candidates[0]);
            }
        }
    }

    private static string GetTypeName(INamedTypeSymbol type)
    {
        if (type.ContainingType is { } outer) return $"{GetTypeName(outer)}.{type.MetadataName}";
        return type.ContainingNamespace.IsGlobalNamespace
            ? type.MetadataName
            : $"{type.ContainingNamespace}.{type.MetadataName}";
    }
}
