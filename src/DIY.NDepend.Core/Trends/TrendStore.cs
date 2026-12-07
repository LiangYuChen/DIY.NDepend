using System.Text.Json;

namespace DIY.NDepend.Core.Trends;

public sealed class TrendDataPoint
{
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    public string? Label { get; set; }
    public Dictionary<string, double> Metrics { get; set; } = new(StringComparer.Ordinal);
}

public sealed class TrendStoreData
{
    public string ProjectName { get; set; } = string.Empty;
    public List<TrendDataPoint> DataPoints { get; set; } = [];
}

public sealed class TrendStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string FilePath { get; }
    public TrendStoreData Data { get; private set; }

    public TrendStore(string filePath, string projectName = "")
    {
        FilePath = Path.GetFullPath(filePath);
        if (File.Exists(FilePath))
        {
            var json = File.ReadAllText(FilePath);
            Data = JsonSerializer.Deserialize<TrendStoreData>(json, JsonOptions) ?? new TrendStoreData();
            if (string.IsNullOrEmpty(Data.ProjectName) && !string.IsNullOrEmpty(projectName))
            {
                Data.ProjectName = projectName;
            }
        }
        else
        {
            Data = new TrendStoreData { ProjectName = projectName };
        }
    }

    public void AppendPoint(TrendDataPoint point)
    {
        Data.DataPoints.Add(point);
        Data.DataPoints = Data.DataPoints.OrderBy(p => p.Timestamp).ToList();
    }

    public void Save()
    {
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(Data, JsonOptions));
    }
}
