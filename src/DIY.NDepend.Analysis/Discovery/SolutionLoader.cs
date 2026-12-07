using System.Text.RegularExpressions;
using System.Xml.Linq;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Project;

namespace DIY.NDepend.Analysis.Discovery;

public sealed class DiscoveryResult
{
    public required string TargetPath { get; init; }
    public required string TargetKind { get; init; }
    public DiyNDependProject? ProjectConfig { get; init; }
    public List<DiscoveredProject> Projects { get; } = [];
    public List<string> StandaloneAssemblies { get; } = [];
    public List<AnalysisLogEntry> Logs { get; } = [];
}

public static partial class SolutionLoader
{
    private const string SolutionFolderTypeGuid = "{2150E333-8FDC-42A3-9474-1A3956D46DE8}";

    [GeneratedRegex(@"^Project\(""(?<typeGuid>\{[^}]+\})""\)\s*=\s*""(?<name>[^""]+)""\s*,\s*""(?<relPath>[^""]+)""\s*,\s*""(?<projGuid>\{[^}]+\})""", RegexOptions.Multiline)]
    private static partial Regex SlnProjectRegex();

    public static async Task<DiscoveryResult> DiscoverAsync(
        string targetPath,
        string? preferredTfm = null,
        CancellationToken ct = default)
    {
        var fullPath = Path.GetFullPath(targetPath);
        var logs = new List<AnalysisLogEntry>();

        if (Directory.Exists(fullPath))
        {
            return await DiscoverDirectoryAsync(fullPath, preferredTfm, logs, ct).ConfigureAwait(false);
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Analysis target not found: {fullPath}", fullPath);
        }

        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        return ext switch
        {
            ".sln" => await DiscoverSlnAsync(fullPath, preferredTfm, logs, ct).ConfigureAwait(false),
            ".slnx" => await DiscoverSlnxAsync(fullPath, preferredTfm, logs, ct).ConfigureAwait(false),
            ".csproj" => await DiscoverProjectsAsync(fullPath, "csproj", [fullPath], preferredTfm, null, logs, ct).ConfigureAwait(false),
            ".diydproj" or ".json" => await DiscoverProjectConfigAsync(DiyNDependProject.Load(fullPath), fullPath, "diydproj", preferredTfm, logs, ct).ConfigureAwait(false),
            ".ndproj" => await DiscoverProjectConfigAsync(NdProjImporter.Import(fullPath), fullPath, "ndproj", preferredTfm, logs, ct).ConfigureAwait(false),
            ".dll" or ".exe" => DiscoverAssemblies(fullPath, [fullPath], logs),
            _ => throw new NotSupportedException($"Unsupported target file extension: {ext}")
        };
    }

    private static async Task<DiscoveryResult> DiscoverDirectoryAsync(
        string dirPath,
        string? preferredTfm,
        List<AnalysisLogEntry> logs,
        CancellationToken ct)
    {
        var slnx = Directory.EnumerateFiles(dirPath, "*.slnx", SearchOption.TopDirectoryOnly).FirstOrDefault();
        if (slnx is not null) return await DiscoverSlnxAsync(slnx, preferredTfm, logs, ct).ConfigureAwait(false);

        var sln = Directory.EnumerateFiles(dirPath, "*.sln", SearchOption.TopDirectoryOnly).FirstOrDefault();
        if (sln is not null) return await DiscoverSlnAsync(sln, preferredTfm, logs, ct).ConfigureAwait(false);

        var csprojs = Directory.EnumerateFiles(dirPath, "*.csproj", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (csprojs.Count > 0)
        {
            return await DiscoverProjectsAsync(dirPath, "directory-csproj", csprojs, preferredTfm, null, logs, ct).ConfigureAwait(false);
        }

        var dlls = Directory.EnumerateFiles(dirPath, "*.dll", SearchOption.TopDirectoryOnly).ToList();
        if (dlls.Count > 0)
        {
            return DiscoverAssemblies(dirPath, dlls, logs);
        }

        throw new InvalidOperationException($"No .slnx, .sln, .csproj, or .dll files found under '{dirPath}'.");
    }

    private static async Task<DiscoveryResult> DiscoverSlnAsync(
        string slnPath,
        string? preferredTfm,
        List<AnalysisLogEntry> logs,
        CancellationToken ct)
    {
        var slnDir = Path.GetDirectoryName(slnPath) ?? Directory.GetCurrentDirectory();
        var text = await File.ReadAllTextAsync(slnPath, ct).ConfigureAwait(false);
        var projPaths = new List<string>();

        foreach (Match match in SlnProjectRegex().Matches(text))
        {
            var typeGuid = match.Groups["typeGuid"].Value;
            if (string.Equals(typeGuid, SolutionFolderTypeGuid, StringComparison.OrdinalIgnoreCase)) continue;

            var relPath = match.Groups["relPath"].Value.Replace('\\', Path.DirectorySeparatorChar);
            var absPath = Path.GetFullPath(Path.Combine(slnDir, relPath));
            if (absPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) && File.Exists(absPath))
            {
                projPaths.Add(absPath);
            }
        }

        return await DiscoverProjectsAsync(slnPath, "sln", projPaths, preferredTfm, null, logs, ct).ConfigureAwait(false);
    }

