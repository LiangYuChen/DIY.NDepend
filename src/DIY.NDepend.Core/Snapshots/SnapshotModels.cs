using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.TechnicalDebt;

namespace DIY.NDepend.Core.Snapshots;

public sealed class AnalysisSnapshot
{
    public string FormatVersion { get; set; } = "1.0";
    public string TargetPath { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string SdkVersion { get; set; } = string.Empty;
    public int TotalLinesOfCode { get; set; }
    public int TotalLinesOfComment { get; set; }
    public double PercentageComment { get; set; }
    public double PercentageCoverage { get; set; }
    public bool CoverageDataAvailable { get; set; }
    public DebtRating DebtRating { get; set; }
    public double DebtRatioPercent { get; set; }
    public double TotalDebtMinutes { get; set; }
    public double TotalAnnualInterestMinutes { get; set; }
    public int RulesViolatedCount { get; set; }
    public int CriticalRulesViolatedCount { get; set; }

    public List<SnapshotAssembly> Assemblies { get; set; } = [];
    public List<SnapshotType> Types { get; set; } = [];
    public List<SnapshotMethod> Methods { get; set; } = [];
    public List<SnapshotIssue> Issues { get; set; } = [];
    public List<SnapshotQualityGate> QualityGates { get; set; } = [];
}

public sealed class SnapshotAssembly
{
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string TargetFramework { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbTypes { get; init; }
    public double Abstractness { get; init; }
    public double Instability { get; init; }
    public double NormDistFromMainSeq { get; init; }
}

public sealed class SnapshotType
{
    public required string FullName { get; init; }
    public required string AssemblyName { get; init; }
    public Visibility Visibility { get; init; }
    public bool IsPubliclyVisible { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbMethods { get; init; }
    public int CyclomaticComplexity { get; init; }
    public double LCOMHS { get; init; }
    public string? BaseTypeFullName { get; init; }
    public List<string> Interfaces { get; init; } = [];
}

public sealed class SnapshotMethod
{
    public required string Signature { get; init; }
    public required string FullName { get; init; }
    public required string ParentTypeFullName { get; init; }
    public Visibility Visibility { get; init; }
    public bool IsPubliclyVisible { get; init; }
    public int NbLinesOfCode { get; init; }
    public int NbILInstructions { get; init; }
    public int CyclomaticComplexity { get; init; }
    public double PercentageCoverage { get; init; }
}

public sealed class SnapshotIssue
{
    public required string StableKey { get; init; }
    public required string RuleId { get; init; }
    public required string RuleName { get; init; }
    public required string Category { get; init; }
    public bool IsCriticalRule { get; init; }
    public Severity Severity { get; init; }
    public double DebtMinutes { get; init; }
    public double AnnualInterestMinutes { get; init; }
    public required string CodeElementFullName { get; init; }
    public required string CodeElementName { get; init; }
    public required string CodeElementKind { get; init; }
    public string AssemblyName { get; init; } = string.Empty;
    public string Explanation { get; init; } = string.Empty;
    public bool IsSuppressed { get; init; }
}

public sealed class SnapshotQualityGate
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public QualityGateStatus Status { get; init; }
    public double? Value { get; init; }
    public string ValueString { get; init; } = "N/A";
    public string Unit { get; init; } = string.Empty;
}

public static class SnapshotStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static AnalysisSnapshot CreateFrom(ICodeBase codeBase, IssuesSet issuesSet)
    {
        var appAssemblies = codeBase.Application.Assemblies.ToList();
        var totalLoc = appAssemblies.Sum(a => a.NbLinesOfCode);
        var totalComment = appAssemblies.Sum(a => a.NbLinesOfComment);
        var covered = appAssemblies.Sum(a => a.NbLinesOfCodeCovered);
        var notCovered = appAssemblies.Sum(a => a.NbLinesOfCodeNotCovered);

