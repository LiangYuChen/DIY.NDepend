using DIY.NDepend.Core.CodeModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DIY.NDepend.Analysis.Source;

public sealed class SourceMethodMetrics
{
    public required string TypeFullName { get; init; }
    public required string MethodName { get; init; }
    public int ParameterCount { get; init; }
    public int LogicalLinesOfCode { get; init; }
    public int CommentLines { get; init; }
    public int CyclomaticComplexity { get; init; }
    public int NestingDepth { get; init; }
    public required SourceDecl SourceDecl { get; init; }
    public List<SuppressMessageInfo> SuppressMessages { get; init; } = [];
}

public sealed class SourceTypeMetrics
{
    public required string FullName { get; init; }
    public string NamespaceName { get; init; } = "(global)";
    public int LogicalLinesOfCode { get; init; }
    public int CommentLines { get; init; }
    public required SourceDecl SourceDecl { get; init; }
    public List<SuppressMessageInfo> SuppressMessages { get; init; } = [];
}

public sealed class SourceFileAnalysisResult
{
    public required string FilePath { get; init; }
    internal SyntaxTree? SyntaxTree { get; init; }
    public List<SourceTypeMetrics> Types { get; } = [];
    public List<SourceMethodMetrics> Methods { get; } = [];
    public int TotalLogicalLinesOfCode { get; set; }
    public int TotalCommentLines { get; set; }
}

