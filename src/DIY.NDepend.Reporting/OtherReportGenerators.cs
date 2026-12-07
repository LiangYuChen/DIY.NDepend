using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using DIY.NDepend.Core.Trends;
using DIY.NDepend.CQLinq;

namespace DIY.NDepend.Reporting;

public static class JsonReportGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string Generate(AnalysisEvaluationResult eval, TrendStoreData? trends = null)
    {
        var payload = ReportDataBuilder.Build(eval, trends);
        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}

public static class MarkdownReportGenerator
{
    public static string Generate(AnalysisEvaluationResult eval)
    {
        var payload = ReportDataBuilder.Build(eval);
        var sb = new StringBuilder();

        sb.AppendLine($"# DIY.NDepend Analysis Report — {payload.Summary.TargetName}");
        sb.AppendLine();
        sb.AppendLine($"- **Analyzed**: `{payload.Summary.AnalyzedAt}`");
        sb.AppendLine($"- **Active .NET SDK**: `{payload.Summary.SdkVersion}`");
        sb.AppendLine($"- **SQALE Debt Rating**: **{payload.Debt.Rating}** ({payload.Debt.RatioPercent:F2}% of rewrite effort)");
        sb.AppendLine($"- **Technical Debt**: **{payload.Debt.FormattedDebt}** (Annual Interest: {payload.Debt.FormattedAnnualInterest})");
        sb.AppendLine($"- **Code Size**: {payload.Summary.TotalLinesOfCode} LOC across {payload.Summary.AssembliesCount} application assemblies, {payload.Summary.TypesCount} types, {payload.Summary.MethodsCount} methods");
        if (payload.Summary.CoverageDataAvailable)
        {
            sb.AppendLine($"- **Test Coverage**: {payload.Summary.PercentageCoverage:F1}%");
        }
        sb.AppendLine();

        if (payload.Diff is not null)
        {
            sb.AppendLine("## Evolution Since Baseline");
            sb.AppendLine($"- **Baseline**: `{payload.Diff.BaselineCreatedAt}` (Rating **{payload.Diff.BaselineRating}** → **{payload.Debt.Rating}**)");
            sb.AppendLine($"- **Issues Delta**: +{payload.Diff.AddedIssuesCount} added / -{payload.Diff.FixedIssuesCount} fixed");
            sb.AppendLine($"- **Debt Delta**: {payload.Diff.FormattedDebtDelta}");
            sb.AppendLine();
        }

        sb.AppendLine("## Quality Gates");
        sb.AppendLine("| Gate | Status | Value |");
        sb.AppendLine("|------|--------|-------|");
        foreach (var q in payload.QualityGates)
        {
            var badge = q.Status switch { "Pass" => "PASS", "Warn" => "WARN", _ => "FAIL" };
            sb.AppendLine($"| {q.Name} | **{badge}** | {q.ValueString} |");
        }
        sb.AppendLine();

        sb.AppendLine("## Assemblies Metrics");
        sb.AppendLine("| Assembly | TFM | LOC | Types | Abstractness | Instability | Dn | Cycles |");
        sb.AppendLine("|----------|-----|----:|------:|-------------:|------------:|---:|--------|");
        foreach (var a in payload.Assemblies.Where(a => !a.IsThirdParty))
        {
            sb.AppendLine($"| {a.Name} | {a.TargetFramework} | {a.NbLinesOfCode} | {a.NbTypes} | {a.Abstractness:F2} | {a.Instability:F2} | {a.NormDistFromMainSeq:F2} | {(a.ContainsNamespaceCycle ? "Yes" : "No")} |");
        }
        sb.AppendLine();

        sb.AppendLine("## Top Violated Rules");
        var violated = payload.Rules.Where(r => r.IsViolated).OrderByDescending(r => r.TotalDebtMinutes).Take(15).ToList();
        if (violated.Count == 0)
        {
            sb.AppendLine("No rules violated.");
        }
        else
        {
            sb.AppendLine("| Rule | Category | Critical | Issues | Debt (min) |");
            sb.AppendLine("|------|----------|----------|-------:|-----------:|");
            foreach (var r in violated)
            {
                sb.AppendLine($"| `{r.Id}` {r.Name} | {r.Category} | {(r.IsCritical ? "Yes" : "No")} | {r.ActiveIssuesCount} | {r.TotalDebtMinutes:F0} |");
            }
        }

        return sb.ToString();
    }
}

public static class XmlReportGenerator
{
    public static string Generate(AnalysisEvaluationResult eval)
    {
        var payload = ReportDataBuilder.Build(eval);
        var doc = new XDocument(
            new XElement("NDepend",
                new XElement("ReportInfo",
                    new XAttribute("AppName", payload.Summary.TargetName),
                    new XAttribute("NDependDate", payload.Summary.AnalyzedAt),
                    new XAttribute("SdkVersion", payload.Summary.SdkVersion)),
                new XElement("ApplicationMetrics",
                    new XAttribute("NAsm", payload.Summary.AssembliesCount),
                    new XAttribute("NType", payload.Summary.TypesCount),
                    new XAttribute("NMethod", payload.Summary.MethodsCount),
                    new XAttribute("NLoc", payload.Summary.TotalLinesOfCode),
                    new XAttribute("NILInstruction", payload.Summary.TotalILInstructions),
                    new XAttribute("DebtRating", payload.Debt.Rating),
                    new XAttribute("DebtMinutes", payload.Debt.TotalMinutes)),
                new XElement("QualityGates",
                    payload.QualityGates.Select(q => new XElement("QualityGate",
                        new XAttribute("Id", q.Id),
                        new XAttribute("Name", q.Name),
                        new XAttribute("Status", q.Status),
                        new XAttribute("Value", q.ValueString)))),
                new XElement("AssembliesMetrics",
                    payload.Assemblies.Where(a => !a.IsThirdParty).Select(a => new XElement("Assembly",
                        new XAttribute("Name", a.Name),
                        new XAttribute("TFM", a.TargetFramework),
                        new XAttribute("NLoc", a.NbLinesOfCode),
                        new XAttribute("NType", a.NbTypes),
                        new XAttribute("Abstractness", a.Abstractness),
                        new XAttribute("Instability", a.Instability),
                        new XAttribute("NormDistFromMainSeq", a.NormDistFromMainSeq)))),
                new XElement("AssemblySortForCompilOrObfusk",
                    payload.BuildOrder.Select(b => new XElement("Assembly", new XAttribute("Assembly", b)))),
                new XElement("Issues",
                    payload.Issues.Select(i => new XElement("Issue",
                        new XAttribute("RuleId", i.RuleId),
                        new XAttribute("Severity", i.Severity),
                        new XAttribute("CodeElement", i.CodeElementFullName),
                        new XAttribute("DebtMinutes", i.DebtMinutes),
                        i.Explanation)))
            )
        );
        return doc.ToString();
    }
}
