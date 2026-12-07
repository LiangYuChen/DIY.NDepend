using System.Collections;
using System.Reflection;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.Snapshots;
using DIY.NDepend.Core.TechnicalDebt;

namespace DIY.NDepend.CQLinq;

public sealed class AnalysisEvaluationResult
{
    public required ICodeBase CodeBase { get; init; }
    public required IssuesSet IssuesSet { get; init; }
    public IssuesSetDiff? IssuesSetDiff { get; init; }
    public CompareContext? CompareContext { get; init; }
    public required DebtSettings DebtSettings { get; init; }
    public TimeSpan EvaluationDuration { get; init; }
}

public static class AnalysisEvaluationService
{
    public static AnalysisEvaluationResult Evaluate(
        ICodeBase codeBase,
        CompareContext? compareContext = null,
        DebtSettings? debtSettings = null,
        IEnumerable<RuleDefinition>? additionalRules = null,
        ISet<string>? disabledRuleIds = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var settings = debtSettings ?? new DebtSettings();

        var rules = new List<RuleDefinition>(BuiltInRulesCatalog.All);
        if (additionalRules is not null) rules.AddRange(additionalRules);

        var activeRules = rules
            .Where(r => r.IsEnabled && (disabledRuleIds is null || !disabledRuleIds.Contains(r.Id)))
            .ToList();

        var gates = BuiltInQualityGatesCatalog.All.ToList();

        var batchItems = new List<(string Key, string Query)>();
        foreach (var r in activeRules) batchItems.Add(($"rule:{r.Id}", r.QueryString));
        foreach (var g in gates) batchItems.Add(($"gate:{g.Id}", g.QueryString));

        using var compiledBatch = CqlinqCompiler.CompileBatch(batchItems);

        var context = new CqlinqContext
        {
            CodeBase = codeBase,
            CompareContext = compareContext,
            DebtSettings = settings
        };

        var ruleResults = new List<RuleEvaluationResult>(activeRules.Count);
        var allIssues = new List<IssueRecord>();

        foreach (var rule in activeRules)
        {
            var key = $"rule:{rule.Id}";
            if (!compiledBatch.TryExecute(key, context, out var rawResult, out var err))
            {
                ruleResults.Add(new RuleEvaluationResult
                {
                    Rule = rule,
                    HasCompilationError = compiledBatch.ErrorsByKey.ContainsKey(key),
                    HasExecutionError = !compiledBatch.ErrorsByKey.ContainsKey(key),
                    ErrorMessage = err
                });
                continue;
            }

            var issues = ExtractIssues(rule, rawResult, codeBase);
            allIssues.AddRange(issues);
            ruleResults.Add(new RuleEvaluationResult
            {
                Rule = rule,
                Issues = issues
            });
        }

        var totalLoc = codeBase.Application.Assemblies.Sum(a => a.NbLinesOfCode);
        var preliminaryIssuesSet = new IssuesSet
        {
            RuleResults = ruleResults,
            AllIssues = allIssues,
            TotalApplicationLoc = totalLoc
        };
        var debtRating = settings.ComputeRating(preliminaryIssuesSet.TotalDebt, totalLoc);
        var debtRatio = settings.ComputeDebtRatioPercent(preliminaryIssuesSet.TotalDebt, totalLoc);

        var preliminaryWithMetrics = new IssuesSet
        {
            RuleResults = ruleResults,
            AllIssues = allIssues,
            TotalApplicationLoc = totalLoc,
            DebtRating = debtRating,
            DebtRatioPercent = debtRatio
        };

        IssuesSetDiff? diff = null;
        if (compareContext is not null)
        {
            diff = compareContext.ComputeIssuesDiff(preliminaryWithMetrics);
        }

        context.Issues = preliminaryWithMetrics;
        context.IssuesDiff = diff;

        var gateResults = new List<QualityGateResult>(gates.Count);
        foreach (var gate in gates)
        {
            var key = $"gate:{gate.Id}";
            if (!compiledBatch.TryExecute(key, context, out var rawVal, out var err))
            {
                gateResults.Add(new QualityGateResult
                {
                    Definition = gate,
                    Status = QualityGateStatus.Pass,
                    Value = null,
                    ValueString = "Error",
                    ErrorMessage = err
                });
                continue;
            }

            double? numVal = rawVal switch
            {
                null => null,
                double d => d,
                float f => f,
                int i => i,
                long l => l,
                decimal dec => (double)dec,
                _ => double.TryParse(rawVal.ToString(), out var parsed) ? parsed : null
            };

            var status = EvaluateGateStatus(gate, numVal);
            gateResults.Add(new QualityGateResult
            {
                Definition = gate,
                Status = status,
                Value = numVal,
                ValueString = numVal.HasValue ? $"{Math.Round(numVal.Value, 2)} {gate.Unit}".Trim() : "N/A"
            });
        }

        var finalIssuesSet = new IssuesSet
        {
            RuleResults = ruleResults,
            AllIssues = allIssues,
            QualityGates = gateResults,
            TotalApplicationLoc = totalLoc,
            DebtRating = debtRating,
            DebtRatioPercent = debtRatio
        };

        if (diff is not null)
        {
            diff = new IssuesSetDiff
            {
                NewerIssuesSet = finalIssuesSet,
                OlderIssuesSet = diff.OlderIssuesSet,
                AddedIssues = diff.AddedIssues,
                FixedIssues = diff.FixedIssues,
                UnchangedIssues = diff.UnchangedIssues
            };
        }

        sw.Stop();
        return new AnalysisEvaluationResult
        {
            CodeBase = codeBase,
            IssuesSet = finalIssuesSet,
            IssuesSetDiff = diff,
            CompareContext = compareContext,
            DebtSettings = settings,
            EvaluationDuration = sw.Elapsed
        };
    }