public static class RoslynSourceAnalyzer
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    public static SourceFileAnalysisResult AnalyzeFile(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var text = File.ReadAllText(fullPath);
        return AnalyzeText(fullPath, text);
    }

    public static SourceFileAnalysisResult AnalyzeText(string filePath, string sourceText)
    {
        var tree = CSharpSyntaxTree.ParseText(sourceText, ParseOptions, path: filePath);
        var root = tree.GetCompilationUnitRoot();

        var result = new SourceFileAnalysisResult { FilePath = filePath, SyntaxTree = tree };
        result.TotalCommentLines = CountCommentLines(root);

        foreach (var typeDecl in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            var typeFullName = GetFullTypeName(typeDecl);
            var span = typeDecl.GetLocation().GetLineSpan();
            var startLine = span.StartLinePosition.Line + 1;
            var endLine = span.EndLinePosition.Line + 1;

            var typeCommentLines = CountCommentLines(typeDecl);
            var typeLoc = CountLogicalLines(typeDecl);
            result.Types.Add(new SourceTypeMetrics
            {
                FullName = typeFullName,
                NamespaceName = GetNamespaceName(typeDecl),
                LogicalLinesOfCode = typeLoc,
                CommentLines = typeCommentLines,
                SourceDecl = new SourceDecl(filePath, startLine, endLine, span.StartLinePosition.Character + 1),
                SuppressMessages = ExtractSuppressMessages(typeDecl.AttributeLists)
            });

            if (typeDecl is TypeDeclarationSyntax tds)
            {
                foreach (var member in tds.Members)
                {
                    ProcessMember(filePath, typeFullName, member, result);
                }
            }
        }

        // Top-level statements (C# 9+ Program.<Main>$)
        var topLevelStmts = root.Members.OfType<GlobalStatementSyntax>().ToList();
        if (topLevelStmts.Count > 0)
        {
            var firstSpan = topLevelStmts[0].GetLocation().GetLineSpan();
            var lastSpan = topLevelStmts[^1].GetLocation().GetLineSpan();
            var cc = 1;
            var maxDepth = 0;
            var loc = 0;
            foreach (var stmt in topLevelStmts)
            {
                loc += CountLogicalLines(stmt.Statement);
                cc += CountComplexityBranches(stmt.Statement);
                maxDepth = Math.Max(maxDepth, ComputeMaxNestingDepth(stmt.Statement, 0));
            }
            result.Methods.Add(new SourceMethodMetrics
            {
                TypeFullName = "Program",
                MethodName = "<Main>$",
                ParameterCount = 1,
                LogicalLinesOfCode = Math.Max(1, loc),
                CommentLines = result.TotalCommentLines,
                CyclomaticComplexity = cc,
                NestingDepth = maxDepth,
                SourceDecl = new SourceDecl(filePath, firstSpan.StartLinePosition.Line + 1, lastSpan.EndLinePosition.Line + 1)
            });
        }

        result.TotalLogicalLinesOfCode = Math.Max(
            result.Types.Sum(t => t.LogicalLinesOfCode),
            result.Methods.Sum(m => m.LogicalLinesOfCode));

        return result;
    }

    private static void ProcessMember(string filePath, string typeFullName, MemberDeclarationSyntax member, SourceFileAnalysisResult result)
    {
        switch (member)
        {
            case MethodDeclarationSyntax m:
            {
                var name = m.ExplicitInterfaceSpecifier is not null
                    ? $"{m.ExplicitInterfaceSpecifier.Name}.{m.Identifier.ValueText}"
                    : m.Identifier.ValueText;
                AddMethodMetric(filePath, typeFullName, name, m.ParameterList.Parameters.Count, m, m.Body, m.ExpressionBody, result);
                break;
            }
            case ConstructorDeclarationSyntax c:
            {
                var isStatic = c.Modifiers.Any(SyntaxKind.StaticKeyword);
                AddMethodMetric(filePath, typeFullName, isStatic ? ".cctor" : ".ctor", c.ParameterList.Parameters.Count, c, c.Body, c.ExpressionBody, result);
                break;
            }
            case DestructorDeclarationSyntax d:
            {
                AddMethodMetric(filePath, typeFullName, "Finalize", 0, d, d.Body, d.ExpressionBody, result);
                break;
            }
            case PropertyDeclarationSyntax p:
            {
                var propName = p.Identifier.ValueText;
                if (p.ExpressionBody is not null)
                {
                    AddMethodMetric(filePath, typeFullName, $"get_{propName}", 0, p, null, p.ExpressionBody, result);
                }
                else if (p.AccessorList is not null)
                {
                    foreach (var acc in p.AccessorList.Accessors)
                    {
                        var prefix = acc.Keyword.IsKind(SyntaxKind.GetKeyword) ? "get_" : "set_";
                        var paramCount = acc.Keyword.IsKind(SyntaxKind.GetKeyword) ? 0 : 1;
                        AddMethodMetric(filePath, typeFullName, prefix + propName, paramCount, acc, acc.Body, acc.ExpressionBody, result);
                    }
                }
                break;
            }
        }
    }

    private static void AddMethodMetric(
        string filePath,
        string typeFullName,
        string methodName,
        int paramCount,
        SyntaxNode declNode,
        BlockSyntax? body,
        ArrowExpressionClauseSyntax? exprBody,
        SourceFileAnalysisResult result)
    {
        var span = declNode.GetLocation().GetLineSpan();
        var bodyNode = (SyntaxNode?)body ?? exprBody;
        var loc = bodyNode is not null ? Math.Max(1, CountLogicalLines(bodyNode)) : 0;
        var comments = CountCommentLines(declNode);
        var cc = bodyNode is not null ? 1 + CountComplexityBranches(bodyNode) : 1;
        var depth = bodyNode is not null ? ComputeMaxNestingDepth(bodyNode, 0) : 0;

        var attrLists = declNode switch
        {
            MemberDeclarationSyntax md => md.AttributeLists,
            AccessorDeclarationSyntax ad => ad.AttributeLists,
            _ => default
        };

        result.Methods.Add(new SourceMethodMetrics
        {
            TypeFullName = typeFullName,
            MethodName = methodName,
            ParameterCount = paramCount,
            LogicalLinesOfCode = loc,
            CommentLines = comments,
            CyclomaticComplexity = cc,
            NestingDepth = depth,
            SourceDecl = new SourceDecl(filePath, span.StartLinePosition.Line + 1, span.EndLinePosition.Line + 1, span.StartLinePosition.Character + 1),
            SuppressMessages = ExtractSuppressMessages(attrLists)
        });
    }

    public static void FuseIntoAssembly(AssemblyModel assembly, IReadOnlyList<SourceFileAnalysisResult> sourceResults)
    {
        var methodMetricsLookup = new Dictionary<string, List<SourceMethodMetrics>>(StringComparer.Ordinal);
        var typeMetricsLookup = new Dictionary<string, List<SourceTypeMetrics>>(StringComparer.Ordinal);

        foreach (var sr in sourceResults)
        {
            foreach (var tm in sr.Types)
            {
                if (!typeMetricsLookup.TryGetValue(tm.FullName, out var list))
                {
                    list = [];
                    typeMetricsLookup[tm.FullName] = list;
                }
                list.Add(tm);
            }

            foreach (var mm in sr.Methods)
            {
                var key = $"{mm.TypeFullName}::{mm.MethodName}";
                if (!methodMetricsLookup.TryGetValue(key, out var list))
                {
                    list = [];
                    methodMetricsLookup[key] = list;
                }
                list.Add(mm);
            }
        }

        foreach (var ns in assembly.NamespacesList)
        {
            foreach (var type in ns.TypesList)
            {
                var lookupTypeName = type.FullName;
                if (typeMetricsLookup.TryGetValue(lookupTypeName, out var tMatches))
                {
                    foreach (var tm in tMatches)
                    {
                        if (!type.SourceDeclsList.Any(d => d.FilePath == tm.SourceDecl.FilePath && d.Line == tm.SourceDecl.Line))
                        {
                            type.SourceDeclsList.Add(tm.SourceDecl);
                        }
                        foreach (var sm in tm.SuppressMessages)
                        {
                            if (!type.SuppressMessagesList.Any(x => x.CheckId == sm.CheckId))
                            {
                                type.SuppressMessagesList.Add(sm);
                            }
                        }
                    }
                    type.NbLinesOfComment += tMatches.Sum(x => x.CommentLines);
                }

                foreach (var method in type.MethodsList)
                {
                    var mKey = $"{lookupTypeName}::{method.Name}";
                    if (!methodMetricsLookup.TryGetValue(mKey, out var mMatches))
                    {
                        // Also try matching without explicit interface prefix
                        var dotIdx = method.Name.LastIndexOf('.');
                        if (dotIdx >= 0 && !method.IsConstructor && !method.IsClassConstructor)
                        {
                            methodMetricsLookup.TryGetValue($"{lookupTypeName}::{method.Name[(dotIdx + 1)..]}", out mMatches);
                        }
                    }

                    if (mMatches is not null && mMatches.Count > 0)
                    {
                        var best = mMatches.FirstOrDefault(m => m.ParameterCount == method.NbParameters) ?? mMatches[0];
                        method.NbLinesOfCode = best.LogicalLinesOfCode;
                        method.NbLinesOfComment = best.CommentLines;
                        method.CyclomaticComplexity = best.CyclomaticComplexity;
                        method.SourceNestingDepth = best.NestingDepth;
                        if (!method.SourceDeclsList.Any(d => d.FilePath == best.SourceDecl.FilePath && d.Line == best.SourceDecl.Line))
                        {
                            method.SourceDeclsList.Insert(0, best.SourceDecl);
                        }
                        foreach (var sm in best.SuppressMessages)
                        {
                            if (!method.SuppressMessagesList.Any(x => x.CheckId == sm.CheckId))
                            {
                                method.SuppressMessagesList.Add(sm);
                            }
                        }
                    }
                    else if (method.NbLinesOfCode == 0 && method.NbILInstructions > 0)
                    {
                        // Estimate logical LOC if no source match (e.g. primary constructor or synthesized method)
                        method.NbLinesOfCode = Math.Max(1, method.NbILInstructions / 6);
                    }
                }

                // Aggregate Type LOC & CyclomaticComplexity from source or methods
                var methodLocSum = type.MethodsList.Where(m => !m.IsGeneratedByCompiler).Sum(m => m.NbLinesOfCode);
                if (typeMetricsLookup.TryGetValue(lookupTypeName, out var typeSrcs) && typeSrcs.Count > 0)
                {
                    type.NbLinesOfCode = Math.Max(methodLocSum, typeSrcs.Sum(x => x.LogicalLinesOfCode));
                }
                else
                {
                    type.NbLinesOfCode = Math.Max(1, methodLocSum);
                }

                type.CyclomaticComplexity = Math.Max(1, type.MethodsList.Where(m => !m.IsGeneratedByCompiler).Sum(m => m.CyclomaticComplexity));
            }
        }
    }

    /// <summary>
    /// Graceful source-only assembly builder when a project has not been compiled yet.
    /// </summary>
    public static AssemblyModel BuildSourceOnlyAssembly(string assemblyName, string? projectFilePath, string targetFramework, IReadOnlyList<SourceFileAnalysisResult> sourceResults)
    {
        var asm = new AssemblyModel
        {
            Name = assemblyName,
            FullName = assemblyName,
            ProjectFilePath = projectFilePath,
            TargetFramework = targetFramework,
            FilePath = projectFilePath ?? assemblyName,
            PdbFound = false
        };

        var nsMap = new Dictionary<string, NamespaceModel>(StringComparer.Ordinal);
        var typeMap = new Dictionary<string, TypeModel>(StringComparer.Ordinal);

        NamespaceModel GetOrCreateNs(string nsName)
        {
            if (!nsMap.TryGetValue(nsName, out var ns))
            {
                ns = new NamespaceModel { Name = nsName, FullName = nsName, ParentAssemblyModel = asm };
                nsMap[nsName] = ns;
                asm.NamespacesList.Add(ns);
            }
            return ns;
        }

        foreach (var sr in sourceResults)
        {
            foreach (var tm in sr.Types)
            {
                var lastDot = tm.FullName.LastIndexOf('.');
                var simpleName = lastDot > 0 ? tm.FullName[(lastDot + 1)..] : tm.FullName;
                var ns = GetOrCreateNs(tm.NamespaceName);

                if (!typeMap.TryGetValue(tm.FullName, out var typeModel))
                {
                    typeModel = new TypeModel
                    {
                        Name = simpleName,
                        FullName = tm.FullName,
                        ParentAssemblyModel = asm,
                        ParentNamespaceModel = ns,
                        IsClass = true,
                        Visibility = Visibility.Public,
                        NbLinesOfCode = tm.LogicalLinesOfCode,
                        NbLinesOfComment = tm.CommentLines
                    };
                    typeMap[tm.FullName] = typeModel;
                    ns.TypesList.Add(typeModel);
                }
                typeModel.SourceDeclsList.Add(tm.SourceDecl);
            }

            foreach (var mm in sr.Methods)
            {
                if (!typeMap.TryGetValue(mm.TypeFullName, out var typeModel))
                {
                    var ns = GetOrCreateNs("(global)");
                    typeModel = new TypeModel
                    {
                        Name = mm.TypeFullName,
                        FullName = mm.TypeFullName,
                        ParentAssemblyModel = asm,
                        ParentNamespaceModel = ns,
                        IsClass = true,
                        Visibility = Visibility.Internal
                    };
                    typeMap[mm.TypeFullName] = typeModel;
                    ns.TypesList.Add(typeModel);
                }

                var methodModel = new MethodModel
                {
                    Name = mm.MethodName,
                    FullName = $"{mm.TypeFullName}.{mm.MethodName}",
                    Signature = $"{mm.TypeFullName}.{mm.MethodName}(params:{mm.ParameterCount})",
                    ParentTypeModel = typeModel,
                    NbLinesOfCode = mm.LogicalLinesOfCode,
                    NbLinesOfComment = mm.CommentLines,
                    CyclomaticComplexity = mm.CyclomaticComplexity,
                    SourceNestingDepth = mm.NestingDepth,
                    Visibility = Visibility.Public
                };
                methodModel.SourceDeclsList.Add(mm.SourceDecl);
                typeModel.MethodsList.Add(methodModel);
            }
        }

        foreach (var t in typeMap.Values)
        {
            t.CyclomaticComplexity = Math.Max(1, t.MethodsList.Sum(m => m.CyclomaticComplexity));
        }

        return asm;
    }

    private static string GetFullTypeName(BaseTypeDeclarationSyntax typeDecl)
    {
        var parts = new Stack<string>();
        parts.Push(GetMetadataName(typeDecl));

        SyntaxNode? current = typeDecl.Parent;
        while (current is not null)
        {
            if (current is BaseTypeDeclarationSyntax outerType)
            {
                parts.Push(GetMetadataName(outerType));
            }
            else if (current is BaseNamespaceDeclarationSyntax ns)
            {
                parts.Push(ns.Name.ToString());
            }
            current = current.Parent;
        }

        return string.Join(".", parts);
    }

    private static string GetNamespaceName(SyntaxNode declaration)
    {
        var parts = declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
            .Reverse().Select(ns => ns.Name.WithoutTrivia().ToString()).ToArray();
        return parts.Length == 0 ? "(global)" : string.Join(".", parts);
    }

    private static string GetMetadataName(BaseTypeDeclarationSyntax declaration)
        => declaration is TypeDeclarationSyntax { Arity: > 0 } generic
            ? $"{declaration.Identifier.ValueText}`{generic.Arity}"
            : declaration.Identifier.ValueText;

    private static int CountLogicalLines(SyntaxNode node)
    {
        // Count executable statements + expressions inside arrow clauses + field declarations
        var count = 0;
        foreach (var desc in node.DescendantNodesAndSelf())
        {
            if (desc is StatementSyntax st and not BlockSyntax and not EmptyStatementSyntax)
            {
                count++;
            }
            else if (desc is ArrowExpressionClauseSyntax)
            {
                count++;
            }
            else if (desc is FieldDeclarationSyntax)
            {
                count++;
            }
        }
        return count;
    }

    private static int CountCommentLines(SyntaxNode node)
    {
        var lines = new HashSet<int>();
        foreach (var trivia in node.DescendantTrivia())
        {
            if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
                trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) ||
                trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
            {
                var span = trivia.GetLocation().GetLineSpan();
                for (var line = span.StartLinePosition.Line; line <= span.EndLinePosition.Line; line++)
                {
                    lines.Add(line);
                }
            }
        }
        return lines.Count;
    }

    private static int CountComplexityBranches(SyntaxNode node)
    {
        var branches = 0;
        foreach (var desc in node.DescendantNodes())
        {
            switch (desc)
            {
                case IfStatementSyntax:
                case WhileStatementSyntax:
                case ForStatementSyntax:
                case ForEachStatementSyntax:
                case DoStatementSyntax:
                case CaseSwitchLabelSyntax:
                case CasePatternSwitchLabelSyntax:
                case SwitchExpressionArmSyntax:
                case CatchClauseSyntax:
                case ConditionalExpressionSyntax:
                    branches++;
                    break;
                case BinaryExpressionSyntax bin when bin.IsKind(SyntaxKind.LogicalAndExpression)
                                                  || bin.IsKind(SyntaxKind.LogicalOrExpression)
                                                  || bin.IsKind(SyntaxKind.CoalesceExpression):
                    branches++;
                    break;
            }
        }
        return branches;
    }

    private static int ComputeMaxNestingDepth(SyntaxNode node, int currentDepth)
    {
        var max = currentDepth;
        foreach (var child in node.ChildNodes())
        {
            var addsDepth = child is IfStatementSyntax or WhileStatementSyntax or ForStatementSyntax
                or ForEachStatementSyntax or DoStatementSyntax or SwitchStatementSyntax
                or TryStatementSyntax or LockStatementSyntax
                || (child is UsingStatementSyntax && child.Parent is not UsingStatementSyntax);

            // Avoid double-counting `else if`
            if (child is IfStatementSyntax && child.Parent is ElseClauseSyntax)
            {
                addsDepth = false;
            }

            var childMax = ComputeMaxNestingDepth(child, addsDepth ? currentDepth + 1 : currentDepth);
            if (childMax > max) max = childMax;
        }
        return max;
    }

    private static List<SuppressMessageInfo> ExtractSuppressMessages(SyntaxList<AttributeListSyntax> attrLists)
    {
        var list = new List<SuppressMessageInfo>();
        foreach (var attrList in attrLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                var nameText = attr.Name.ToString();
                var shortName = nameText.Contains('.') ? nameText[(nameText.LastIndexOf('.') + 1)..] : nameText;
                if (shortName is not ("SuppressMessage" or "SuppressMessageAttribute")) continue;

                var args = attr.ArgumentList?.Arguments;
                if (args is null || args.Value.Count < 2) continue;

                string? category = null;
                string? checkId = null;
                string? justification = null;
                var positionalIdx = 0;

                foreach (var arg in args.Value)
                {
                    var valText = (arg.Expression as LiteralExpressionSyntax)?.Token.ValueText;
                    if (arg.NameEquals is not null)
                    {
                        var propName = arg.NameEquals.Name.Identifier.ValueText;
                        if (propName == "Justification") justification = valText;
                    }
                    else
                    {
                        if (positionalIdx == 0) category = valText;
                        else if (positionalIdx == 1) checkId = valText;
                        positionalIdx++;
                    }
                }

                if (!string.IsNullOrWhiteSpace(checkId))
                {
                    list.Add(new SuppressMessageInfo(checkId, category, Justification: justification));
                }
            }
        }
        return list;
    }
}
