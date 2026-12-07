using System.Text.RegularExpressions;
using DIY.NDepend.Analysis;
using DIY.NDepend.Core.Algorithms;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Snapshots;
using DIY.NDepend.Core.TechnicalDebt;
using DIY.NDepend.CQLinq;

namespace DIY.NDepend.Console;

public static class PowerToolsRunner
{
    public static async Task<int> RunAsync(string tool, string targetPath, string? extraArg, bool build, string? tfm, CancellationToken ct)
    {
        var engine = new AnalysisEngine();
        var codeBase = await engine.AnalyzeAsync(targetPath, new AnalysisOptions
        {
            BuildBeforeAnalyze = build,
            TargetFrameworkOverride = tfm
        }, ct).ConfigureAwait(false);

        switch (tool.ToLowerInvariant())
        {
            case "deadcode":
                RunDeadCode(codeBase);
                return 0;
            case "cycles":
                RunCycles(codeBase);
                return 0;
            case "hotspots":
                RunHotspots(codeBase);
                return 0;
            case "buildorder":
                RunBuildOrder(codeBase);
                return 0;
            case "debt":
                var eval = AnalysisEvaluationService.Evaluate(codeBase);
                RunDebtSummary(eval);
                return 0;
            case "search":
                RunSearch(codeBase, extraArg ?? ".*");
                return 0;
            default:
                System.Console.Error.WriteLine($"Unknown PowerTool '{tool}'. Available: deadcode, cycles, debt, hotspots, buildorder, search");
                return 2;
        }
    }

    private static void RunDeadCode(ICodeBase cb)
    {
        var deadTypes = DeadCodeAnalyzer.FindDeadTypes(cb);
        var deadMethods = DeadCodeAnalyzer.FindDeadMethods(cb);
        var deadFields = DeadCodeAnalyzer.FindDeadFields(cb);

        System.Console.WriteLine($"=== PowerTool: Dead Code ===");
        System.Console.WriteLine($"Potentially dead types  : {deadTypes.Count}");
        foreach (var (t, depth) in deadTypes.Take(30))
        {
            System.Console.WriteLine($"  [Type d={depth}] {t.FullName}");
        }

        System.Console.WriteLine($"Potentially dead methods: {deadMethods.Count}");
        foreach (var (m, depth) in deadMethods.Take(30))
        {
            System.Console.WriteLine($"  [Method d={depth}] {m.Signature}");
        }

        System.Console.WriteLine($"Potentially dead fields : {deadFields.Count}");
        foreach (var f in deadFields.Take(30))
        {
            System.Console.WriteLine($"  [Field] {f.FullName}");
        }
    }

    private static void RunCycles(ICodeBase cb)
    {
        System.Console.WriteLine("=== PowerTool: Dependency Cycles ===");
        System.Console.WriteLine($"Assembly Cycles : {cb.AssemblyCycles.Count}");
        foreach (var cyc in cb.AssemblyCycles)
        {
            System.Console.WriteLine("  Cycle: " + string.Join(" <-> ", cyc.Select(a => a.Name)));
        }
        System.Console.WriteLine($"Namespace Cycles: {cb.NamespaceCycles.Count}");
        foreach (var cyc in cb.NamespaceCycles.Take(20))
        {
            System.Console.WriteLine("  Cycle: " + string.Join(" <-> ", cyc.Select(n => n.FullName)));
        }
        System.Console.WriteLine($"Type Cycles     : {cb.TypeCycles.Count}");
        foreach (var cyc in cb.TypeCycles.Take(20))
        {
            System.Console.WriteLine("  Cycle: " + string.Join(" <-> ", cyc.Select(t => t.FullName)));
        }
    }

    private static void RunHotspots(ICodeBase cb)
    {
        System.Console.WriteLine("=== PowerTool: Complexity & Coupling Hotspots ===");
        System.Console.WriteLine("Top 15 Complex Methods:");
        foreach (var m in cb.JustMyCode.Methods.OrderByDescending(m => m.CyclomaticComplexity).ThenByDescending(m => m.NbLinesOfCode).Take(15))
        {
            System.Console.WriteLine($"  CC={m.CyclomaticComplexity,3}  LOC={m.NbLinesOfCode,4}  Nest={m.SourceNestingDepth,2}  {m.Signature}");
        }

        System.Console.WriteLine("\nTop 15 Ranked / Coupled Types:");
        foreach (var t in cb.JustMyCode.Types.OrderByDescending(t => t.Rank).Take(15))
        {
            System.Console.WriteLine($"  Rank={t.Rank,5:F2}  Ca={t.NbTypesUsingMe,3}  Ce={t.NbTypesUsed,3}  LOC={t.NbLinesOfCode,4}  {t.FullName}");
        }
    }

