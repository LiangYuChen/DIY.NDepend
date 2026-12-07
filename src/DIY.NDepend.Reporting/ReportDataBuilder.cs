using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.Trends;
using DIY.NDepend.CQLinq;

namespace DIY.NDepend.Reporting;

public sealed class ReportPayload
{
    public required ReportSummaryDto Summary { get; init; }
    public required ReportDebtDto Debt { get; init; }
    public ReportDiffDto? Diff { get; init; }
    public required List<ReportQualityGateDto> QualityGates { get; init; }
    public required List<ReportRuleDto> Rules { get; init; }
    public required List<ReportIssueDto> Issues { get; init; }
    public required List<ReportAssemblyDto> Assemblies { get; init; }
    public required List<string> BuildOrder { get; init; }
    public required List<ReportNamespaceDto> Namespaces { get; init; }
    public required List<ReportTypeDto> Types { get; init; }
    public required List<ReportMethodDto> Methods { get; init; }
    public required ReportGraphsDto Graphs { get; init; }
    public required ReportTreemapNodeDto Treemap { get; init; }
    public TrendStoreData? Trends { get; init; }
    public required List<ReportLogDto> Logs { get; init; }
}

public sealed class ReportSummaryDto
{
    public required string TargetName { get; init; }
    public required string TargetPath { get; init; }
    public required string AnalyzedAt { get; init; }
    public required string SdkVersion { get; init; }
    public int AssembliesCount { get; init; }
    public int ThirdPartyAssembliesCount { get; init; }
    public int NamespacesCount { get; init; }
    public int TypesCount { get; init; }
    public int MethodsCount { get; init; }
    public int FieldsCount { get; init; }
    public int TotalLinesOfCode { get; init; }
    public int TotalLinesOfComment { get; init; }
    public double PercentageComment { get; init; }
    public int TotalILInstructions { get; init; }
    public bool CoverageDataAvailable { get; init; }
    public double PercentageCoverage { get; init; }
    public double AvgCyclomaticComplexity { get; init; }
    public int AssemblyCyclesCount { get; init; }
    public int NamespaceCyclesCount { get; init; }
    public int TypeCyclesCount { get; init; }
}

public sealed class ReportDebtDto
{
    public required string Rating { get; init; }
    public double RatioPercent { get; init; }
    public double TotalMinutes { get; init; }
    public required string FormattedDebt { get; init; }
    public double AnnualInterestMinutes { get; init; }
    public required string FormattedAnnualInterest { get; init; }
    public decimal EstimatedCost { get; init; }
    public required string Currency { get; init; }
    public int RulesViolated { get; init; }
    public int CriticalRulesViolated { get; init; }
    public int TotalActiveIssues { get; init; }
    public int TotalSuppressedIssues { get; init; }
    public Dictionary<string, int> IssuesBySeverity { get; init; } = [];
    public Dictionary<string, double> DebtByCategoryMinutes { get; init; } = [];
    public Dictionary<string, double> DebtByAssemblyMinutes { get; init; } = [];
}

public sealed class ReportDiffDto
{
    public required string BaselineCreatedAt { get; init; }
    public int AddedIssuesCount { get; init; }
    public int FixedIssuesCount { get; init; }
    public int UnchangedIssuesCount { get; init; }
    public double DebtDeltaMinutes { get; init; }
    public required string FormattedDebtDelta { get; init; }
    public required string BaselineRating { get; init; }
}

public sealed class ReportQualityGateDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Status { get; init; }
    public double? Value { get; init; }
    public required string ValueString { get; init; }
    public required string Unit { get; init; }
    public double? WarnThreshold { get; init; }
    public double? FailThreshold { get; init; }
    public bool MoreIsBad { get; init; }
    public required string QueryString { get; init; }
}

