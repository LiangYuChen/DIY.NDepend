using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using DIY.NDepend.Core.CodeModel;

namespace DIY.NDepend.Analysis.Discovery;

public sealed class DiscoveredProject
{
    public required string Name { get; init; }
    public required string ProjectFilePath { get; init; }
    public required string AssemblyName { get; set; }
    public string? TargetPath { get; set; }
    public string TargetFramework { get; set; } = string.Empty;
    public IReadOnlyList<string> TargetFrameworks { get; set; } = [];
    public string OutputType { get; set; } = "Library";
    public string RootNamespace { get; set; } = string.Empty;
    public List<string> SourceFiles { get; } = [];
    public List<string> ProjectReferences { get; } = [];
    public List<string> PackageReferences { get; } = [];
}

public static class MsBuildProjectEvaluator
{
    public static async Task<(bool Success, string Output)> RunBuildAsync(
        string targetPath,
        string configuration = "Debug",
        CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo("dotnet", $"build \"{targetPath}\" -c {configuration} --nologo")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi);
        if (proc is null) return (false, "Failed to start dotnet build.");

        var stdout = await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        var stderr = await proc.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return (proc.ExitCode == 0, (stdout + "\n" + stderr).Trim());
    }

    public static async Task<DiscoveredProject> EvaluateAsync(
        string csprojPath,
        string? preferredTfm,
        List<AnalysisLogEntry> logs,
        CancellationToken ct = default)
    {
        var fullPath = Path.GetFullPath(csprojPath);
        var projDir = Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory();
        var fallbackName = Path.GetFileNameWithoutExtension(fullPath);

        var msbuildJson = await TryRunMsBuildGetAsync(fullPath, preferredTfm, ct).ConfigureAwait(false);
        if (msbuildJson is not null)
        {
            var project = ParseMsBuildJson(fullPath, projDir, fallbackName, msbuildJson);
            // Multi-targeting: if TargetPath empty and TargetFrameworks present, re-evaluate for best TFM
            if ((string.IsNullOrWhiteSpace(project.TargetPath) || string.IsNullOrWhiteSpace(project.TargetFramework)) &&
                project.TargetFrameworks.Count > 0)
            {
                var chosenTfm = SdkDiscoveryService.SelectBestTargetFramework(project.TargetFrameworks, preferredTfm);
                if (!string.IsNullOrWhiteSpace(chosenTfm))
                {
                    var reEval = await TryRunMsBuildGetAsync(fullPath, chosenTfm, ct).ConfigureAwait(false);
                    if (reEval is not null)
                    {
                        project = ParseMsBuildJson(fullPath, projDir, fallbackName, reEval);
                    }
                }
            }

            if (project.SourceFiles.Count == 0)
            {
                DiscoverDefaultSourceFiles(projDir, project.SourceFiles);
            }

            EnsureTargetPathFallback(projDir, project);
            return project;
        }

        logs.Add(new AnalysisLogEntry(
            AnalysisLogSeverity.Warning,
            $"dotnet msbuild evaluation failed for '{fullPath}'; using XML project fallback.",
            nameof(MsBuildProjectEvaluator)));

        return EvaluateWithXmlFallback(fullPath, projDir, fallbackName, preferredTfm);
    }

    private static async Task<JsonDocument?> TryRunMsBuildGetAsync(string fullPath, string? tfm, CancellationToken ct)
    {
        try
        {
            var tfmArg = string.IsNullOrWhiteSpace(tfm) ? string.Empty : $" -p:TargetFramework={tfm}";
            var args = $"msbuild \"{fullPath}\" -nologo -v:q{tfmArg} " +
                       "-getProperty:AssemblyName,TargetPath,TargetFramework,TargetFrameworks,OutputType,RootNamespace,Configuration " +
                       "-getItem:Compile,ProjectReference,PackageReference";

            var psi = new ProcessStartInfo("dotnet", args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return null;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));

            var stdout = await proc.StandardOutput.ReadToEndAsync(timeoutCts.Token).ConfigureAwait(false);
            await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            if (proc.ExitCode != 0 || string.IsNullOrWhiteSpace(stdout)) return null;

            // Trim any leading non-JSON lines if MSBuild emitted warnings
            var firstBrace = stdout.IndexOf('{');
            if (firstBrace < 0) return null;
            return JsonDocument.Parse(stdout[firstBrace..]);
        }
        catch
        {
            return null;
        }
    }

    private static DiscoveredProject ParseMsBuildJson(
        string fullPath,
        string projDir,
        string fallbackName,
        JsonDocument doc)
    {
        var root = doc.RootElement;
        var props = root.TryGetProperty("Properties", out var p) ? p : default;
        var items = root.TryGetProperty("Items", out var it) ? it : default;

        string GetProp(string name) =>
            props.ValueKind == JsonValueKind.Object && props.TryGetProperty(name, out var val) && val.ValueKind == JsonValueKind.String
                ? val.GetString() ?? string.Empty
                : string.Empty;

        var asmName = GetProp("AssemblyName");
        if (string.IsNullOrWhiteSpace(asmName)) asmName = fallbackName;

        var tfm = GetProp("TargetFramework");
        var tfmsRaw = GetProp("TargetFrameworks");
        var tfms = tfmsRaw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var project = new DiscoveredProject
        {
            Name = fallbackName,
            ProjectFilePath = fullPath,
            AssemblyName = asmName,
            TargetPath = NullIfWhiteSpace(GetProp("TargetPath")),
            TargetFramework = tfm,
            TargetFrameworks = tfms,
            OutputType = string.IsNullOrWhiteSpace(GetProp("OutputType")) ? "Library" : GetProp("OutputType"),
            RootNamespace = string.IsNullOrWhiteSpace(GetProp("RootNamespace")) ? asmName : GetProp("RootNamespace")
        };

        if (items.ValueKind == JsonValueKind.Object)
        {
            if (items.TryGetProperty("Compile", out var compileArr) && compileArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in compileArr.EnumerateArray())
                {
                    var spec = GetItemSpec(item);
                    if (!string.IsNullOrWhiteSpace(spec))
                    {
                        var abs = Path.GetFullPath(Path.Combine(projDir, spec));
                        if (File.Exists(abs) && !project.SourceFiles.Contains(abs, StringComparer.OrdinalIgnoreCase))
                        {
                            project.SourceFiles.Add(abs);
                        }
                    }
                }
            }

            if (items.TryGetProperty("ProjectReference", out var projRefArr) && projRefArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in projRefArr.EnumerateArray())
                {
                    var spec = GetItemSpec(item);
                    if (!string.IsNullOrWhiteSpace(spec))
                    {
                        project.ProjectReferences.Add(Path.GetFullPath(Path.Combine(projDir, spec)));
                    }
                }
            }

            if (items.TryGetProperty("PackageReference", out var pkgRefArr) && pkgRefArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in pkgRefArr.EnumerateArray())
                {
                    var spec = GetItemSpec(item);
                    if (!string.IsNullOrWhiteSpace(spec))
                    {
                        project.PackageReferences.Add(spec);
                    }
                }
            }
        }

        return project;
    }

    private static string? GetItemSpec(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        if (item.TryGetProperty("FullPath", out var fp) && fp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fp.GetString()))
            return fp.GetString();
        if (item.TryGetProperty("Identity", out var id) && id.ValueKind == JsonValueKind.String)
            return id.GetString();
        return null;
    }

    private static DiscoveredProject EvaluateWithXmlFallback(
        string fullPath,
        string projDir,
        string fallbackName,
        string? preferredTfm)
    {
        var doc = XDocument.Load(fullPath);
        string? FirstElement(string localName) =>
            doc.Descendants().FirstOrDefault(e => e.Name.LocalName == localName)?.Value?.Trim();

        var asmName = FirstElement("AssemblyName") ?? fallbackName;
        var tfm = FirstElement("TargetFramework") ?? string.Empty;
        var tfmsRaw = FirstElement("TargetFrameworks") ?? string.Empty;
        var tfms = tfmsRaw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (string.IsNullOrWhiteSpace(tfm) && tfms.Length > 0)
        {
            tfm = SdkDiscoveryService.SelectBestTargetFramework(tfms, preferredTfm) ?? string.Empty;
        }

        var project = new DiscoveredProject
        {
            Name = fallbackName,
            ProjectFilePath = fullPath,
            AssemblyName = asmName,
            TargetFramework = tfm,
            TargetFrameworks = tfms,
            OutputType = FirstElement("OutputType") ?? "Library",
            RootNamespace = FirstElement("RootNamespace") ?? asmName
        };

        foreach (var pr in doc.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
        {
            var inc = pr.Attribute("Include")?.Value;
            if (!string.IsNullOrWhiteSpace(inc))
            {
                project.ProjectReferences.Add(Path.GetFullPath(Path.Combine(projDir, inc.Replace('\\', Path.DirectorySeparatorChar))));
            }
        }

        foreach (var pkg in doc.Descendants().Where(e => e.Name.LocalName == "PackageReference"))
        {
            var inc = pkg.Attribute("Include")?.Value;
            if (!string.IsNullOrWhiteSpace(inc)) project.PackageReferences.Add(inc);
        }

        DiscoverDefaultSourceFiles(projDir, project.SourceFiles);
        EnsureTargetPathFallback(projDir, project);
        return project;
    }

    private static void DiscoverDefaultSourceFiles(string projDir, List<string> targetList)
    {
        if (!Directory.Exists(projDir)) return;
        foreach (var file in Directory.EnumerateFiles(projDir, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(projDir, file);
            var segments = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (segments.Any(s => s.Equals("bin", StringComparison.OrdinalIgnoreCase)
                               || s.Equals("obj", StringComparison.OrdinalIgnoreCase)
                               || s.Equals(".git", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            var full = Path.GetFullPath(file);
            if (!targetList.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                targetList.Add(full);
            }
        }
        targetList.Sort(StringComparer.OrdinalIgnoreCase);
    }

    private static void EnsureTargetPathFallback(string projDir, DiscoveredProject project)
    {
        if (!string.IsNullOrWhiteSpace(project.TargetPath) && File.Exists(project.TargetPath)) return;

        var ext = project.OutputType.Contains("Exe", StringComparison.OrdinalIgnoreCase) ? ".dll" : ".dll";
        var candidates = new List<string>();
        foreach (var config in new[] { "Debug", "Release" })
        {
            if (!string.IsNullOrWhiteSpace(project.TargetFramework))
            {
                candidates.Add(Path.Combine(projDir, "bin", config, project.TargetFramework, project.AssemblyName + ext));
            }
            candidates.Add(Path.Combine(projDir, "bin", config, project.AssemblyName + ext));
        }

        foreach (var c in candidates)
        {
            if (File.Exists(c))
            {
                project.TargetPath = Path.GetFullPath(c);
                return;
            }
        }

        // Last resort: search bin/ recursively for AssemblyName.dll
        var binDir = Path.Combine(projDir, "bin");
        if (Directory.Exists(binDir))
        {
            var found = Directory.EnumerateFiles(binDir, project.AssemblyName + ".dll", SearchOption.AllDirectories)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
            if (found is not null)
            {
                project.TargetPath = Path.GetFullPath(found);
            }
        }
    }

    private static string? NullIfWhiteSpace(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
