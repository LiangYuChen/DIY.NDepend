using System.Text.Json;
using DIY.NDepend.Analysis;
using DIY.NDepend.Analysis.Discovery;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.Project;
using DIY.NDepend.Core.Snapshots;
using DIY.NDepend.Core.TechnicalDebt;
using DIY.NDepend.Core.Trends;
using DIY.NDepend.CQLinq;
using DIY.NDepend.Reporting;

namespace DIY.NDepend.Console;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "/help" or "/?")
        {
            PrintHelp();
            return 0;
        }

        if (args[0] is "-v" or "--version")
        {
            System.Console.WriteLine("DIY.NDepend.Console 1.0.0 (.NET " + Environment.Version + ")");
            return 0;
        }

        var cmd = args[0].ToLowerInvariant();
        var rest = args[1..];

        try
        {
            return cmd switch
            {
                "analyze" => await HandleAnalyzeAsync(rest).ConfigureAwait(false),
                "query" => await HandleQueryAsync(rest).ConfigureAwait(false),
                "init" => HandleInit(rest),
                "diff" => HandleDiff(rest),
                "trends" => HandleTrends(rest),
                "powertools" => await HandlePowerToolsAsync(rest).ConfigureAwait(false),
                "sdks" => await HandleSdksAsync().ConfigureAwait(false),
                _ => File.Exists(args[0]) || Directory.Exists(args[0])
                    ? await HandleAnalyzeAsync(args).ConfigureAwait(false)
                    : UnknownCommand(cmd)
            };
        }
        catch (Exception ex)
        {
            WriteColored(ConsoleColor.Red, $"Error: {ex.Message}");
            return 2;
        }
    }

    private static int UnknownCommand(string cmd)
    {
        System.Console.Error.WriteLine($"Unknown command '{cmd}'. Run with --help for usage.");
        return 2;
    }

    private static async Task<int> HandleAnalyzeAsync(string[] args)
    {
        string? target = null;
        string? outDir = null;
        string? baselinePath = null;
        string? trendsPath = null;
        string? configPath = null;
        string? tfm = null;
        string? rulesPath = null;
        var formats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "html", "json", "sarif", "md", "xml" };
        var coverageFiles = new List<string>();
        var build = false;
        var saveBaseline = false;
        var failOnGate = true;
        var quiet = false;

        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a.ToLowerInvariant())
            {
                case "--out" or "-o": outDir = NextArg(args, ref i, a); break;
                case "--baseline" or "-b": baselinePath = NextArg(args, ref i, a); break;
                case "--trends": trendsPath = NextArg(args, ref i, a); break;
                case "--config" or "-c": configPath = NextArg(args, ref i, a); break;
                case "--tfm": tfm = NextArg(args, ref i, a); break;
                case "--rules": rulesPath = NextArg(args, ref i, a); break;
                case "--coverage": coverageFiles.Add(NextArg(args, ref i, a)); break;
                case "--format":
                    formats = NextArg(args, ref i, a).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    break;
                case "--build": build = true; break;
                case "--save-baseline": saveBaseline = true; break;
                case "--fail-on-gate": failOnGate = true; break;
                case "--no-fail": failOnGate = false; break;
                case "--quiet" or "-q": quiet = true; break;
                default:
                    if (!a.StartsWith('-')) target ??= a;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(target))
        {
            if (!string.IsNullOrWhiteSpace(configPath)) target = configPath;
            else throw new ArgumentException("Missing <target> path for 'analyze'.");
        }

        DiyNDependProject? projectCfg = null;
        if (!string.IsNullOrWhiteSpace(configPath) && File.Exists(configPath))
        {
            projectCfg = DiyNDependProject.Load(configPath);
        }
        else if (target.EndsWith(".diydproj", StringComparison.OrdinalIgnoreCase) || target.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            projectCfg = DiyNDependProject.Load(target);
        }
        else if (target.EndsWith(".ndproj", StringComparison.OrdinalIgnoreCase))
        {
            projectCfg = NdProjImporter.Import(target);
        }

        outDir ??= projectCfg?.OutputDirectory ?? Path.Combine(Directory.GetCurrentDirectory(), "ndepend-out");
        baselinePath ??= projectCfg?.BaselineSnapshotPath;
        trendsPath ??= projectCfg?.TrendStorePath ?? Path.Combine(outDir, "trends.json");
        tfm ??= projectCfg?.TargetFrameworkOverride;
        build |= projectCfg?.BuildBeforeAnalyze ?? false;
        if (projectCfg is not null) coverageFiles.AddRange(projectCfg.CoverageFiles);

        var engine = new AnalysisEngine();
        var codeBase = await engine.AnalyzeAsync(target, new AnalysisOptions
        {
            BuildBeforeAnalyze = build,
            TargetFrameworkOverride = tfm,
            CoverageFiles = coverageFiles
        }).ConfigureAwait(false);

        CompareContext? compareCtx = null;
        if (!string.IsNullOrWhiteSpace(baselinePath))
        {
            if (File.Exists(baselinePath))
            {
                var baselineSnapshot = SnapshotStore.Load(baselinePath);
                compareCtx = new CompareContext(codeBase, baselineSnapshot);
            }
            else if (!quiet)
            {
                WriteColored(ConsoleColor.Yellow, $"Warning: Baseline snapshot not found at '{baselinePath}'.");
            }
        }

        var extraRules = new List<RuleDefinition>();
        if (!string.IsNullOrWhiteSpace(rulesPath))
        {
            extraRules.AddRange(AnalysisEvaluationService.LoadCustomRulesFromPath(rulesPath));
        }
        if (projectCfg is not null)
        {
            foreach (var rf in projectCfg.CustomRuleFiles)
            {
                extraRules.AddRange(AnalysisEvaluationService.LoadCustomRulesFromPath(rf));
            }
        }

        var disabledIds = projectCfg?.DisabledRuleIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var eval = AnalysisEvaluationService.Evaluate(
            codeBase,
            compareCtx,
            projectCfg?.DebtSettings,
            extraRules,
            disabledIds);

        // Log trend point
        TrendStoreData? trendData = null;
        if (!string.IsNullOrWhiteSpace(trendsPath))
        {
            var store = new TrendStore(trendsPath, Path.GetFileName(codeBase.TargetPath));
            store.AppendPoint(BuiltInTrendMetricsCatalog.CreatePoint(codeBase, eval.IssuesSet));
            store.Save();
            trendData = store.Data;
        }

        // Write artifacts
        Directory.CreateDirectory(outDir);
        var generatedFiles = new List<string>();

        if (formats.Contains("html"))
        {
            var htmlPath = Path.Combine(outDir, "NDependReport.html");
            await File.WriteAllTextAsync(htmlPath, HtmlReportGenerator.Generate(eval, trendData)).ConfigureAwait(false);
            generatedFiles.Add(htmlPath);
        }
        if (formats.Contains("json"))
        {
            var jsonPath = Path.Combine(outDir, "report.json");
            await File.WriteAllTextAsync(jsonPath, JsonReportGenerator.Generate(eval, trendData)).ConfigureAwait(false);
            generatedFiles.Add(jsonPath);
        }
        if (formats.Contains("sarif"))
        {
            var sarifPath = Path.Combine(outDir, "report.sarif");
            await File.WriteAllTextAsync(sarifPath, SarifReportGenerator.Generate(eval)).ConfigureAwait(false);
            generatedFiles.Add(sarifPath);
        }
        if (formats.Contains("md"))
        {
            var mdPath = Path.Combine(outDir, "report.md");
            await File.WriteAllTextAsync(mdPath, MarkdownReportGenerator.Generate(eval)).ConfigureAwait(false);
            generatedFiles.Add(mdPath);
        }
        if (formats.Contains("xml"))
        {
            var xmlPath = Path.Combine(outDir, "report.xml");
            await File.WriteAllTextAsync(xmlPath, XmlReportGenerator.Generate(eval)).ConfigureAwait(false);
            generatedFiles.Add(xmlPath);
        }

        if (saveBaseline)
        {
            var snapPath = Path.Combine(outDir, "snapshot.ndsnapshot");
            SnapshotStore.Save(snapPath, SnapshotStore.CreateFrom(codeBase, eval.IssuesSet));
            generatedFiles.Add(snapPath);
        }

        if (!quiet)
        {
            PrintSummary(eval, generatedFiles);
        }

        return failOnGate && eval.IssuesSet.AnyQualityGateFailed ? 1 : 0;
    }

    private static async Task<int> HandleQueryAsync(string[] args)
    {
        string? target = null;
        string? queryText = null;
        string? filePath = null;
        string? tfm = null;
        var build = false;
        var jsonOut = false;

        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a.ToLowerInvariant())
            {
                case "--file" or "-f": filePath = NextArg(args, ref i, a); break;
                case "--tfm": tfm = NextArg(args, ref i, a); break;
                case "--build": build = true; break;
                case "--json": jsonOut = true; break;
                default:
                    if (!a.StartsWith('-'))
                    {
                        if (target is null) target = a;
                        else queryText ??= a;
                    }
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(target)) throw new ArgumentException("Missing <target> for 'query'.");
        if (!string.IsNullOrWhiteSpace(filePath)) queryText = await File.ReadAllTextAsync(filePath).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(queryText)) throw new ArgumentException("Missing CQLinq query text or --file.");

        var engine = new AnalysisEngine();
        var codeBase = await engine.AnalyzeAsync(target, new AnalysisOptions
        {
            BuildBeforeAnalyze = build,
            TargetFrameworkOverride = tfm
        }).ConfigureAwait(false);

        var result = CqlinqCompiler.ExecuteInteractive(queryText, new CqlinqContext { CodeBase = codeBase });
        if (!result.Success)
        {
            foreach (var d in result.Diagnostics)
            {
                WriteColored(ConsoleColor.Red, $"Line {d.Line}:{d.Column} [{d.Severity}] {d.Message}");
            }
            return 2;
        }

        if (jsonOut)
        {
            System.Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        System.Console.WriteLine($"Query executed in {result.ElapsedMs} ms — {result.RawItems.Count} row(s)");
        if (result.Rows.Count == 0) return 0;

        var widths = result.Columns.ToDictionary(
            c => c,
            c => Math.Min(64, Math.Max(c.Length, result.Rows.Max(r => (r.GetValueOrDefault(c)?.ToString() ?? "").Length))));

        System.Console.WriteLine(string.Join(" | ", result.Columns.Select(c => c.PadRight(widths[c]))));
        System.Console.WriteLine(string.Join("-+-", result.Columns.Select(c => new string('-', widths[c]))));
        foreach (var row in result.Rows)
        {
            System.Console.WriteLine(string.Join(" | ", result.Columns.Select(c =>
            {
                var s = row.GetValueOrDefault(c)?.ToString() ?? "";
                return s.Length > 64 ? s[..61] + "..." : s.PadRight(widths[c]);
            })));
        }
        return 0;
    }

    private static int HandleInit(string[] args)
    {
        if (args.Length == 0) throw new ArgumentException("Usage: init <target> [--out diyndepend.json]");
        var target = Path.GetFullPath(args[0]);
        var outFile = "diyndepend.json";
        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] is "--out" or "-o") outFile = NextArg(args, ref i, args[i]);
        }

        var cfg = new DiyNDependProject
        {
            Name = Path.GetFileNameWithoutExtension(target),
            TargetPaths = [target],
            OutputDirectory = "ndepend-out",
            TrendStorePath = "ndepend-out/trends.json"
        };
        cfg.Save(outFile);
        System.Console.WriteLine($"Created DIY.NDepend config: {Path.GetFullPath(outFile)}");
        return 0;
    }

    private static int HandleDiff(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("Usage: diff <baseline.ndsnapshot> <current.ndsnapshot>");
        return PowerToolsRunner.RunSnapshotDiff(args[0], args[1]);
    }

    private static int HandleTrends(string[] args)
    {
        if (args.Length < 1) throw new ArgumentException("Usage: trends <trends.json>");
        var store = new TrendStore(args[0]);
        System.Console.WriteLine($"Trend Store: {store.FilePath} ({store.Data.DataPoints.Count} points)");
        foreach (var p in store.Data.DataPoints)
        {
            System.Console.WriteLine($"  {p.Timestamp:u} | LOC={p.Metrics.GetValueOrDefault("LinesOfCode"),6} | Issues={p.Metrics.GetValueOrDefault("TotalIssues"),4} | Debt={p.Metrics.GetValueOrDefault("TechnicalDebtHours"),5:F1}h | Cov={p.Metrics.GetValueOrDefault("PercentageCoverage"),5:F1}%");
        }
        return 0;
    }

    private static async Task<int> HandlePowerToolsAsync(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("Usage: powertools <deadcode|cycles|debt|hotspots|buildorder|search> <target> [pattern]");
        var tool = args[0];
        var target = args[1];
        string? extra = null;
        string? tfm = null;
        var build = false;
        for (var i = 2; i < args.Length; i++)
        {
            if (args[i] == "--build") build = true;
            else if (args[i] == "--tfm") tfm = NextArg(args, ref i, "--tfm");
            else if (!args[i].StartsWith('-')) extra ??= args[i];
        }
        return await PowerToolsRunner.RunAsync(tool, target, extra, build, tfm, CancellationToken.None).ConfigureAwait(false);
    }

    private static async Task<int> HandleSdksAsync()
    {
        var env = await SdkDiscoveryService.DiscoverAsync().ConfigureAwait(false);
        System.Console.WriteLine($"Active .NET SDK : {env.ActiveSdkVersion}");
        System.Console.WriteLine($"Runtime         : {env.RuntimeDescription}");
        System.Console.WriteLine("\nInstalled SDKs:");
        foreach (var sdk in env.Sdks) System.Console.WriteLine($"  {sdk.Version,-16} [{sdk.Path}]");
        System.Console.WriteLine("\nInstalled Runtimes:");
        foreach (var rt in env.Runtimes) System.Console.WriteLine($"  {rt.Framework,-30} {rt.Version,-12} [{rt.Path}]");
        return 0;
    }

    private static void PrintSummary(AnalysisEvaluationResult eval, IReadOnlyList<string> generatedFiles)
    {
        var cb = eval.CodeBase;
        var issues = eval.IssuesSet;
        var s = eval.DebtSettings;

        System.Console.WriteLine();
        WriteColored(ConsoleColor.Cyan, $"=== DIY.NDepend Analysis Summary: {Path.GetFileName(cb.TargetPath)} ===");
        System.Console.WriteLine($"Active .NET SDK : {cb.SdkVersion}");
        System.Console.WriteLine($"Assemblies      : {cb.Application.Assemblies.Count} application, {cb.ThirdParty.Assemblies.Count} third-party");
        System.Console.WriteLine($"Code Elements   : {cb.JustMyCode.Namespaces.Count} namespaces, {cb.JustMyCode.Types.Count} types, {cb.JustMyCode.Methods.Count} methods");
        System.Console.WriteLine($"Lines of Code   : {issues.TotalApplicationLoc} logical LOC ({cb.Application.Assemblies.Sum(a => a.NbLinesOfComment)} comment lines)");
        if (cb.CoverageDataAvailable)
        {
            var cov = cb.Application.Assemblies.Sum(a => a.NbLinesOfCodeCovered);
            var ncov = cb.Application.Assemblies.Sum(a => a.NbLinesOfCodeNotCovered);
            var pct = cov + ncov == 0 ? 0.0 : 100.0 * cov / (cov + ncov);
            System.Console.WriteLine($"Test Coverage   : {pct:F1}% ({cov}/{cov + ncov} lines)");
        }

        var ratingColor = issues.DebtRating switch
        {
            DebtRating.A or DebtRating.B => ConsoleColor.Green,
            DebtRating.C => ConsoleColor.Yellow,
            _ => ConsoleColor.Red
        };
        WriteColored(ratingColor, $"Debt Rating     : {issues.DebtRating} ({issues.DebtRatioPercent:F2}% of rewrite effort)");
        System.Console.WriteLine($"Technical Debt  : {s.FormatManDays(issues.TotalDebt)} (Annual Interest: {s.FormatManDays(issues.TotalAnnualInterest)})");
        System.Console.WriteLine($"Rules Violated  : {issues.RulesViolatedCount} / {issues.RuleResults.Count} ({issues.CriticalRulesViolatedCount} critical)");
        System.Console.WriteLine($"Active Issues   : {issues.ActiveIssues.Count} (Blocker={issues.ActiveIssues.Count(i => i.Severity == Severity.Blocker)}, Critical={issues.ActiveIssues.Count(i => i.Severity == Severity.Critical)}, High={issues.ActiveIssues.Count(i => i.Severity == Severity.High)}, Medium={issues.ActiveIssues.Count(i => i.Severity == Severity.Medium)}, Low={issues.ActiveIssues.Count(i => i.Severity == Severity.Low)})");

        if (eval.IssuesSetDiff is { } diff)
        {
            System.Console.WriteLine($"Baseline Diff   : +{diff.AddedIssues.Count} added / -{diff.FixedIssues.Count} fixed (Debt delta: {diff.DebtDelta.TotalMinutes:+#;-#;0} min)");
        }

        System.Console.WriteLine($"Cycles          : Assembly={cb.AssemblyCycles.Count}, Namespace={cb.NamespaceCycles.Count}, Type={cb.TypeCycles.Count}");

        System.Console.WriteLine("\nQuality Gates:");
        foreach (var q in issues.QualityGates)
        {
            var c = q.Status switch
            {
                QualityGateStatus.Pass => ConsoleColor.Green,
                QualityGateStatus.Warn => ConsoleColor.Yellow,
                _ => ConsoleColor.Red
            };
            WriteColored(c, $"  [{q.Status.ToString().ToUpperInvariant(),-4}] {q.Definition.Name,-38} {q.ValueString}");
        }

        System.Console.WriteLine("\nGenerated Reports:");
        foreach (var f in generatedFiles)
        {
            System.Console.WriteLine($"  {Path.GetFullPath(f)}");
        }
    }

    private static void WriteColored(ConsoleColor color, string text)
    {
        var prev = System.Console.ForegroundColor;
        System.Console.ForegroundColor = color;
        System.Console.WriteLine(text);
        System.Console.ForegroundColor = prev;
    }

    private static string NextArg(string[] args, ref int index, string flag)
    {
        if (index + 1 >= args.Length) throw new ArgumentException($"Missing value after {flag}");
        return args[++index];
    }

    private static void PrintHelp()
    {
        System.Console.WriteLine("""
DIY.NDepend.Console - Modern .NET Static Analysis, Architecture & CQLinq CLI

Commands:
  analyze <target> [options]    Analyze .slnx, .sln, .csproj, .diydproj, .ndproj, folder, or .dll
    --out, -o <dir>             Output directory (default: ./ndepend-out)
    --build                     Run dotnet build before analyzing
    --tfm <tfm>                 Select target framework for multi-targeted projects (e.g. net9.0, net10.0)
    --baseline, -b <snapshot>   Compare against baseline .ndsnapshot
    --save-baseline             Save current snapshot.ndsnapshot in output directory
    --coverage <xml>            Import Cobertura / OpenCover / VS coverage XML (repeatable)
    --format <list>             Comma-separated: html,json,sarif,md,xml
    --trends <path>             Append trend point to trends.json
    --rules <fileOrDir>         Load extra .cqlinq rule files
    --no-fail                   Always exit 0 even when Quality Gates fail

  query <target> "<cqlinq>"     Execute an ad-hoc CQLinq query (--file <path>, --json, --build, --tfm)
  init <target>                 Create a starter diyndepend.json project config
  diff <base> <current>         Compare two .ndsnapshot files
  trends <trends.json>          Display historical trend metrics
  powertools <tool> <target>    Run PowerTool (deadcode, cycles, debt, hotspots, buildorder, search)
  sdks                          List dynamically discovered .NET SDKs and runtimes
""");
    }
}
