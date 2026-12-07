using System.Text.Json;
using DIY.NDepend.Analysis;
using DIY.NDepend.Analysis.Discovery;
using DIY.NDepend.Core.Snapshots;
using DIY.NDepend.Core.Trends;
using DIY.NDepend.CQLinq;
using DIY.NDepend.Reporting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace DIY.NDepend.Visual;

public sealed record AnalyzeRequest(
    string TargetPath,
    bool Build = false,
    string? Tfm = null,
    string? BaselinePath = null,
    IReadOnlyList<string>? CoverageFiles = null);

public sealed record QueryRequest(string Query);
public sealed record SaveBaselineRequest(string Path);

public sealed class VisualServerState
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public AnalysisEvaluationResult? Evaluation { get; private set; }
    public ReportPayload? Payload { get; private set; }
    public TrendStoreData? Trends { get; private set; }

    public async Task<ReportPayload> AnalyzeAsync(AnalyzeRequest req, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var engine = new AnalysisEngine();
            var codeBase = await engine.AnalyzeAsync(req.TargetPath, new AnalysisOptions
            {
                BuildBeforeAnalyze = req.Build,
                TargetFrameworkOverride = req.Tfm,
                CoverageFiles = req.CoverageFiles ?? []
            }, ct).ConfigureAwait(false);

            CompareContext? compare = null;
            if (!string.IsNullOrWhiteSpace(req.BaselinePath) && File.Exists(req.BaselinePath))
            {
                compare = new CompareContext(codeBase, SnapshotStore.Load(req.BaselinePath));
            }

            var eval = AnalysisEvaluationService.Evaluate(codeBase, compare);
            var payload = ReportDataBuilder.Build(eval, Trends);

            Evaluation = eval;
            Payload = payload;
            return payload;
        }
        finally
        {
            _gate.Release();
        }
    }
}

