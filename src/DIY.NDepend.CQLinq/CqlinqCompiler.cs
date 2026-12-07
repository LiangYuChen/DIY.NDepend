using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.TechnicalDebt;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DIY.NDepend.CQLinq;

public sealed record CqlinqDiagnostic(string Severity, int Line, int Column, string Message);

public sealed class CqlinqQueryResult
{
    public bool Success { get; init; }
    public double ElapsedMs { get; init; }
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows { get; init; } = [];
    public IReadOnlyList<object?> RawItems { get; init; } = [];
    public object? ScalarValue { get; init; }
    public IReadOnlyList<CqlinqDiagnostic> Diagnostics { get; init; } = [];
    public ParsedCqlinqQuery? Parsed { get; init; }
}

public sealed class CompiledQueryBatch : IDisposable
{
    private readonly CollectibleLoadContext? _alc;
    private readonly CqlinqExecutionBase? _instance;
    private readonly Dictionary<string, Func<object?>> _delegates = new(StringComparer.Ordinal);
    public Dictionary<string, IReadOnlyList<CqlinqDiagnostic>> ErrorsByKey { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, ParsedCqlinqQuery> ParsedByKey { get; } = new(StringComparer.Ordinal);

    internal CompiledQueryBatch(
        CollectibleLoadContext? alc,
        CqlinqExecutionBase? instance,
        Dictionary<string, Func<object?>> delegates)
    {
        _alc = alc;
        _instance = instance;
        _delegates = delegates;
    }

    public bool TryExecute(string key, CqlinqContext context, out object? rawResult, out string? error)
    {
        if (ErrorsByKey.TryGetValue(key, out var diags))
        {
            rawResult = null;
            error = string.Join("; ", diags.Select(d => d.Message));
            return false;
        }

        if (!_delegates.TryGetValue(key, out var fn) || _instance is null)
        {
            rawResult = null;
            error = $"Compiled query key '{key}' not found.";
            return false;
        }

        try
        {
            _instance.Context = context;
            rawResult = fn();
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            rawResult = null;
            error = ex.InnerException?.Message ?? ex.Message;
            return false;
        }
    }

    public void Dispose()
    {
        _delegates.Clear();
        _alc?.Unload();
    }
}

internal sealed class CollectibleLoadContext : AssemblyLoadContext
{
    public CollectibleLoadContext() : base(isCollectible: true) { }
    protected override Assembly? Load(AssemblyName assemblyName) => null;
}

public static class CqlinqCompiler
{
    private static readonly Lazy<IReadOnlyList<MetadataReference>> DefaultReferences = new(BuildMetadataReferences);
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    private static IReadOnlyList<MetadataReference> BuildMetadataReferences()
    {
        var refs = new List<MetadataReference>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (var path in tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (File.Exists(path) && seen.Add(path))
                {
                    refs.Add(MetadataReference.CreateFromFile(path));
                }
            }
        }

        foreach (var asm in new[] { typeof(ICodeBase).Assembly, typeof(CqlinqExecutionBase).Assembly })
        {
            if (!string.IsNullOrEmpty(asm.Location) && File.Exists(asm.Location) && seen.Add(asm.Location))
            {
                refs.Add(MetadataReference.CreateFromFile(asm.Location));
            }
        }

        return refs;
    }

    public static CompiledQueryBatch CompileBatch(IReadOnlyList<(string Key, string Query)> queries)
    {
        var parsedList = queries.Select(q => (q.Key, Parsed: CqlinqPreprocessor.Parse(q.Query))).ToList();
        var batch = CompileAllInOne(parsedList);
        if (batch is not null)
        {
            foreach (var item in parsedList) batch.ParsedByKey[item.Key] = item.Parsed;
            return batch;
        }

        // Fallback: compile each query individually so one invalid user query does not break valid ones
        var errors = new Dictionary<string, IReadOnlyList<CqlinqDiagnostic>>(StringComparer.Ordinal);
        var valid = new List<(string Key, ParsedCqlinqQuery Parsed)>();

        foreach (var item in parsedList)
        {
            var singleResult = TryCompileSingleInternal(item.Key, item.Parsed);
            if (singleResult.Diagnostics.Count > 0)
            {
                errors[item.Key] = singleResult.Diagnostics;
            }
            else
            {
                valid.Add(item);
            }
        }

        var partialBatch = valid.Count > 0
            ? CompileAllInOne(valid) ?? new CompiledQueryBatch(null, null, [])
            : new CompiledQueryBatch(null, null, []);

        foreach (var (k, d) in errors) partialBatch.ErrorsByKey[k] = d;
        foreach (var item in parsedList) partialBatch.ParsedByKey[item.Key] = item.Parsed;
        return partialBatch;
    }