    public static IReadOnlyList<RuleDefinition> LoadCustomRulesFromPath(string path)
    {
        var files = Directory.Exists(path)
            ? Directory.EnumerateFiles(path, "*.cqlinq", SearchOption.AllDirectories)
            : File.Exists(path) ? [path] : [];

        var list = new List<RuleDefinition>();
        foreach (var file in files)
        {
            var raw = File.ReadAllText(file);
            var parsed = CqlinqPreprocessor.Parse(raw);
            list.Add(new RuleDefinition
            {
                Id = parsed.Id ?? Path.GetFileNameWithoutExtension(file),
                Name = parsed.Name ?? Path.GetFileNameWithoutExtension(file),
                Category = parsed.Category ?? "Custom",
                Description = parsed.Description ?? string.Empty,
                HowToFix = parsed.HowToFix ?? string.Empty,
                IsCritical = parsed.IsCritical,
                QueryString = raw,
                WarnIfCondition = parsed.WarnIfCondition ?? "count > 0"
            });
        }
        return list;
    }

    private static QualityGateStatus EvaluateGateStatus(QualityGateDefinition gate, double? value)
    {
        if (!value.HasValue) return QualityGateStatus.Pass;
        var v = value.Value;

        if (gate.MoreIsBad)
        {
            if (gate.FailThreshold.HasValue && v > gate.FailThreshold.Value) return QualityGateStatus.Fail;
            if (gate.WarnThreshold.HasValue && v > gate.WarnThreshold.Value) return QualityGateStatus.Warn;
            return QualityGateStatus.Pass;
        }

        if (gate.FailThreshold.HasValue && v < gate.FailThreshold.Value) return QualityGateStatus.Fail;
        if (gate.WarnThreshold.HasValue && v < gate.WarnThreshold.Value) return QualityGateStatus.Warn;
        return QualityGateStatus.Pass;
    }

