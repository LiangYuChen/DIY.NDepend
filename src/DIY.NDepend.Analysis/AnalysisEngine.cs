using DIY.NDepend.Analysis.Coverage;
using DIY.NDepend.Analysis.Discovery;
using DIY.NDepend.Analysis.IL;
using DIY.NDepend.Analysis.Source;
using DIY.NDepend.Core.Algorithms;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Project;

namespace DIY.NDepend.Analysis;

public sealed class AnalysisOptions
{
    public bool BuildBeforeAnalyze { get; init; }
    public string Configuration { get; init; } = "Debug";
    public string? TargetFrameworkOverride { get; init; }
    public IReadOnlyList<string> CoverageFiles { get; init; } = [];
    public IReadOnlyList<string> ExcludePatterns { get; init; } = [];
    public bool IncludeThirdPartyAssemblies { get; init; } = true;
}

public sealed class AnalysisEngine
{
    public async Task<CodeBaseModel> AnalyzeAsync(
        string targetPath,
        AnalysisOptions? options = null,
        CancellationToken ct = default)
    {
        options ??= new AnalysisOptions();
        var sdkInfo = await SdkDiscoveryService.DiscoverAsync(ct).ConfigureAwait(false);
        var logs = new List<AnalysisLogEntry>();

        // 1. Optional build before analysis
        if (options.BuildBeforeAnalyze)
        {
            var buildTarget = targetPath;
            if (targetPath.EndsWith(".diydproj", StringComparison.OrdinalIgnoreCase) ||
                targetPath.EndsWith(".ndproj", StringComparison.OrdinalIgnoreCase))
            {
                var preDiscover = await SolutionLoader.DiscoverAsync(targetPath, options.TargetFrameworkOverride, ct).ConfigureAwait(false);
                if (preDiscover.ProjectConfig?.TargetPaths.Count > 0)
                {
                    buildTarget = preDiscover.ProjectConfig.TargetPaths[0];
                }
            }

            if (buildTarget.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
                buildTarget.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase) ||
                buildTarget.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                var (ok, buildOutput) = await MsBuildProjectEvaluator.RunBuildAsync(buildTarget, options.Configuration, ct).ConfigureAwait(false);
                if (!ok)
                {
                    logs.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"dotnet build reported issues:\n{buildOutput}", nameof(AnalysisEngine)));
                }
            }
        }

        // 2. Discover solution / projects / assemblies
        var discovery = await SolutionLoader.DiscoverAsync(targetPath, options.TargetFrameworkOverride, ct).ConfigureAwait(false);
        logs.AddRange(discovery.Logs);

        var codeBase = new CodeBaseModel
        {
            TargetPath = Path.GetFullPath(targetPath),
            AnalyzedAt = DateTimeOffset.UtcNow,
            SdkVersion = sdkInfo.ActiveSdkVersion
        };
        codeBase.AnalysisLogsList.AddRange(logs);

        var metadataAnalyzer = new MetadataAssemblyAnalyzer();
        var analyzedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var thirdPartyCandidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var projectAssemblies = new Dictionary<string, AssemblyModel>(StringComparer.OrdinalIgnoreCase);
        var sourceProjects = new Dictionary<string, List<SourceFileAnalysisResult>>(StringComparer.OrdinalIgnoreCase);

        // 3. Analyze discovered MSBuild projects (IL/PDB + Roslyn Source Fusion)
        foreach (var proj in discovery.Projects)
        {
            ct.ThrowIfCancellationRequested();

            var sourceResults = new List<SourceFileAnalysisResult>();
            foreach (var srcFile in proj.SourceFiles)
            {
                if (!File.Exists(srcFile)) continue;
                try
                {
                    sourceResults.Add(RoslynSourceAnalyzer.AnalyzeFile(srcFile));
                    if (!codeBase.SourceFilesList.Contains(srcFile, StringComparer.OrdinalIgnoreCase))
                    {
                        codeBase.SourceFilesList.Add(srcFile);
                    }
                }
                catch (Exception ex)
                {
                    codeBase.AnalysisLogsList.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"Source parse error for {srcFile}: {ex.Message}", nameof(RoslynSourceAnalyzer)));
                }
            }

            AssemblyModel asmModel;
            if (!string.IsNullOrWhiteSpace(proj.TargetPath) && File.Exists(proj.TargetPath))
            {
                analyzedPaths.Add(proj.TargetPath);
                asmModel = metadataAnalyzer.AnalyzeAssembly(
                    proj.TargetPath,
                    isThirdParty: false,
                    projectFilePath: proj.ProjectFilePath,
                    targetFrameworkOverride: string.IsNullOrWhiteSpace(proj.TargetFramework) ? null : proj.TargetFramework,
                    logs: codeBase.AnalysisLogsList);

                RoslynSourceAnalyzer.FuseIntoAssembly(asmModel, sourceResults);

                // Collect adjacent local DLLs in bin folder as potential third-party references
                if (options.IncludeThirdPartyAssemblies)
                {
                    var binDir = Path.GetDirectoryName(proj.TargetPath);
                    if (!string.IsNullOrEmpty(binDir) && Directory.Exists(binDir))
                    {
                        foreach (var refName in asmModel.RawReferencedAssemblyNames)
                        {
                            var candidate = Path.Combine(binDir, refName + ".dll");
                            if (File.Exists(candidate))
                            {
                                thirdPartyCandidates.Add(Path.GetFullPath(candidate));
                            }
                        }
                    }
                }
            }
            else
            {
                codeBase.AnalysisLogsList.Add(new AnalysisLogEntry(
                    AnalysisLogSeverity.Warning,
                    $"Compiled assembly not found for '{proj.Name}'. Using source-only Roslyn fallback (run with --build for full IL metrics).",
                    nameof(AnalysisEngine)));
                asmModel = RoslynSourceAnalyzer.BuildSourceOnlyAssembly(proj.AssemblyName, proj.ProjectFilePath, proj.TargetFramework, sourceResults);
                sourceProjects.Add(proj.ProjectFilePath, sourceResults);
            }

            codeBase.AssembliesList.Add(asmModel);
            projectAssemblies.Add(proj.ProjectFilePath, asmModel);
        }

        SourceDependencyAnalyzer.Analyze(discovery.Projects, projectAssemblies, sourceProjects, ct);

        // 4. Analyze standalone DLL/EXE targets
        foreach (var dll in discovery.StandaloneAssemblies)
        {
            ct.ThrowIfCancellationRequested();
            if (!analyzedPaths.Add(dll)) continue;

            var asmModel = metadataAnalyzer.AnalyzeAssembly(dll, isThirdParty: false, logs: codeBase.AnalysisLogsList);
            codeBase.AssembliesList.Add(asmModel);
        }

        // 5. Analyze referenced third-party local assemblies (excluding already-analyzed Application assemblies)
        var appAssemblyNames = codeBase.AssembliesList.Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var tpDll in thirdPartyCandidates)
        {
            if (analyzedPaths.Contains(tpDll)) continue;
            var fileNameNoExt = Path.GetFileNameWithoutExtension(tpDll);
            if (appAssemblyNames.Contains(fileNameNoExt)) continue;

            try
            {
                analyzedPaths.Add(tpDll);
                var tpModel = metadataAnalyzer.AnalyzeAssembly(tpDll, isThirdParty: true, logs: codeBase.AnalysisLogsList);
                if (!appAssemblyNames.Contains(tpModel.Name))
                {
                    codeBase.AssembliesList.Add(tpModel);
                }
            }
            catch (Exception ex)
            {
                codeBase.AnalysisLogsList.Add(new AnalysisLogEntry(AnalysisLogSeverity.Info, $"Skipped third-party assembly {tpDll}: {ex.Message}", nameof(AnalysisEngine)));
            }
        }

        // 6. Import code coverage files (from options + project config)
        var allCoverageFiles = new List<string>(options.CoverageFiles);
        if (discovery.ProjectConfig?.CoverageFiles is { Count: > 0 } cfgCov)
        {
            allCoverageFiles.AddRange(cfgCov);
        }
        if (allCoverageFiles.Count > 0)
        {
            var matched = CoverageImporter.ImportCoverageFiles(codeBase, allCoverageFiles, codeBase.AnalysisLogsList);
            codeBase.AnalysisLogsList.Add(new AnalysisLogEntry(AnalysisLogSeverity.Info, $"Imported coverage data for {matched} method records.", nameof(CoverageImporter)));
        }

        // 7. Compute cross-references, state machine attribution, Tarjan SCC cycles, PageRank, A/I/D/H, BuildOrder
        MetricsCalculator.ComputeAll(codeBase);

        return codeBase;
    }
}
