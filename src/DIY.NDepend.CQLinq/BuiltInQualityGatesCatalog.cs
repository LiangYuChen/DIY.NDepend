using DIY.NDepend.Core.Issues;

namespace DIY.NDepend.CQLinq;

public static class BuiltInQualityGatesCatalog
{
    public static IReadOnlyList<QualityGateDefinition> All { get; } =
    [
        new QualityGateDefinition
        {
            Id = "QG01",
            Name = "Percentage Debt",
            Description = "Total technical debt as a percentage of estimated rewrite effort.",
            Unit = "%",
            MoreIsBad = true,
            WarnThreshold = 10.0,
            FailThreshold = 20.0,
            QueryString = "Issues?.DebtRatioPercent ?? 0.0"
        },
        new QualityGateDefinition
        {
            Id = "QG02",
            Name = "Critical Rules Violated",
            Description = "Number of critical code rules violated.",
            Unit = "rules",
            MoreIsBad = true,
            WarnThreshold = null,
            FailThreshold = 0.0,
            QueryString = "(double)(Issues?.CriticalRulesViolatedCount ?? 0)"
        },
        new QualityGateDefinition
        {
            Id = "QG03",
            Name = "Blocker & Critical Issues",
            Description = "Total active issues with Blocker or Critical severity.",
            Unit = "issues",
            MoreIsBad = true,
            WarnThreshold = 0.0,
            FailThreshold = 5.0,
            QueryString = "(double)(Issues?.ActiveIssues.Count(i => i.Severity >= Severity.Critical) ?? 0)"
        },
        new QualityGateDefinition
        {
            Id = "QG04",
            Name = "New Blocker / Critical / High Issues",
            Description = "High-severity issues newly introduced since baseline.",
            Unit = "issues",
            MoreIsBad = true,
            WarnThreshold = 0.0,
            FailThreshold = 0.0,
            ReliesOnDiff = true,
            QueryString = "IsBaselineAvailable ? (double)(IssuesDiff?.AddedIssues.Count(i => i.Severity >= Severity.High) ?? 0) : (double?)null"
        },
        new QualityGateDefinition
        {
            Id = "QG05",
            Name = "New Technical Debt since Baseline",
            Description = "Additional remediation time introduced since baseline.",
            Unit = "min",
            MoreIsBad = true,
            WarnThreshold = 120.0,
            FailThreshold = 480.0,
            ReliesOnDiff = true,
            QueryString = "IsBaselineAvailable ? (IssuesDiff?.DebtDelta.TotalMinutes ?? 0.0) : (double?)null"
        },
        new QualityGateDefinition
        {
            Id = "QG06",
            Name = "Assembly Dependency Cycles",
            Description = "Strongly connected cycles among application assemblies.",
            Unit = "cycles",
            MoreIsBad = true,
            WarnThreshold = null,
            FailThreshold = 0.0,
            QueryString = "(double)CodeBase.AssemblyCycles.Count"
        },
        new QualityGateDefinition
        {
            Id = "QG07",
            Name = "Namespace Dependency Cycles",
            Description = "Strongly connected cycles among application namespaces.",
            Unit = "cycles",
            MoreIsBad = true,
            WarnThreshold = 0.0,
            FailThreshold = 3.0,
            QueryString = "(double)CodeBase.NamespaceCycles.Count"
        },
        new QualityGateDefinition
        {
            Id = "QG08",
            Name = "Average Method Cyclomatic Complexity",
            Description = "Mean Cyclomatic Complexity across JustMyCode methods.",
            Unit = "CC",
            MoreIsBad = true,
            WarnThreshold = 5.0,
            FailThreshold = 10.0,
            QueryString = "JustMyCode.Methods.Any() ? Math.Round(JustMyCode.Methods.Average(m => (double)m.CyclomaticComplexity), 2) : 0.0"
        },
        new QualityGateDefinition
        {
            Id = "QG09",
            Name = "Total Active Issues",
            Description = "Total non-suppressed issues across all enabled rules.",
            Unit = "issues",
            MoreIsBad = true,
            WarnThreshold = 25.0,
            FailThreshold = 100.0,
            QueryString = "(double)(Issues?.ActiveIssues.Count ?? 0)"
        },
        new QualityGateDefinition
        {
            Id = "QG10",
            Name = "Percentage Test Coverage",
            Description = "Aggregate line coverage across analyzed application assemblies (when coverage data is provided).",
            Unit = "%",
            MoreIsBad = false,
            WarnThreshold = 70.0,
            FailThreshold = 50.0,
            QueryString = """
                IsCoverageAvailable
                    ? (Application.Assemblies.Sum(a => a.NbLinesOfCodeCovered + a.NbLinesOfCodeNotCovered) == 0
                        ? 0.0
                        : Math.Round(100.0 * Application.Assemblies.Sum(a => a.NbLinesOfCodeCovered) / Application.Assemblies.Sum(a => a.NbLinesOfCodeCovered + a.NbLinesOfCodeNotCovered), 2))
                    : (double?)null
                """
        }
    ];
}
