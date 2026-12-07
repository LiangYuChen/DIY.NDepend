using System.Text.Json;
using DIY.NDepend.Core.TechnicalDebt;
using DIY.NDepend.CQLinq;

namespace DIY.NDepend.Reporting;

/// <summary>
/// Generates a SARIF v2.1.0 JSON report compatible with GitHub Code Scanning, Azure DevOps, and VS Code.
/// </summary>
public static class SarifReportGenerator
{
    public static string Generate(AnalysisEvaluationResult eval)
    {
        var rules = eval.IssuesSet.RuleResults
            .Select(r => new
            {
                id = r.Rule.Id,
                name = r.Rule.Name,
                shortDescription = new { text = r.Rule.Name },
                fullDescription = new { text = string.IsNullOrEmpty(r.Rule.Description) ? r.Rule.Name : r.Rule.Description },
                help = new { text = r.Rule.HowToFix },
                defaultConfiguration = new
                {
                    level = r.Rule.IsCritical ? "error" : "warning"
                },
                properties = new
                {
                    category = r.Rule.Category,
                    isCritical = r.Rule.IsCritical
                }
            })
            .ToList();

        var results = eval.IssuesSet.ActiveIssues.Select(issue =>
        {
            var level = issue.Severity >= Severity.Critical
                ? "error"
                : issue.Severity >= Severity.Medium
                    ? "warning"
                    : "note";

            object?[] locations = issue.SourceDecl is not null
                ? [
                    new
                    {
                        physicalLocation = new
                        {
                            artifactLocation = new
                            {
                                uri = new Uri(issue.SourceDecl.FilePath).AbsoluteUri
                            },
                            region = new
                            {
                                startLine = Math.Max(1, issue.SourceDecl.Line),
                                startColumn = Math.Max(1, issue.SourceDecl.Column)
                            }
                        }
                    }
                ]
                : [
                    new
                    {
                        logicalLocations = new[]
                        {
                            new
                            {
                                fullyQualifiedName = issue.CodeElementFullName,
                                name = issue.CodeElementName,
                                kind = issue.CodeElementKind.ToLowerInvariant()
                            }
                        }
                    }
                ];

            return new
            {
                ruleId = issue.RuleId,
                level,
                message = new { text = $"{issue.Explanation} ({issue.CodeElementFullName}) [Debt: {issue.Debt}]" },
                locations,
                properties = new
                {
                    severity = issue.Severity.ToString(),
                    debtMinutes = issue.Debt.TotalMinutes,
                    assembly = issue.AssemblyName
                }
            };
        }).ToList();

        var sarif = new
        {
            version = "2.1.0",
            schema = "https://schemastore.azurewebsites.net/schemas/json/sarif-2.1.0-rtm.5.json",
            runs = new[]
            {
                new
                {
                    tool = new
                    {
                        driver = new
                        {
                            name = "DIY.NDepend",
                            version = "1.0.0",
                            informationUri = "https://github.com/LiangYuChen/DIY.NDepend",
                            rules
                        }
                    },
                    results
                }
            }
        };

        return JsonSerializer.Serialize(sarif, new JsonSerializerOptions { WriteIndented = true });
    }
}