    private static async Task<DiscoveryResult> DiscoverSlnxAsync(
        string slnxPath,
        string? preferredTfm,
        List<AnalysisLogEntry> logs,
        CancellationToken ct)
    {
        var slnxDir = Path.GetDirectoryName(slnxPath) ?? Directory.GetCurrentDirectory();
        var doc = XDocument.Load(slnxPath);
        var projPaths = new List<string>();

        foreach (var projElem in doc.Descendants().Where(e => e.Name.LocalName == "Project"))
        {
            var rawPath = projElem.Attribute("Path")?.Value;
            if (string.IsNullOrWhiteSpace(rawPath)) continue;
            var absPath = Path.GetFullPath(Path.Combine(slnxDir, rawPath.Replace('\\', Path.DirectorySeparatorChar)));
            if (absPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) && File.Exists(absPath))
            {
                projPaths.Add(absPath);
            }
        }

        return await DiscoverProjectsAsync(slnxPath, "slnx", projPaths, preferredTfm, null, logs, ct).ConfigureAwait(false);
    }

    private static async Task<DiscoveryResult> DiscoverProjectConfigAsync(
        DiyNDependProject config,
        string configFilePath,
        string kind,
        string? preferredTfm,
        List<AnalysisLogEntry> logs,
        CancellationToken ct)
    {
        var baseDir = Path.GetDirectoryName(configFilePath) ?? Directory.GetCurrentDirectory();
        var result = new DiscoveryResult
        {
            TargetPath = configFilePath,
            TargetKind = kind,
            ProjectConfig = config
        };

        var effectiveTfm = preferredTfm ?? config.TargetFrameworkOverride;
        foreach (var rawTarget in config.TargetPaths)
        {
            var resolved = Path.IsPathRooted(rawTarget) ? Path.GetFullPath(rawTarget) : Path.GetFullPath(Path.Combine(baseDir, rawTarget));
            if (!File.Exists(resolved) && !Directory.Exists(resolved))
            {
                logs.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"Configured target path not found: {resolved}", nameof(SolutionLoader)));
                continue;
            }

            var sub = await DiscoverAsync(resolved, effectiveTfm, ct).ConfigureAwait(false);
            result.Projects.AddRange(sub.Projects);
            result.StandaloneAssemblies.AddRange(sub.StandaloneAssemblies);
            result.Logs.AddRange(sub.Logs);
        }

        result.Logs.AddRange(logs);
        return result;
    }

    private static async Task<DiscoveryResult> DiscoverProjectsAsync(
        string targetPath,
        string kind,
        IReadOnlyList<string> csprojPaths,
        string? preferredTfm,
        DiyNDependProject? config,
        List<AnalysisLogEntry> logs,
        CancellationToken ct)
    {
        var result = new DiscoveryResult
        {
            TargetPath = targetPath,
            TargetKind = kind,
            ProjectConfig = config
        };

        foreach (var csproj in csprojPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var evaluated = await MsBuildProjectEvaluator.EvaluateAsync(csproj, preferredTfm, logs, ct).ConfigureAwait(false);
            result.Projects.Add(evaluated);
        }

        result.Logs.AddRange(logs);
        return result;
    }

    private static DiscoveryResult DiscoverAssemblies(string targetPath, IEnumerable<string> dlls, List<AnalysisLogEntry> logs)
    {
        var result = new DiscoveryResult
        {
            TargetPath = targetPath,
            TargetKind = "assembly"
        };
        result.StandaloneAssemblies.AddRange(dlls.Select(Path.GetFullPath));
        result.Logs.AddRange(logs);
        return result;
    }
}