    private static void RunBuildOrder(ICodeBase cb)
    {
        System.Console.WriteLine("=== PowerTool: Assembly Build Order ===");
        if (cb.BuildOrder.Count == 0)
        {
            System.Console.WriteLine("Cannot compute build order due to assembly dependency cycles.");
            return;
        }
        for (var i = 0; i < cb.BuildOrder.Count; i++)
        {
            var a = cb.BuildOrder[i];
            System.Console.WriteLine($"  {i + 1,2}. {a.Name} ({a.TargetFramework}) - {a.NbLinesOfCode} LOC");
        }
    }

    private static void RunDebtSummary(AnalysisEvaluationResult eval)
    {
        var s = eval.DebtSettings;
        var issues = eval.IssuesSet;
        System.Console.WriteLine("=== PowerTool: Technical Debt Breakdown ===");
        System.Console.WriteLine($"Rating         : {issues.DebtRating} ({issues.DebtRatioPercent:F2}%)");
        System.Console.WriteLine($"Total Debt     : {s.FormatManDays(issues.TotalDebt)} ({s.Currency} {s.ComputeCost(issues.TotalDebt)})");
        System.Console.WriteLine($"Annual Interest: {s.FormatManDays(issues.TotalAnnualInterest)}");
        System.Console.WriteLine("\nBy Category:");
        foreach (var grp in issues.ActiveIssues.GroupBy(i => i.Category).OrderByDescending(g => g.Sum(x => x.Debt.TotalMinutes)))
        {
            var sum = grp.Aggregate(Debt.Zero, (acc, i) => acc + i.Debt);
            System.Console.WriteLine($"  {grp.Key,-32} {grp.Count(),4} issues   {s.FormatManDays(sum),10}");
        }
    }

    private static void RunSearch(ICodeBase cb, string pattern)
    {
        var regex = new Regex(pattern, RegexOptions.IgnoreCase);
        System.Console.WriteLine($"=== PowerTool: Search Types matching '{pattern}' ===");
        foreach (var t in cb.JustMyCode.Types.Where(t => regex.IsMatch(t.FullName)).Take(50))
        {
            System.Console.WriteLine($"  [{t.Visibility}] {t.FullName} (LOC={t.NbLinesOfCode}, Methods={t.NbMethods})");
        }
    }

    public static int RunSnapshotDiff(string baselinePath, string currentPath)
    {
        var oldSnap = SnapshotStore.Load(baselinePath);
        var newSnap = SnapshotStore.Load(currentPath);

        var oldKeys = oldSnap.Issues.Where(i => !i.IsSuppressed).Select(i => i.StableKey).ToHashSet(StringComparer.Ordinal);
        var newKeys = newSnap.Issues.Where(i => !i.IsSuppressed).Select(i => i.StableKey).ToHashSet(StringComparer.Ordinal);

        var added = newSnap.Issues.Where(i => !i.IsSuppressed && !oldKeys.Contains(i.StableKey)).ToList();
        var fixedIssues = oldSnap.Issues.Where(i => !i.IsSuppressed && !newKeys.Contains(i.StableKey)).ToList();

        System.Console.WriteLine("=== Snapshot Diff (Technical Debt Evolution) ===");
        System.Console.WriteLine($"Baseline        : {oldSnap.CreatedAt:u} ({oldSnap.TargetPath})");
        System.Console.WriteLine($"Current         : {newSnap.CreatedAt:u} ({newSnap.TargetPath})");
        System.Console.WriteLine($"Lines of Code   : {oldSnap.TotalLinesOfCode} -> {newSnap.TotalLinesOfCode} ({newSnap.TotalLinesOfCode - oldSnap.TotalLinesOfCode:+#;-#;0})");
        System.Console.WriteLine($"Debt Rating     : {oldSnap.DebtRating} -> {newSnap.DebtRating}");
        System.Console.WriteLine($"Total Debt (min): {oldSnap.TotalDebtMinutes:F0} -> {newSnap.TotalDebtMinutes:F0} ({newSnap.TotalDebtMinutes - oldSnap.TotalDebtMinutes:+#;-#;0})");
        System.Console.WriteLine($"Active Issues   : {oldKeys.Count} -> {newKeys.Count} (+{added.Count} added / -{fixedIssues.Count} fixed)");
        return 0;
    }
}
