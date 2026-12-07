using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.TechnicalDebt;
using DIY.NDepend.Core.Trends;

namespace DIY.NDepend.CQLinq;

public static class BuiltInTrendMetricsCatalog
{
    public static TrendDataPoint CreatePoint(ICodeBase codeBase, IssuesSet issuesSet, string? label = null)
    {
        var appAssemblies = codeBase.Application.Assemblies;
        var totalLoc = appAssemblies.Sum(a => a.NbLinesOfCode);
        var totalComment = appAssemblies.Sum(a => a.NbLinesOfComment);
        var pctComment = totalLoc + totalComment == 0 ? 0.0 : Math.Round(100.0 * totalComment / (totalLoc + totalComment), 2);
        var methods = codeBase.JustMyCode.Methods;
        var avgCc = methods.Count == 0 ? 0.0 : Math.Round(methods.Average(m => (double)m.CyclomaticComplexity), 2);
        var covered = appAssemblies.Sum(a => a.NbLinesOfCodeCovered);
        var uncovered = appAssemblies.Sum(a => a.NbLinesOfCodeNotCovered);
        var pctCov = covered + uncovered == 0 ? 0.0 : Math.Round(100.0 * covered / (covered + uncovered), 2);

        return new TrendDataPoint
        {
            Timestamp = codeBase.AnalyzedAt,
            Label = label,
            Metrics = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["LinesOfCode"] = totalLoc,
                ["PercentageComment"] = pctComment,
                ["TypesCount"] = codeBase.JustMyCode.Types.Count,
                ["MethodsCount"] = methods.Count,
                ["TechnicalDebtHours"] = Math.Round(issuesSet.TotalDebt.TotalHours, 2),
                ["DebtRatioPercent"] = issuesSet.DebtRatioPercent,
                ["DebtRatingNumeric"] = (double)issuesSet.DebtRating,
                ["TotalIssues"] = issuesSet.ActiveIssues.Count,
                ["CriticalAndBlockerIssues"] = issuesSet.ActiveIssues.Count(i => i.Severity >= Severity.Critical),
                ["RulesViolated"] = issuesSet.RulesViolatedCount,
                ["QualityGatesFailed"] = issuesSet.QualityGates.Count(q => q.Fail),
                ["AvgCyclomaticComplexity"] = avgCc,
                ["PercentageCoverage"] = pctCov
            }
        };
    }
}