public sealed class ReportRuleDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public required string HowToFix { get; init; }
    public bool IsCritical { get; init; }
    public bool IsViolated { get; init; }
    public int ActiveIssuesCount { get; init; }
    public double TotalDebtMinutes { get; init; }
    public required string QueryString { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class ReportIssueDto
{
    public required string StableKey { get; init; }
    public required string RuleId { get; init; }
    public required string RuleName { get; init; }
    public required string Category { get; init; }
    public required string Severity { get; init; }
    public double DebtMinutes { get; init; }
    public double AnnualInterestMinutes { get; init; }
    public required string CodeElementFullName { get; init; }
    public required string CodeElementName { get; init; }
    public required string CodeElementKind { get; init; }
    public required string AssemblyName { get; init; }
    public required string Explanation { get; init; }
    public string? FilePath { get; init; }
    public int? Line { get; init; }
    public bool IsSuppressed { get; init; }
    public string DiffStatus { get; init; } = "Existing";
}

public sealed class ReportAssemblyDto
{
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string TargetFramework { get; init; }
    public bool IsThirdParty { get; init; }
    public bool PdbFound { get; init; }
    public int NbNamespaces { get; init; }
    public int NbTypes { get; init; }
    public int NbMethods { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbLinesOfComment { get; init; }
    public double PercentageComment { get; init; }
    public int NbILInstructions { get; init; }
    public double PercentageCoverage { get; init; }
    public int AfferentCoupling { get; init; }
    public int EfferentCoupling { get; init; }
    public double Abstractness { get; init; }
    public double Instability { get; init; }
    public double NormDistFromMainSeq { get; init; }
    public double RelationalCohesion { get; init; }
    public int? Level { get; init; }
    public bool ContainsNamespaceCycle { get; init; }
    public List<string> AssembliesUsed { get; init; } = [];
    public List<string> AssembliesUsingMe { get; init; } = [];
}

public sealed class ReportNamespaceDto
{
    public required string FullName { get; init; }
    public required string AssemblyName { get; init; }
    public int NbTypes { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbNamespacesUsed { get; init; }
    public int NbNamespacesUsingMe { get; init; }
    public int? Level { get; init; }
    public bool ContainsTypeCycle { get; init; }
}

public sealed class ReportTypeDto
{
    public required string FullName { get; init; }
    public required string Name { get; init; }
    public required string AssemblyName { get; init; }
    public required string NamespaceName { get; init; }
    public required string Kind { get; init; }
    public required string Visibility { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbMethods { get; init; }
    public int NbFields { get; init; }
    public int CyclomaticComplexity { get; init; }
    public int DepthOfInheritance { get; init; }
    public double LCOMHS { get; init; }
    public double Rank { get; init; }
    public int NbTypesUsed { get; init; }
    public int NbTypesUsingMe { get; init; }
    public double PercentageCoverage { get; init; }
    public int? Level { get; init; }
    public string? FilePath { get; init; }
    public int? Line { get; init; }
}

public sealed class ReportMethodDto
{
    public required string Signature { get; init; }
    public required string FullName { get; init; }
    public required string Name { get; init; }
    public required string AssemblyName { get; init; }
    public required string Visibility { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbILInstructions { get; init; }
    public int CyclomaticComplexity { get; init; }
    public int SourceNestingDepth { get; init; }
    public int NbParameters { get; init; }
    public double PercentageCoverage { get; init; }
    public double Rank { get; init; }
    public string? FilePath { get; init; }
    public int? Line { get; init; }
}

public sealed class ReportGraphDto
{
    public required List<ReportGraphNodeDto> Nodes { get; init; }
    public required List<ReportGraphEdgeDto> Edges { get; init; }
}

public sealed class ReportGraphNodeDto
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public required string Group { get; init; }
    public int Loc { get; init; }
    public int Level { get; init; }
    public bool InCycle { get; init; }
    public bool IsThirdParty { get; init; }
    public int Ca { get; init; }
    public int Ce { get; init; }
}

public sealed class ReportGraphEdgeDto
{
    public required string From { get; init; }
    public required string To { get; init; }
    public bool IsCycleEdge { get; init; }
    public int Weight { get; init; } = 1;
}

public sealed class ReportGraphsDto
{
    public required ReportGraphDto Assemblies { get; init; }
    public required ReportGraphDto Namespaces { get; init; }
    public required ReportGraphDto Types { get; init; }
}

public sealed class ReportTreemapNodeDto
{
    public required string Name { get; init; }
    public required string FullName { get; init; }
    public required string Kind { get; init; }
    public int Loc { get; init; }
    public int Complexity { get; init; }
    public double DebtMinutes { get; init; }
    public int IssuesCount { get; init; }
    public double CoveragePct { get; init; }
    public List<ReportTreemapNodeDto> Children { get; init; } = [];
}

public sealed class ReportLogDto
{
    public required string Severity { get; init; }
    public required string Message { get; init; }
    public string? Source { get; init; }
}

public static class ReportDataBuilder
{
    public static ReportPayload Build(AnalysisEvaluationResult eval, TrendStoreData? trends = null)
    {
        var cb = eval.CodeBase;
        var issues = eval.IssuesSet;
        var appAssemblies = cb.Application.Assemblies.ToList();
        var appTypes = cb.JustMyCode.Types.ToList();
        var appMethods = cb.JustMyCode.Methods.ToList();

        var totalLoc = appAssemblies.Sum(a => a.NbLinesOfCode);
        var totalComment = appAssemblies.Sum(a => a.NbLinesOfComment);
        var pctComment = totalLoc + totalComment == 0 ? 0.0 : Math.Round(100.0 * totalComment / (totalLoc + totalComment), 2);
        var covered = appAssemblies.Sum(a => a.NbLinesOfCodeCovered);
        var uncovered = appAssemblies.Sum(a => a.NbLinesOfCodeNotCovered);
        var pctCoverage = covered + uncovered == 0 ? 0.0 : Math.Round(100.0 * covered / (covered + uncovered), 2);
        var avgCc = appMethods.Count == 0 ? 0.0 : Math.Round(appMethods.Average(m => (double)m.CyclomaticComplexity), 2);

        var addedKeys = eval.IssuesSetDiff?.AddedIssues.Select(i => i.StableKey).ToHashSet(StringComparer.Ordinal) ?? [];

        var activeIssues = issues.ActiveIssues.ToList();
        var issueCountsByElement = activeIssues
            .GroupBy(i => i.CodeElementFullName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var summary = new ReportSummaryDto
        {
            TargetName = Path.GetFileName(cb.TargetPath),
            TargetPath = cb.TargetPath,
            AnalyzedAt = cb.AnalyzedAt.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
            SdkVersion = cb.SdkVersion,
            AssembliesCount = appAssemblies.Count,
            ThirdPartyAssembliesCount = cb.ThirdParty.Assemblies.Count,
            NamespacesCount = cb.JustMyCode.Namespaces.Count,
            TypesCount = appTypes.Count,
            MethodsCount = appMethods.Count,
            FieldsCount = cb.JustMyCode.Fields.Count,
            TotalLinesOfCode = totalLoc,
            TotalLinesOfComment = totalComment,
            PercentageComment = pctComment,
            TotalILInstructions = appAssemblies.Sum(a => a.NbILInstructions),
            CoverageDataAvailable = cb.CoverageDataAvailable,
            PercentageCoverage = pctCoverage,
            AvgCyclomaticComplexity = avgCc,
            AssemblyCyclesCount = cb.AssemblyCycles.Count,
            NamespaceCyclesCount = cb.NamespaceCycles.Count,
            TypeCyclesCount = cb.TypeCycles.Count
        };

        var debt = new ReportDebtDto
        {
            Rating = issues.DebtRating.ToString(),
            RatioPercent = issues.DebtRatioPercent,
            TotalMinutes = Math.Round(issues.TotalDebt.TotalMinutes, 1),
            FormattedDebt = eval.DebtSettings.FormatManDays(issues.TotalDebt),
            AnnualInterestMinutes = Math.Round(issues.TotalAnnualInterest.TotalMinutes, 1),
            FormattedAnnualInterest = eval.DebtSettings.FormatManDays(issues.TotalAnnualInterest),
            EstimatedCost = eval.DebtSettings.ComputeCost(issues.TotalDebt),
            Currency = eval.DebtSettings.Currency,
            RulesViolated = issues.RulesViolatedCount,
            CriticalRulesViolated = issues.CriticalRulesViolatedCount,
            TotalActiveIssues = activeIssues.Count,
            TotalSuppressedIssues = issues.AllIssues.Count - activeIssues.Count,
            IssuesBySeverity = Enum.GetNames<Core.TechnicalDebt.Severity>()
                .ToDictionary(s => s, s => activeIssues.Count(i => i.Severity.ToString() == s)),
            DebtByCategoryMinutes = activeIssues
                .GroupBy(i => i.Category)
                .OrderByDescending(g => g.Sum(x => x.Debt.TotalMinutes))
                .ToDictionary(g => g.Key, g => Math.Round(g.Sum(x => x.Debt.TotalMinutes), 1)),
            DebtByAssemblyMinutes = activeIssues
                .Where(i => !string.IsNullOrEmpty(i.AssemblyName))
                .GroupBy(i => i.AssemblyName)
                .OrderByDescending(g => g.Sum(x => x.Debt.TotalMinutes))
                .ToDictionary(g => g.Key, g => Math.Round(g.Sum(x => x.Debt.TotalMinutes), 1))
        };

        ReportDiffDto? diffDto = null;
        if (eval.IssuesSetDiff is { } diff && eval.CompareContext is not null)
        {
            var delta = diff.DebtDelta;
            var sign = delta.TotalMinutes >= 0 ? "+" : "-";
            var absDelta = new Core.TechnicalDebt.Debt(TimeSpan.FromMinutes(Math.Abs(delta.TotalMinutes)));
            diffDto = new ReportDiffDto
            {
                BaselineCreatedAt = eval.CompareContext.BaselineSnapshot.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                AddedIssuesCount = diff.AddedIssues.Count,
                FixedIssuesCount = diff.FixedIssues.Count,
                UnchangedIssuesCount = diff.UnchangedIssues.Count,
                DebtDeltaMinutes = Math.Round(delta.TotalMinutes, 1),
                FormattedDebtDelta = $"{sign}{eval.DebtSettings.FormatManDays(absDelta)}",
                BaselineRating = eval.CompareContext.BaselineSnapshot.DebtRating.ToString()
            };
        }

        var gates = issues.QualityGates.Select(g => new ReportQualityGateDto
        {
            Id = g.Definition.Id,
            Name = g.Definition.Name,
            Description = g.Definition.Description,
            Status = g.Status.ToString(),
            Value = g.Value,
            ValueString = g.ValueString,
            Unit = g.Definition.Unit,
            WarnThreshold = g.Definition.WarnThreshold,
            FailThreshold = g.Definition.FailThreshold,
            MoreIsBad = g.Definition.MoreIsBad,
            QueryString = g.Definition.QueryString
        }).ToList();

        var rules = issues.RuleResults.Select(r => new ReportRuleDto
        {
            Id = r.Rule.Id,
            Name = r.Rule.Name,
            Category = r.Rule.Category,
            Description = r.Rule.Description,
            HowToFix = r.Rule.HowToFix,
            IsCritical = r.Rule.IsCritical,
            IsViolated = r.IsViolated,
            ActiveIssuesCount = r.ActiveIssues.Count,
            TotalDebtMinutes = Math.Round(r.ActiveIssues.Sum(i => i.Debt.TotalMinutes), 1),
            QueryString = r.Rule.QueryString,
            ErrorMessage = r.ErrorMessage
        }).ToList();

        var issueDtos = issues.AllIssues
            .OrderByDescending(i => i.Severity)
            .ThenByDescending(i => i.Debt.TotalMinutes)
            .Select(i => new ReportIssueDto
            {
                StableKey = i.StableKey,
                RuleId = i.RuleId,
                RuleName = i.RuleName,
                Category = i.Category,
                Severity = i.Severity.ToString(),
                DebtMinutes = Math.Round(i.Debt.TotalMinutes, 1),
                AnnualInterestMinutes = Math.Round(i.AnnualInterest.TotalMinutes, 1),
                CodeElementFullName = i.CodeElementFullName,
                CodeElementName = i.CodeElementName,
                CodeElementKind = i.CodeElementKind,
                AssemblyName = i.AssemblyName,
                Explanation = i.Explanation,
                FilePath = i.SourceDecl?.FilePath,
                Line = i.SourceDecl?.Line,
                IsSuppressed = i.IsSuppressed,
                DiffStatus = eval.IssuesSetDiff is null ? "Existing" : (addedKeys.Contains(i.StableKey) ? "New" : "Existing")
            }).ToList();

        var assemblyDtos = cb.Assemblies.Select(a => new ReportAssemblyDto
        {
            Name = a.Name,
            Version = a.Version,
            TargetFramework = a.TargetFramework,
            IsThirdParty = a.IsThirdParty,
            PdbFound = a.PdbFound,
            NbNamespaces = a.NbNamespaces,
            NbTypes = a.NbTypes,
            NbMethods = a.NbMethods,
            NbLinesOfCode = a.NbLinesOfCode,
            NbLinesOfComment = a.NbLinesOfComment,
            PercentageComment = a.PercentageComment,
            NbILInstructions = a.NbILInstructions,
            PercentageCoverage = a.PercentageCoverage,
            AfferentCoupling = a.AfferentCoupling,
            EfferentCoupling = a.EfferentCoupling,
            Abstractness = a.Abstractness,
            Instability = a.Instability,
            NormDistFromMainSeq = a.NormDistFromMainSeq,
            RelationalCohesion = a.RelationalCohesion,
            Level = a.Level,
            ContainsNamespaceCycle = a.ContainsNamespaceDependencyCycle,
            AssembliesUsed = a.AssembliesUsed.Select(u => u.Name).ToList(),
            AssembliesUsingMe = a.AssembliesUsingMe.Select(u => u.Name).ToList()
        }).ToList();

        var nsDtos = cb.JustMyCode.Namespaces.Select(n => new ReportNamespaceDto
        {
            FullName = n.FullName,
            AssemblyName = n.ParentAssembly.Name,
            NbTypes = n.NbTypes,
            NbLinesOfCode = n.NbLinesOfCode,
            NbNamespacesUsed = n.NbNamespacesUsed,
            NbNamespacesUsingMe = n.NbNamespacesUsingMe,
            Level = n.Level,
            ContainsTypeCycle = n.ContainsTypeDependencyCycle
        }).ToList();

        var typeDtos = appTypes
            .OrderByDescending(t => t.NbLinesOfCode)
            .Select(t => new ReportTypeDto
            {
                FullName = t.FullName,
                Name = t.SimpleName,
                AssemblyName = t.ParentAssembly.Name,
                NamespaceName = t.ParentNamespace.FullName,
                Kind = t.IsInterface ? "Interface" : t.IsStructure ? "Struct" : t.IsEnumeration ? "Enum" : t.IsDelegate ? "Delegate" : t.IsRecord ? "Record" : "Class",
                Visibility = t.Visibility.ToString(),
                NbLinesOfCode = t.NbLinesOfCode,
                NbMethods = t.NbMethods,
                NbFields = t.NbFields,
                CyclomaticComplexity = t.CyclomaticComplexity,
                DepthOfInheritance = t.DepthOfInheritance,
                LCOMHS = t.LCOMHS,
                Rank = t.Rank,
                NbTypesUsed = t.NbTypesUsed,
                NbTypesUsingMe = t.NbTypesUsingMe,
                PercentageCoverage = t.PercentageCoverage,
                Level = t.Level,
                FilePath = t.SourceDecls.FirstOrDefault()?.FilePath,
                Line = t.SourceDecls.FirstOrDefault()?.Line
            }).ToList();

        var methodDtos = appMethods
            .OrderByDescending(m => m.CyclomaticComplexity)
            .ThenByDescending(m => m.NbLinesOfCode)
            .Take(500)
            .Select(m => new ReportMethodDto
            {
                Signature = m.Signature,
                FullName = m.FullName,
                Name = m.Name,
                AssemblyName = m.ParentAssembly.Name,
                Visibility = m.Visibility.ToString(),
                NbLinesOfCode = m.NbLinesOfCode,
                NbILInstructions = m.NbILInstructions,
                CyclomaticComplexity = m.CyclomaticComplexity,
                SourceNestingDepth = m.SourceNestingDepth,
                NbParameters = m.NbParameters,
                PercentageCoverage = m.PercentageCoverage,
                Rank = m.Rank,
                FilePath = m.SourceDecls.FirstOrDefault()?.FilePath,
                Line = m.SourceDecls.FirstOrDefault()?.Line
            }).ToList();

        var graphs = BuildGraphs(cb);
        var treemap = BuildTreemap(cb, issueCountsByElement);

        return new ReportPayload
        {
            Summary = summary,
            Debt = debt,
            Diff = diffDto,
            QualityGates = gates,
            Rules = rules,
            Issues = issueDtos,
            Assemblies = assemblyDtos,
            BuildOrder = cb.BuildOrder.Select(a => a.Name).ToList(),
            Namespaces = nsDtos,
            Types = typeDtos,
            Methods = methodDtos,
            Graphs = graphs,
            Treemap = treemap,
            Trends = trends,
            Logs = cb.AnalysisLogs.Select(l => new ReportLogDto
            {
                Severity = l.Severity.ToString(),
                Message = l.Message,
                Source = l.Source
            }).ToList()
        };
    }

    private static ReportGraphsDto BuildGraphs(ICodeBase cb)
    {
        // Assemblies graph
        var asmCycleNodes = cb.AssemblyCycles.SelectMany(c => c).ToHashSet();
        var asmNodes = cb.Assemblies.Select(a => new ReportGraphNodeDto
        {
            Id = a.Name,
            Label = a.Name,
            Group = a.IsThirdParty ? "ThirdParty" : "Application",
            Loc = Math.Max(10, a.NbLinesOfCode),
            Level = a.Level ?? 0,
            InCycle = asmCycleNodes.Contains(a),
            IsThirdParty = a.IsThirdParty,
            Ca = a.AfferentCoupling,
            Ce = a.EfferentCoupling
        }).ToList();

        var asmEdges = new List<ReportGraphEdgeDto>();
        foreach (var a in cb.Assemblies)
        {
            foreach (var used in a.AssembliesUsed)
            {
                var isCycle = asmCycleNodes.Contains(a) && asmCycleNodes.Contains(used) && used.IsUsing(a);
                asmEdges.Add(new ReportGraphEdgeDto
                {
                    From = a.Name,
                    To = used.Name,
                    IsCycleEdge = isCycle,
                    Weight = 1
                });
            }
        }

        // Namespaces graph (application namespaces, capped cleanly)
        var nsCycleNodes = cb.NamespaceCycles.SelectMany(c => c).ToHashSet();
        var appNs = cb.JustMyCode.Namespaces.Take(120).ToList();
        var nsIdSet = appNs.Select(n => $"{n.ParentAssembly.Name}::{n.FullName}").ToHashSet(StringComparer.Ordinal);
        var nsNodes = appNs.Select(n => new ReportGraphNodeDto
        {
            Id = $"{n.ParentAssembly.Name}::{n.FullName}",
            Label = n.FullName,
            Group = n.ParentAssembly.Name,
            Loc = Math.Max(5, n.NbLinesOfCode),
            Level = n.Level ?? 0,
            InCycle = nsCycleNodes.Contains(n),
            IsThirdParty = false,
            Ca = n.NbNamespacesUsingMe,
            Ce = n.NbNamespacesUsed
        }).ToList();

        var nsEdges = new List<ReportGraphEdgeDto>();
        foreach (var n in appNs)
        {
            var fromId = $"{n.ParentAssembly.Name}::{n.FullName}";
            foreach (var used in n.NamespacesUsed)
            {
                var toId = $"{used.ParentAssembly.Name}::{used.FullName}";
                if (!nsIdSet.Contains(toId)) continue;
                nsEdges.Add(new ReportGraphEdgeDto
                {
                    From = fromId,
                    To = toId,
                    IsCycleEdge = nsCycleNodes.Contains(n) && nsCycleNodes.Contains(used) && used.IsUsing(n)
                });
            }
        }

        // Types graph (top 120 most coupled / largest JustMyCode types)
        var typeCycleNodes = cb.TypeCycles.SelectMany(c => c).ToHashSet();
        var topTypes = cb.JustMyCode.Types
            .OrderByDescending(t => t.NbTypesUsed + t.NbTypesUsingMe)
            .ThenByDescending(t => t.NbLinesOfCode)
            .Take(120)
            .ToList();
        var topTypeSet = topTypes.ToHashSet();

        var typeNodes = topTypes.Select(t => new ReportGraphNodeDto
        {
            Id = $"{t.ParentAssembly.Name}::{t.FullName}",
            Label = t.SimpleName,
            Group = t.ParentNamespace.FullName,
            Loc = Math.Max(5, t.NbLinesOfCode),
            Level = t.Level ?? 0,
            InCycle = typeCycleNodes.Contains(t),
            IsThirdParty = false,
            Ca = t.NbTypesUsingMe,
            Ce = t.NbTypesUsed
        }).ToList();

        var typeEdges = new List<ReportGraphEdgeDto>();
        foreach (var t in topTypes)
        {
            foreach (var used in t.TypesUsed)
            {
                if (!topTypeSet.Contains(used)) continue;
                typeEdges.Add(new ReportGraphEdgeDto
                {
                    From = $"{t.ParentAssembly.Name}::{t.FullName}",
                    To = $"{used.ParentAssembly.Name}::{used.FullName}",
                    IsCycleEdge = typeCycleNodes.Contains(t) && typeCycleNodes.Contains(used) && used.IsUsing(t)
                });
            }
        }

        return new ReportGraphsDto
        {
            Assemblies = new ReportGraphDto { Nodes = asmNodes, Edges = asmEdges },
            Namespaces = new ReportGraphDto { Nodes = nsNodes, Edges = nsEdges },
            Types = new ReportGraphDto { Nodes = typeNodes, Edges = typeEdges }
        };
    }

    private static ReportTreemapNodeDto BuildTreemap(ICodeBase cb, Dictionary<string, List<IssueRecord>> issuesByElement)
    {
        var asmNodes = new List<ReportTreemapNodeDto>();
        foreach (var asm in cb.Application.Assemblies)
        {
            var nsNodes = new List<ReportTreemapNodeDto>();
            foreach (var ns in asm.ChildNamespaces)
            {
                var typeNodes = new List<ReportTreemapNodeDto>();
                foreach (var t in ns.ChildTypes.Where(t => !t.IsGeneratedByCompiler))
                {
                    var elemIssues = issuesByElement.GetValueOrDefault(t.FullName, []);
                    var memberIssues = t.MethodsAndConstructors.SelectMany(m => issuesByElement.GetValueOrDefault(m.FullName, []))
                        .Concat(t.Fields.SelectMany(f => issuesByElement.GetValueOrDefault(f.FullName, [])))
                        .ToList();
                    var allTypeIssues = elemIssues.Concat(memberIssues).ToList();

                    typeNodes.Add(new ReportTreemapNodeDto
                    {
                        Name = t.SimpleName,
                        FullName = t.FullName,
                        Kind = "Type",
                        Loc = Math.Max(1, t.NbLinesOfCode),
                        Complexity = t.CyclomaticComplexity,
                        DebtMinutes = Math.Round(allTypeIssues.Sum(i => i.Debt.TotalMinutes), 1),
                        IssuesCount = allTypeIssues.Count,
                        CoveragePct = t.PercentageCoverage
                    });
                }

                if (typeNodes.Count == 0) continue;
                nsNodes.Add(new ReportTreemapNodeDto
                {
                    Name = ns.Name,
                    FullName = ns.FullName,
                    Kind = "Namespace",
                    Loc = typeNodes.Sum(c => c.Loc),
                    Complexity = typeNodes.Sum(c => c.Complexity),
                    DebtMinutes = Math.Round(typeNodes.Sum(c => c.DebtMinutes), 1),
                    IssuesCount = typeNodes.Sum(c => c.IssuesCount),
                    CoveragePct = ns.PercentageCoverage,
                    Children = typeNodes
                });
            }

            if (nsNodes.Count == 0) continue;
            asmNodes.Add(new ReportTreemapNodeDto
            {
                Name = asm.Name,
                FullName = asm.Name,
                Kind = "Assembly",
                Loc = nsNodes.Sum(c => c.Loc),
                Complexity = nsNodes.Sum(c => c.Complexity),
                DebtMinutes = Math.Round(nsNodes.Sum(c => c.DebtMinutes), 1),
                IssuesCount = nsNodes.Sum(c => c.IssuesCount),
                CoveragePct = asm.PercentageCoverage,
                Children = nsNodes
            });
        }

        return new ReportTreemapNodeDto
        {
            Name = Path.GetFileName(cb.TargetPath),
            FullName = cb.TargetPath,
            Kind = "Application",
            Loc = asmNodes.Sum(c => c.Loc),
            Complexity = asmNodes.Sum(c => c.Complexity),
            DebtMinutes = Math.Round(asmNodes.Sum(c => c.DebtMinutes), 1),
            IssuesCount = asmNodes.Sum(c => c.IssuesCount),
            CoveragePct = cb.CoverageDataAvailable && asmNodes.Count > 0 ? Math.Round(asmNodes.Average(a => a.CoveragePct), 2) : 0,
            Children = asmNodes
        };
    }
}
