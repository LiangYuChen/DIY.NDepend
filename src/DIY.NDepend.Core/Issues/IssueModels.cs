using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.TechnicalDebt;

namespace DIY.NDepend.Core.Issues;

public sealed class RuleDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public string Description { get; init; } = string.Empty;
    public string HowToFix { get; init; } = string.Empty;
    public bool IsCritical { get; init; }
    public bool IsEnabled { get; set; } = true;
    public required string QueryString { get; init; }
    public string WarnIfCondition { get; init; } = "count > 0";
    public bool ReliesOnDiff { get; init; }
}

public sealed class IssueRecord
{
    public required string RuleId { get; init; }
    public required string RuleName { get; init; }
    public required string Category { get; init; }
    public bool IsCriticalRule { get; init; }
    public required Severity Severity { get; init; }
    public required Debt Debt { get; init; }
    public required AnnualInterest AnnualInterest { get; init; }
    public required string CodeElementFullName { get; init; }
    public required string CodeElementName { get; init; }
    public required string CodeElementKind { get; init; }
    public string AssemblyName { get; init; } = string.Empty;
    public string Explanation { get; init; } = string.Empty;
    public ISourceDecl? SourceDecl { get; init; }
    public bool IsSuppressed { get; set; }
    public string? SuppressionJustification { get; set; }
    public IReadOnlyDictionary<string, string> ExtraColumns { get; init; } = new Dictionary<string, string>();

    public string StableKey => $"{RuleId}::{CodeElementKind}::{CodeElementFullName}";
}

public sealed class RuleEvaluationResult
{
    public required RuleDefinition Rule { get; init; }
    public bool HasCompilationError { get; init; }
    public bool HasExecutionError { get; init; }
    public string? ErrorMessage { get; init; }
    public IReadOnlyList<IssueRecord> Issues { get; init; } = [];
    public IReadOnlyList<IssueRecord> ActiveIssues => Issues.Where(i => !i.IsSuppressed).ToList();
    public bool IsViolated => ActiveIssues.Count > 0;
}

public enum QualityGateStatus
{
    Pass = 0,
    Warn = 1,
    Fail = 2
}

public sealed class QualityGateDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = string.Empty;
    public required string Unit { get; init; }
    public bool MoreIsBad { get; init; } = true;
    public double? WarnThreshold { get; init; }
    public double? FailThreshold { get; init; }
    public required string QueryString { get; init; }
    public bool ReliesOnDiff { get; init; }
}

public sealed class QualityGateResult
{
    public required QualityGateDefinition Definition { get; init; }
    public required QualityGateStatus Status { get; init; }
    public double? Value { get; init; }
    public string ValueString { get; init; } = "N/A";
    public string? ErrorMessage { get; init; }

    public bool Pass => Status == QualityGateStatus.Pass;
    public bool Warn => Status == QualityGateStatus.Warn;
    public bool Fail => Status == QualityGateStatus.Fail;
}

public sealed class IssuesSet
{
    public IReadOnlyList<RuleEvaluationResult> RuleResults { get; init; } = [];
    public IReadOnlyList<IssueRecord> AllIssues { get; init; } = [];
    public IReadOnlyList<IssueRecord> ActiveIssues => AllIssues.Where(i => !i.IsSuppressed).ToList();
    public IReadOnlyList<QualityGateResult> QualityGates { get; init; } = [];

    public Debt TotalDebt => ActiveIssues.Aggregate(Debt.Zero, (acc, i) => acc + i.Debt);
    public AnnualInterest TotalAnnualInterest => ActiveIssues.Aggregate(AnnualInterest.Zero, (acc, i) => acc + i.AnnualInterest);

    public int RulesViolatedCount
    {
        get => RuleResults.Count > 0 ? RuleResults.Count(r => r.IsViolated) : _snapshotRulesViolatedCount;
        init => _snapshotRulesViolatedCount = value;
    }
    public int CriticalRulesViolatedCount
    {
        get => RuleResults.Count > 0 ? RuleResults.Count(r => r.Rule.IsCritical && r.IsViolated) : _snapshotCriticalRulesViolatedCount;
        init => _snapshotCriticalRulesViolatedCount = value;
    }
    private readonly int _snapshotRulesViolatedCount;
    private readonly int _snapshotCriticalRulesViolatedCount;
    public bool AnyQualityGateFailed => QualityGates.Any(q => q.Fail);
    public bool AnyQualityGateWarned => QualityGates.Any(q => q.Warn);

    public int TotalApplicationLoc { get; init; }
    public DebtRating DebtRating { get; init; }
    public double DebtRatioPercent { get; init; }
}

public sealed class IssuesSetDiff
{
    public required IssuesSet NewerIssuesSet { get; init; }
    public IssuesSet? OlderIssuesSet { get; init; }
    public IReadOnlyList<IssueRecord> AddedIssues { get; init; } = [];
    public IReadOnlyList<IssueRecord> FixedIssues { get; init; } = [];
    public IReadOnlyList<IssueRecord> UnchangedIssues { get; init; } = [];

    public Debt DebtDelta => OlderIssuesSet is null
        ? NewerIssuesSet.TotalDebt
        : new Debt(NewerIssuesSet.TotalDebt.Value - OlderIssuesSet.TotalDebt.Value);

    public Debt AddedDebt => AddedIssues.Aggregate(Debt.Zero, (acc, i) => acc + i.Debt);
    public Debt FixedDebt => FixedIssues.Aggregate(Debt.Zero, (acc, i) => acc + i.Debt);

    public bool WasAdded(IssueRecord issue) => AddedIssues.Any(i => i.StableKey == issue.StableKey);
    public bool WasFixed(IssueRecord issue) => FixedIssues.Any(i => i.StableKey == issue.StableKey);
}
