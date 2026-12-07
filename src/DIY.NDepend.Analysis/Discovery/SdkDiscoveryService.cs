using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DIY.NDepend.Analysis.Discovery;

public sealed record InstalledSdkInfo(string Version, string Path);
public sealed record InstalledRuntimeInfo(string Framework, string Version, string Path);

public sealed class SdkEnvironmentInfo
{
    public string ActiveSdkVersion { get; init; } = Environment.Version.ToString();
    public string RuntimeDescription { get; init; } = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
    public IReadOnlyList<InstalledSdkInfo> Sdks { get; init; } = [];
    public IReadOnlyList<InstalledRuntimeInfo> Runtimes { get; init; } = [];
}

public static partial class SdkDiscoveryService
{
    [GeneratedRegex(@"^(?<version>\S+)\s+\[(?<path>[^\]]+)\]$")]
    private static partial Regex SdkLineRegex();

    [GeneratedRegex(@"^(?<name>\S+)\s+(?<version>\S+)\s+\[(?<path>[^\]]+)\]$")]
    private static partial Regex RuntimeLineRegex();

    [GeneratedRegex(@"^net(?<major>\d+)\.(?<minor>\d+)(?:-(?<platform>[a-zA-Z0-9._]+))?$", RegexOptions.IgnoreCase)]
    private static partial Regex ModernNetTfmRegex();

    [GeneratedRegex(@"^netcoreapp(?<major>\d+)\.(?<minor>\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex NetCoreAppTfmRegex();

    [GeneratedRegex(@"^netstandard(?<major>\d+)\.(?<minor>\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex NetStandardTfmRegex();

    [GeneratedRegex(@"^net(?<digits>\d{2,3})$", RegexOptions.IgnoreCase)]
    private static partial Regex NetFrameworkTfmRegex();

    public static async Task<SdkEnvironmentInfo> DiscoverAsync(CancellationToken ct = default)
    {
        var active = await RunDotnetLineAsync("--version", ct).ConfigureAwait(false);
        var sdksOutput = await RunDotnetLinesAsync("--list-sdks", ct).ConfigureAwait(false);
        var runtimesOutput = await RunDotnetLinesAsync("--list-runtimes", ct).ConfigureAwait(false);

        var sdks = new List<InstalledSdkInfo>();
        foreach (var line in sdksOutput)
        {
            var m = SdkLineRegex().Match(line.Trim());
            if (m.Success)
            {
                sdks.Add(new InstalledSdkInfo(m.Groups["version"].Value, m.Groups["path"].Value));
            }
        }

        var runtimes = new List<InstalledRuntimeInfo>();
        foreach (var line in runtimesOutput)
        {
            var m = RuntimeLineRegex().Match(line.Trim());
            if (m.Success)
            {
                runtimes.Add(new InstalledRuntimeInfo(
                    m.Groups["name"].Value,
                    m.Groups["version"].Value,
                    m.Groups["path"].Value));
            }
        }

        return new SdkEnvironmentInfo
        {
            ActiveSdkVersion = string.IsNullOrWhiteSpace(active) ? Environment.Version.ToString() : active.Trim(),
            Sdks = sdks,
            Runtimes = runtimes
        };
    }

    /// <summary>
    /// Dynamically scores any TargetFramework moniker (e.g. net8.0, net9.0, net10.0, net12.0-windows, netstandard2.1, net48)
    /// without hardcoded SDK enums so future .NET releases are ranked automatically.
    /// </summary>
    public static int RankTargetFramework(string tfm)
    {
        if (string.IsNullOrWhiteSpace(tfm)) return 0;
        var clean = tfm.Trim();

        var modern = ModernNetTfmRegex().Match(clean);
        if (modern.Success)
        {
            var major = int.Parse(modern.Groups["major"].Value);
            var minor = int.Parse(modern.Groups["minor"].Value);
            var platformPenalty = modern.Groups["platform"].Success ? 0 : 1; // prefer portable netX.Y slightly over OS-specific when equal
            return 100_000 + major * 100 + minor * 10 + platformPenalty;
        }

        var coreApp = NetCoreAppTfmRegex().Match(clean);
        if (coreApp.Success)
        {
            return 50_000 + int.Parse(coreApp.Groups["major"].Value) * 100 + int.Parse(coreApp.Groups["minor"].Value) * 10;
        }

        var std = NetStandardTfmRegex().Match(clean);
        if (std.Success)
        {
            return 20_000 + int.Parse(std.Groups["major"].Value) * 100 + int.Parse(std.Groups["minor"].Value) * 10;
        }

        var fx = NetFrameworkTfmRegex().Match(clean);
        if (fx.Success && int.TryParse(fx.Groups["digits"].Value, out var digits))
        {
            return 10_000 + digits;
        }

        return 1_000;
    }

    public static string? SelectBestTargetFramework(IEnumerable<string> tfms, string? preferredTfm = null)
    {
        var list = tfms.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0) return null;

        if (!string.IsNullOrWhiteSpace(preferredTfm))
        {
            var exact = list.FirstOrDefault(t => string.Equals(t, preferredTfm.Trim(), StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;
        }

        return list.OrderByDescending(RankTargetFramework).First();
    }

    private static async Task<string?> RunDotnetLineAsync(string args, CancellationToken ct)
    {
        var lines = await RunDotnetLinesAsync(args, ct).ConfigureAwait(false);
        return lines.FirstOrDefault();
    }

    private static async Task<IReadOnlyList<string>> RunDotnetLinesAsync(string args, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo("dotnet", args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return [];

            var stdout = await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
            await proc.WaitForExitAsync(ct).ConfigureAwait(false);
            if (proc.ExitCode != 0) return [];

            return stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        catch
        {
            return [];
        }
    }
}
