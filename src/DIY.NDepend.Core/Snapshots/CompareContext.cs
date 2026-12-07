using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.TechnicalDebt;

namespace DIY.NDepend.Core.Snapshots;

public sealed class CompareContext
{
    public ICodeBase NewerCodeBase { get; }
    public AnalysisSnapshot BaselineSnapshot { get; }

    private readonly Dictionary<string, SnapshotAssembly> _oldAssemblies;
    private readonly Dictionary<string, SnapshotType> _oldTypes;
    private readonly Dictionary<string, SnapshotMethod> _oldMethods;
    private readonly Dictionary<string, SnapshotIssue> _oldIssuesByKey;

    public CompareContext(ICodeBase newerCodeBase, AnalysisSnapshot baselineSnapshot)
    {
        NewerCodeBase = newerCodeBase;
        BaselineSnapshot = baselineSnapshot;

        _oldAssemblies = baselineSnapshot.Assemblies
            .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        _oldTypes = baselineSnapshot.Types
            .GroupBy(t => t.FullName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        _oldMethods = baselineSnapshot.Methods
            .GroupBy(m => m.Signature, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        _oldIssuesByKey = baselineSnapshot.Issues
            .GroupBy(i => i.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
    }

    public SnapshotAssembly? OlderVersion(IAssembly assembly) =>
        _oldAssemblies.GetValueOrDefault(assembly.Name);

    public SnapshotType? OlderVersion(IType type) =>
        _oldTypes.GetValueOrDefault(type.FullName);

    public SnapshotMethod? OlderVersion(IMethod method) =>
        _oldMethods.GetValueOrDefault(method.Signature);

    public bool WasAdded(IAssembly assembly) => !assembly.IsThirdParty && !_oldAssemblies.ContainsKey(assembly.Name);
    public bool WasAdded(IType type) => !type.IsThirdParty && !type.IsGeneratedByCompiler && !_oldTypes.ContainsKey(type.FullName);
    public bool WasAdded(IMethod method) => !method.IsThirdParty && !method.IsGeneratedByCompiler && !_oldMethods.ContainsKey(method.Signature);

    public bool WasChanged(IType type)
    {
        var old = OlderVersion(type);
        if (old is null) return false;
        return old.NbLinesOfCode != type.NbLinesOfCode
               || old.NbMethods != type.NbMethods
               || old.CyclomaticComplexity != type.CyclomaticComplexity
               || old.Visibility != type.Visibility;
    }

    public bool WasChanged(IMethod method)
    {
        var old = OlderVersion(method);
        if (old is null) return false;
        return old.NbLinesOfCode != method.NbLinesOfCode
               || old.NbILInstructions != method.NbILInstructions
               || old.CyclomaticComplexity != method.CyclomaticComplexity
               || old.Visibility != method.Visibility;
    }

    public bool CodeWasChanged(IMethod method)
    {
        var old = OlderVersion(method);
        if (old is null) return false;
        return old.NbLinesOfCode != method.NbLinesOfCode
               || old.NbILInstructions != method.NbILInstructions
               || old.CyclomaticComplexity != method.CyclomaticComplexity;
    }

    public bool VisibilityWasChanged(IType type)
    {
        var old = OlderVersion(type);
        return old is not null && old.Visibility != type.Visibility;
    }

    public bool VisibilityWasChanged(IMethod method)
    {
        var old = OlderVersion(method);
        return old is not null && old.Visibility != method.Visibility;
    }

    public IReadOnlyList<SnapshotType> PublicTypesRemoved()
    {
        var currentNames = NewerCodeBase.JustMyCode.Types
            .Where(t => t.IsPubliclyVisible)
            .Select(t => t.FullName)
            .ToHashSet(StringComparer.Ordinal);

        return BaselineSnapshot.Types
            .Where(t => t.IsPubliclyVisible && !currentNames.Contains(t.FullName))
            .ToList();
    }

    public IReadOnlyList<SnapshotMethod> PublicMethodsRemoved()
    {
        var currentSigs = NewerCodeBase.JustMyCode.Methods
            .Where(m => m.IsPubliclyVisible)
            .Select(m => m.Signature)
            .ToHashSet(StringComparer.Ordinal);

        return BaselineSnapshot.Methods
            .Where(m => m.IsPubliclyVisible && !currentSigs.Contains(m.Signature))
            .ToList();
    }

    public IssuesSetDiff ComputeIssuesDiff(IssuesSet newerIssuesSet)
    {
        var currentActive = newerIssuesSet.ActiveIssues.ToList();
        var currentKeys = currentActive.Select(i => i.StableKey).ToHashSet(StringComparer.Ordinal);

        var added = currentActive.Where(i => !_oldIssuesByKey.ContainsKey(i.StableKey)).ToList();
        var unchanged = currentActive.Where(i => _oldIssuesByKey.ContainsKey(i.StableKey)).ToList();

        var fixedIssues = BaselineSnapshot.Issues
            .Where(i => !i.IsSuppressed && !currentKeys.Contains(i.StableKey))
            .Select(i => new IssueRecord
            {
                RuleId = i.RuleId,
                RuleName = i.RuleName,
                Category = i.Category,
                IsCriticalRule = i.IsCriticalRule,
                Severity = i.Severity,
                Debt = Debt.FromMinutes(i.DebtMinutes),
                AnnualInterest = AnnualInterest.FromMinutes(i.AnnualInterestMinutes),
                CodeElementFullName = i.CodeElementFullName,
                CodeElementName = i.CodeElementName,
                CodeElementKind = i.CodeElementKind,
                AssemblyName = i.AssemblyName,
                Explanation = i.Explanation,
                IsSuppressed = false
            })
            .ToList();

        var olderIssuesSet = new IssuesSet
        {
            AllIssues = BaselineSnapshot.Issues.Select(i => new IssueRecord
            {
                RuleId = i.RuleId,
                RuleName = i.RuleName,
                Category = i.Category,
                IsCriticalRule = i.IsCriticalRule,
                Severity = i.Severity,
                Debt = Debt.FromMinutes(i.DebtMinutes),
                AnnualInterest = AnnualInterest.FromMinutes(i.AnnualInterestMinutes),
                CodeElementFullName = i.CodeElementFullName,
                CodeElementName = i.CodeElementName,
                CodeElementKind = i.CodeElementKind,
                AssemblyName = i.AssemblyName,
                Explanation = i.Explanation,
                IsSuppressed = i.IsSuppressed
            }).ToList(),
            TotalApplicationLoc = BaselineSnapshot.TotalLinesOfCode,
            DebtRating = BaselineSnapshot.DebtRating,
            DebtRatioPercent = BaselineSnapshot.DebtRatioPercent,
            RulesViolatedCount = BaselineSnapshot.RulesViolatedCount,
            CriticalRulesViolatedCount = BaselineSnapshot.CriticalRulesViolatedCount
        };

        return new IssuesSetDiff
        {
            NewerIssuesSet = newerIssuesSet,
            OlderIssuesSet = olderIssuesSet,
            AddedIssues = added,
            FixedIssues = fixedIssues,
            UnchangedIssues = unchanged
        };
    }
}