        return new AnalysisSnapshot
        {
            TargetPath = codeBase.TargetPath,
            CreatedAt = codeBase.AnalyzedAt,
            SdkVersion = codeBase.SdkVersion,
            TotalLinesOfCode = totalLoc,
            TotalLinesOfComment = totalComment,
            PercentageComment = totalLoc + totalComment == 0 ? 0.0 : Math.Round(100.0 * totalComment / (totalLoc + totalComment), 2),
            CoverageDataAvailable = codeBase.CoverageDataAvailable,
            PercentageCoverage = covered + notCovered == 0 ? 0.0 : Math.Round(100.0 * covered / (covered + notCovered), 2),
            DebtRating = issuesSet.DebtRating,
            DebtRatioPercent = issuesSet.DebtRatioPercent,
            TotalDebtMinutes = issuesSet.TotalDebt.TotalMinutes,
            TotalAnnualInterestMinutes = issuesSet.TotalAnnualInterest.TotalMinutes,
            RulesViolatedCount = issuesSet.RulesViolatedCount,
            CriticalRulesViolatedCount = issuesSet.CriticalRulesViolatedCount,
            Assemblies = appAssemblies.Select(a => new SnapshotAssembly
            {
                Name = a.Name,
                Version = a.Version,
                TargetFramework = a.TargetFramework,
                NbLinesOfCode = a.NbLinesOfCode,
                NbTypes = a.NbTypes,
                Abstractness = a.Abstractness,
                Instability = a.Instability,
                NormDistFromMainSeq = a.NormDistFromMainSeq
            }).ToList(),
            Types = codeBase.JustMyCode.Types.Select(t => new SnapshotType
            {
                FullName = t.FullName,
                AssemblyName = t.ParentAssembly.Name,
                Visibility = t.Visibility,
                IsPubliclyVisible = t.IsPubliclyVisible,
                NbLinesOfCode = t.NbLinesOfCode,
                NbMethods = t.NbMethods,
                CyclomaticComplexity = t.CyclomaticComplexity,
                LCOMHS = t.LCOMHS,
                BaseTypeFullName = t.BaseClass?.FullName,
                Interfaces = t.InterfacesImplemented.Select(i => i.FullName).ToList()
            }).ToList(),
            Methods = codeBase.JustMyCode.Methods.Select(m => new SnapshotMethod
            {
                Signature = m.Signature,
                FullName = m.FullName,
                ParentTypeFullName = m.ParentType?.FullName ?? string.Empty,
                Visibility = m.Visibility,
                IsPubliclyVisible = m.IsPubliclyVisible,
                NbLinesOfCode = m.NbLinesOfCode,
                NbILInstructions = m.NbILInstructions,
                CyclomaticComplexity = m.CyclomaticComplexity,
                PercentageCoverage = m.PercentageCoverage
            }).ToList(),
            Issues = issuesSet.AllIssues.Select(i => new SnapshotIssue
            {
                StableKey = i.StableKey,
                RuleId = i.RuleId,
                RuleName = i.RuleName,
                Category = i.Category,
                IsCriticalRule = i.IsCriticalRule,
                Severity = i.Severity,
                DebtMinutes = i.Debt.TotalMinutes,
                AnnualInterestMinutes = i.AnnualInterest.TotalMinutes,
                CodeElementFullName = i.CodeElementFullName,
                CodeElementName = i.CodeElementName,
                CodeElementKind = i.CodeElementKind,
                AssemblyName = i.AssemblyName,
                Explanation = i.Explanation,
                IsSuppressed = i.IsSuppressed
            }).ToList(),
            QualityGates = issuesSet.QualityGates.Select(q => new SnapshotQualityGate
            {
                Id = q.Definition.Id,
                Name = q.Definition.Name,
                Status = q.Status,
                Value = q.Value,
                ValueString = q.ValueString,
                Unit = q.Definition.Unit
            }).ToList()
        };
    }

    public static void Save(string filePath, AnalysisSnapshot snapshot)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        if (filePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            File.WriteAllText(filePath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonOptions) { WriteIndented = true }));
            return;
        }

        using var fs = File.Create(filePath);
        using var gzip = new GZipStream(fs, CompressionLevel.Optimal);
        JsonSerializer.Serialize(gzip, snapshot, JsonOptions);
    }

    public static AnalysisSnapshot Load(string filePath)
    {
        using var fs = File.OpenRead(filePath);
        // Detect GZip magic bytes (0x1F 0x8B)
        var b1 = fs.ReadByte();
        var b2 = fs.ReadByte();
        fs.Position = 0;

        if (b1 == 0x1F && b2 == 0x8B)
        {
            using var gzip = new GZipStream(fs, CompressionMode.Decompress);
            return JsonSerializer.Deserialize<AnalysisSnapshot>(gzip, JsonOptions)
                   ?? throw new InvalidDataException($"Could not deserialize snapshot: {filePath}");
        }

        return JsonSerializer.Deserialize<AnalysisSnapshot>(fs, JsonOptions)
               ?? throw new InvalidDataException($"Could not deserialize snapshot: {filePath}");
    }
}