    public static CqlinqQueryResult ExecuteInteractive(string rawQuery, CqlinqContext context, int maxRows = 1000)
    {
        var sw = Stopwatch.StartNew();
        var parsed = CqlinqPreprocessor.Parse(rawQuery);
        using var batch = CompileBatch([("interactive", rawQuery)]);

        if (batch.ErrorsByKey.TryGetValue("interactive", out var diags))
        {
            sw.Stop();
            return new CqlinqQueryResult
            {
                Success = false,
                ElapsedMs = sw.Elapsed.TotalMilliseconds,
                Diagnostics = diags,
                Parsed = parsed
            };
        }

        if (!batch.TryExecute("interactive", context, out var rawResult, out var runtimeError))
        {
            sw.Stop();
            return new CqlinqQueryResult
            {
                Success = false,
                ElapsedMs = sw.Elapsed.TotalMilliseconds,
                Diagnostics = [new CqlinqDiagnostic("Error", 1, 1, runtimeError ?? "Query execution failed.")],
                Parsed = parsed
            };
        }

        var (columns, rows, rawItems, scalar) = MaterializeResult(rawResult, maxRows);
        sw.Stop();

        return new CqlinqQueryResult
        {
            Success = true,
            ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            Columns = columns,
            Rows = rows,
            RawItems = rawItems,
            ScalarValue = scalar,
            Parsed = parsed
        };
    }

    private static (List<string> Columns, List<IReadOnlyDictionary<string, object?>> Rows, List<object?> RawItems, object? Scalar)
        MaterializeResult(object? rawResult, int maxRows)
    {
        var columns = new List<string>();
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        var rawItems = new List<object?>();

        if (rawResult is null) return (columns, rows, rawItems, null);

        if (rawResult is string || rawResult.GetType().IsValueType)
        {
            columns.Add("Value");
            rows.Add(new Dictionary<string, object?> { ["Value"] = FormatCellValue(rawResult) });
            rawItems.Add(rawResult);
            return (columns, rows, rawItems, rawResult);
        }

        if (rawResult is IEnumerable enumerable)
        {
            PropertyInfo[]? cachedProps = null;
            var count = 0;
            foreach (var item in enumerable)
            {
                rawItems.Add(item);
                if (count >= maxRows)
                {
                    count++;
                    continue;
                }

                if (item is null)
                {
                    if (columns.Count == 0) columns.Add("Value");
                    rows.Add(new Dictionary<string, object?> { ["Value"] = null });
                }
                else if (item is ICodeElement elem)
                {
                    if (columns.Count == 0)
                    {
                        columns.AddRange(["Name", "FullName", "Kind", "Assembly"]);
                    }
                    rows.Add(new Dictionary<string, object?>
                    {
                        ["Name"] = elem.Name,
                        ["FullName"] = elem.FullName,
                        ["Kind"] = GetElementKind(elem),
                        ["Assembly"] = (elem as IMember)?.ParentAssembly.Name ?? (elem as INamespace)?.ParentAssembly.Name ?? elem.AsAssembly?.Name ?? ""
                    });
                }
                else if (item is string || item.GetType().IsValueType)
                {
                    if (columns.Count == 0) columns.Add("Value");
                    rows.Add(new Dictionary<string, object?> { ["Value"] = FormatCellValue(item) });
                }
                else
                {
                    cachedProps ??= item.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
                    if (columns.Count == 0)
                    {
                        foreach (var p in cachedProps) columns.Add(p.Name);
                    }
                    var row = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (var p in cachedProps)
                    {
                        row[p.Name] = FormatCellValue(p.GetValue(item));
                    }
                    rows.Add(row);
                }
                count++;
            }
            return (columns, rows, rawItems, null);
        }

        columns.Add("Value");
        rows.Add(new Dictionary<string, object?> { ["Value"] = FormatCellValue(rawResult) });
        rawItems.Add(rawResult);
        return (columns, rows, rawItems, rawResult);
    }