    private static List<IssueRecord> ExtractIssues(RuleDefinition rule, object? rawResult, ICodeBase codeBase)
    {
        var issues = new List<IssueRecord>();
        if (rawResult is not IEnumerable enumerable || rawResult is string) return issues;

        foreach (var item in enumerable)
        {
            if (item is null) continue;

            if (item is ICodeElement directElem)
            {
                var (suppressed, just) = CheckSuppression(directElem, rule);
                issues.Add(new IssueRecord
                {
                    RuleId = rule.Id,
                    RuleName = rule.Name,
                    Category = rule.Category,
                    IsCriticalRule = rule.IsCritical,
                    Severity = rule.IsCritical ? Severity.Critical : Severity.Medium,
                    Debt = Debt.FromMinutes(15),
                    AnnualInterest = AnnualInterest.FromMinutes(5),
                    CodeElementFullName = directElem.FullName,
                    CodeElementName = directElem.Name,
                    CodeElementKind = CqlinqCompiler.GetElementKind(directElem),
                    AssemblyName = GetAssemblyName(directElem),
                    Explanation = rule.Name,
                    SourceDecl = directElem.SourceDecls.FirstOrDefault(),
                    IsSuppressed = suppressed,
                    SuppressionJustification = just
                });
                continue;
            }

            var props = item.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
            ICodeElement? codeElement = null;
            Debt? debt = null;
            AnnualInterest? annualInterest = null;
            Severity? severity = null;
            string? explanation = null;
            string? fallbackName = null;
            string? fallbackAsm = null;
            var extras = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var p in props)
            {
                var val = p.GetValue(item);
                if (val is ICodeElement ce && codeElement is null)
                {
                    codeElement = ce;
                }
                else if (p.Name.Equals("Debt", StringComparison.OrdinalIgnoreCase))
                {
                    debt = val switch
                    {
                        Debt d => d,
                        TimeSpan ts => ts.ToDebt(),
                        _ => null
                    };
                }
                else if (p.Name.Equals("AnnualInterest", StringComparison.OrdinalIgnoreCase))
                {
                    annualInterest = val switch
                    {
                        AnnualInterest ai => ai,
                        TimeSpan ts => ts.ToAnnualInterest(),
                        _ => null
                    };
                }
                else if (p.Name.Equals("Severity", StringComparison.OrdinalIgnoreCase) && val is Severity s)
                {
                    severity = s;
                }
                else if (p.Name.Equals("Explanation", StringComparison.OrdinalIgnoreCase))
                {
                    explanation = val?.ToString();
                }
                else if (p.Name.Equals("Name", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackName = val?.ToString();
                }
                else if (p.Name.Equals("Assembly", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackAsm = val?.ToString();
                }
                else if (val is not null)
                {
                    extras[p.Name] = CqlinqCompiler.FormatCellValue(val)?.ToString() ?? string.Empty;
                }
            }

            var elemFullName = codeElement?.FullName ?? fallbackName ?? item.ToString() ?? "Unknown";
            var elemName = codeElement?.Name ?? fallbackName ?? elemFullName;
            var elemKind = codeElement is not null ? CqlinqCompiler.GetElementKind(codeElement) : "SnapshotElement";
            var asmName = codeElement is not null ? GetAssemblyName(codeElement) : fallbackAsm ?? string.Empty;

            var (isSuppressed, justification) = codeElement is not null
                ? CheckSuppression(codeElement, rule)
                : (false, (string?)null);

            issues.Add(new IssueRecord
            {
                RuleId = rule.Id,
                RuleName = rule.Name,
                Category = rule.Category,
                IsCriticalRule = rule.IsCritical,
                Severity = severity ?? (rule.IsCritical ? Severity.Critical : Severity.Medium),
                Debt = debt ?? Debt.FromMinutes(15),
                AnnualInterest = annualInterest ?? AnnualInterest.FromMinutes(5),
                CodeElementFullName = elemFullName,
                CodeElementName = elemName,
                CodeElementKind = elemKind,
                AssemblyName = asmName,
                Explanation = explanation ?? rule.Name,
                SourceDecl = codeElement?.SourceDecls.FirstOrDefault(),
                IsSuppressed = isSuppressed,
                SuppressionJustification = justification,
                ExtraColumns = extras
            });
        }

        return issues;
    }

    private static (bool Suppressed, string? Justification) CheckSuppression(ICodeElement element, RuleDefinition rule)
    {
        static (bool, string?) MatchList(IReadOnlyList<SuppressMessageInfo> list, RuleDefinition r)
        {
            foreach (var sm in list)
            {
                if (sm.CheckId.StartsWith(r.Id, StringComparison.OrdinalIgnoreCase) ||
                    sm.CheckId.Equals(r.Name, StringComparison.OrdinalIgnoreCase))
                {
                    return (true, sm.Justification);
                }
            }
            return (false, null);
        }

        if (element is IMember member)
        {
            var res = MatchList(member.SuppressMessages, rule);
            if (res.Item1) return res;
            if (member.ParentType is not null)
            {
                var parentRes = MatchList(member.ParentType.SuppressMessages, rule);
                if (parentRes.Item1) return parentRes;
            }
        }
        return (false, null);
    }

    private static string GetAssemblyName(ICodeElement elem) => elem switch
    {
        IAssembly a => a.Name,
        INamespace n => n.ParentAssembly.Name,
        IMember m => m.ParentAssembly.Name,
        _ => string.Empty
    };
}
