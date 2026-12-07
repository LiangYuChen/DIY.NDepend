using System.Text.Json;
using System.Text.Json.Serialization;
using DIY.NDepend.Core.TechnicalDebt;

namespace DIY.NDepend.Core.Project;

public sealed class DiyNDependProject
{
    public string Name { get; set; } = "DIY.NDepend.Project";
    public List<string> TargetPaths { get; set; } = [];
    public List<string> ExcludePatterns { get; set; } = ["**/obj/**", "**/bin/**"];
    public string? BaselineSnapshotPath { get; set; }
    public string OutputDirectory { get; set; } = "ndepend-out";
    public string? TrendStorePath { get; set; }
    public string? TargetFrameworkOverride { get; set; }
    public List<string> CoverageFiles { get; set; } = [];
    public List<string> CustomRuleFiles { get; set; } = [];
    public List<string> DisabledRuleIds { get; set; } = [];
    public List<string> InlineCustomQueries { get; set; } = [];
    public bool BuildBeforeAnalyze { get; set; }
    public bool FailOnQualityGate { get; set; } = true;
    public DebtSettings DebtSettings { get; set; } = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public void Save(string filePath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(filePath, JsonSerializer.Serialize(this, JsonOptions));
    }

    public static DiyNDependProject Load(string filePath)
    {
        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<DiyNDependProject>(json, JsonOptions)
               ?? new DiyNDependProject();
    }
}