    public static string GetElementKind(ICodeElement elem) => elem switch
    {
        IAssembly => "Assembly",
        INamespace => "Namespace",
        IType => "Type",
        IMethod => "Method",
        IField => "Field",
        _ => "CodeElement"
    };

    public static object? FormatCellValue(object? val) => val switch
    {
        null => null,
        ICodeElement ce => ce.FullName,
        Debt d => $"{Math.Round(d.TotalMinutes, 1)} min",
        AnnualInterest ai => $"{Math.Round(ai.TotalMinutes, 1)} min/yr",
        TimeSpan ts => $"{Math.Round(ts.TotalMinutes, 1)} min",
        Enum e => e.ToString(),
        _ => val
    };

    private static CompiledQueryBatch? CompileAllInOne(IReadOnlyList<(string Key, ParsedCqlinqQuery Parsed)> items)
    {
        var source = GenerateBatchSource(items);
        var tree = CSharpSyntaxTree.ParseText(source, ParseOptions);
        var compilation = CSharpCompilation.Create(
            $"DiyCqlinqBatch_{Guid.NewGuid():N}",
            [tree],
            DefaultReferences.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release));

        using var ms = new MemoryStream();
        var emitResult = compilation.Emit(ms);
        if (!emitResult.Success)
        {
            return null;
        }

        ms.Position = 0;
        var alc = new CollectibleLoadContext();
        var asm = alc.LoadFromStream(ms);
        var containerType = asm.GetType("DIY.NDepend.CQLinq.Dynamic.QueryContainer")!;
        var instance = (CqlinqExecutionBase)Activator.CreateInstance(containerType)!;

        var delegates = new Dictionary<string, Func<object?>>(StringComparer.Ordinal);
        for (var i = 0; i < items.Count; i++)
        {
            var method = containerType.GetMethod($"Execute_{i}")!;
            delegates[items[i].Key] = (Func<object?>)Delegate.CreateDelegate(typeof(Func<object?>), instance, method);
        }

        return new CompiledQueryBatch(alc, instance, delegates);
    }

    private static (bool Success, IReadOnlyList<CqlinqDiagnostic> Diagnostics) TryCompileSingleInternal(string key, ParsedCqlinqQuery parsed)
    {
        var source = GenerateBatchSource([(key, parsed)]);
        var tree = CSharpSyntaxTree.ParseText(source, ParseOptions);
        var compilation = CSharpCompilation.Create(
            $"DiyCqlinqCheck_{Guid.NewGuid():N}",
            [tree],
            DefaultReferences.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diags = compilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d =>
            {
                var pos = d.Location.GetLineSpan().StartLinePosition;
                return new CqlinqDiagnostic("Error", Math.Max(1, pos.Line - 15), pos.Character + 1, d.GetMessage());
            })
            .ToList();

        return (diags.Count == 0, diags);
    }

    private static string GenerateBatchSource(IReadOnlyList<(string Key, ParsedCqlinqQuery Parsed)> items)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Linq;");
        sb.AppendLine("using DIY.NDepend.Core.CodeModel;");
        sb.AppendLine("using DIY.NDepend.Core.Algorithms;");
        sb.AppendLine("using DIY.NDepend.Core.Issues;");
        sb.AppendLine("using DIY.NDepend.Core.Snapshots;");
        sb.AppendLine("using DIY.NDepend.Core.TechnicalDebt;");
        sb.AppendLine("using DIY.NDepend.CQLinq;");
        sb.AppendLine("using static DIY.NDepend.Core.TechnicalDebt.DebtExtensions;");
        sb.AppendLine();
        sb.AppendLine("namespace DIY.NDepend.CQLinq.Dynamic;");
        sb.AppendLine("public sealed class QueryContainer : CqlinqExecutionBase");
        sb.AppendLine("{");

        for (var i = 0; i < items.Count; i++)
        {
            sb.AppendLine($"    public object? Execute_{i}()");
            sb.AppendLine("    {");
            foreach (var line in items[i].Parsed.CSharpBody.Split('\n'))
            {
                sb.AppendLine("        " + line.TrimEnd('\r'));
            }
            sb.AppendLine("    }");
        }

        sb.AppendLine("}");
        return sb.ToString();
    }
}