public sealed class VisualServerHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    public VisualServerState State { get; }
    public string BaseUrl { get; private set; } = string.Empty;

    private VisualServerHost(WebApplication app, VisualServerState state)
    {
        _app = app;
        State = state;
    }

    public static VisualServerHost Create(int port = 5190)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");

        var app = builder.Build();
        var state = new VisualServerState();
        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        app.MapGet("/", () =>
            Results.Content(WebUiAssets.BuildSpaHtml(state.Payload, liveMode: true), "text/html; charset=utf-8"));

        app.MapGet("/api/health", async (CancellationToken ct) =>
        {
            var sdk = await SdkDiscoveryService.DiscoverAsync(ct).ConfigureAwait(false);
            return Results.Json(new
            {
                status = "ok",
                target = state.Payload?.Summary.TargetPath,
                activeSdk = sdk.ActiveSdkVersion,
                installedSdks = sdk.Sdks.Select(s => s.Version).ToList()
            }, jsonOpts);
        });

        app.MapGet("/api/report", () =>
            state.Payload is null
                ? Results.NotFound(new { error = "No analysis loaded yet." })
                : Results.Json(state.Payload, jsonOpts));

        app.MapPost("/api/analyze", async (AnalyzeRequest req, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.TargetPath))
            {
                return Results.BadRequest("Missing targetPath.");
            }
            try
            {
                var payload = await state.AnalyzeAsync(req, ct).ConfigureAwait(false);
                return Results.Json(payload, jsonOpts);
            }
            catch (Exception ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });

        app.MapPost("/api/query", (QueryRequest req) =>
        {
            var eval = state.Evaluation;
            if (eval is null)
            {
                return Results.BadRequest(new { error = "Analyze a target before running CQLinq queries." });
            }

            var res = CqlinqCompiler.ExecuteInteractive(req.Query, new CqlinqContext
            {
                CodeBase = eval.CodeBase,
                CompareContext = eval.CompareContext,
                DebtSettings = eval.DebtSettings,
                Issues = eval.IssuesSet,
                IssuesDiff = eval.IssuesSetDiff
            });

            return Results.Json(new
            {
                success = res.Success,
                elapsedMs = res.ElapsedMs,
                columns = res.Columns,
                rows = res.Rows,
                totalCount = res.RawItems.Count,
                diagnostics = res.Diagnostics
            }, jsonOpts);
        });

        app.MapGet("/api/query/templates", () =>
        {
            var templates = new List<object>
            {
                new { name = "Top 20 Complex Methods", query = "from m in JustMyCode.Methods\norderby m.CyclomaticComplexity descending\nselect new { m, m.CyclomaticComplexity, m.NbLinesOfCode, m.SourceNestingDepth }" },
                new { name = "Largest Types by LOC", query = "from t in JustMyCode.Types\norderby t.NbLinesOfCode descending\nselect new { t, t.NbLinesOfCode, t.NbMethods, t.LCOMHS, t.Rank }" },
                new { name = "Most Coupled Types (Hubs)", query = "from t in JustMyCode.Types\norderby (t.NbTypesUsed + t.NbTypesUsingMe) descending\nselect new { t, t.NbTypesUsed, t.NbTypesUsingMe, t.Rank }" },
                new { name = "Assembly Coupling & Distance from Main Sequence", query = "from a in Application.Assemblies\nselect new { a, a.NbLinesOfCode, a.Abstractness, a.Instability, a.NormDistFromMainSeq, a.RelationalCohesion }" },
                new { name = "Dead Code Candidates (Types)", query = "from kv in DeadTypes()\nselect new { kv.Key, Depth = kv.Value, kv.Key.NbLinesOfCode }" }
            };
            foreach (var r in BuiltInRulesCatalog.All)
            {
                templates.Add(new { name = $"Rule {r.Id}: {r.Name}", query = r.QueryString });
            }
            return Results.Json(templates, jsonOpts);
        });

        app.MapGet("/api/source", (HttpRequest httpReq) =>
        {
            var eval = state.Evaluation;
            if (eval is null) return Results.NotFound();

            var file = httpReq.Query["file"].ToString();
            var line = int.TryParse(httpReq.Query["line"], out var l) ? l : 1;
            if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) return Results.NotFound();

            var fullRequested = Path.GetFullPath(file);
            var allowed = eval.CodeBase.SourceFiles.Any(sf => string.Equals(Path.GetFullPath(sf), fullRequested, StringComparison.OrdinalIgnoreCase));
            if (!allowed) return Results.Forbid();

            var allLines = File.ReadAllLines(fullRequested);
            var start = Math.Max(0, line - 25);
            var end = Math.Min(allLines.Length - 1, line + 25);
            var slice = new List<object>();
            for (var i = start; i <= end; i++)
            {
                slice.Add(new { number = i + 1, text = allLines[i] });
            }
            return Results.Json(new { file = fullRequested, targetLine = line, lines = slice }, jsonOpts);
        });

        app.MapPost("/api/baseline/save", (SaveBaselineRequest req) =>
        {
            var eval = state.Evaluation;
            if (eval is null) return Results.BadRequest("No analysis loaded.");
            if (string.IsNullOrWhiteSpace(req.Path)) return Results.BadRequest("Missing path.");
            SnapshotStore.Save(req.Path, SnapshotStore.CreateFrom(eval.CodeBase, eval.IssuesSet));
            return Results.Ok(new { saved = Path.GetFullPath(req.Path) });
        });

        app.MapGet("/api/export/html", () =>
        {
            if (state.Evaluation is null) return Results.NotFound("No analysis loaded.");
            var html = HtmlReportGenerator.Generate(state.Evaluation, state.Trends);
            return Results.File(System.Text.Encoding.UTF8.GetBytes(html), "text/html", "NDependReport.html");
        });

        app.MapGet("/api/export/sarif", () =>
        {
            if (state.Evaluation is null) return Results.NotFound("No analysis loaded.");
            var sarif = SarifReportGenerator.Generate(state.Evaluation);
            return Results.File(System.Text.Encoding.UTF8.GetBytes(sarif), "application/sarif+json", "report.sarif");
        });

        return new VisualServerHost(app, state);
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        await _app.StartAsync(ct).ConfigureAwait(false);
        BaseUrl = _app.Urls.First();
    }

    public async Task WaitForShutdownAsync(CancellationToken ct = default)
    {
        await _app.WaitForShutdownAsync(ct).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }
}
