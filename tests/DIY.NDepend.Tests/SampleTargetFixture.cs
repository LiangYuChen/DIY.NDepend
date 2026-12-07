using DIY.NDepend.Analysis;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.CQLinq;
using Xunit;

namespace DIY.NDepend.Tests;

public sealed class SampleTargetFixture : IAsyncLifetime
{
    public string DiyRoot { get; }
    public string SampleSlnxPath { get; }
    public string SampleCoveragePath { get; }
    public CodeBaseModel CodeBase { get; private set; } = null!;
    public AnalysisEvaluationResult Evaluation { get; private set; } = null!;

    public SampleTargetFixture()
    {
        DiyRoot = FindDiyRoot();
        SampleSlnxPath = Path.Combine(DiyRoot, "tests", "DIY.NDepend.SampleTarget", "SampleTarget.slnx");
        SampleCoveragePath = Path.Combine(DiyRoot, "tests", "DIY.NDepend.SampleTarget", "sample-coverage.cobertura.xml");
    }

    public async Task InitializeAsync()
    {
        var engine = new AnalysisEngine();
        CodeBase = await engine.AnalyzeAsync(SampleSlnxPath, new AnalysisOptions
        {
            BuildBeforeAnalyze = true,
            CoverageFiles = [SampleCoveragePath]
        });
        Evaluation = AnalysisEvaluationService.Evaluate(CodeBase);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public static string FindDiyRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DIY.NDepend.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate DIY root directory containing DIY.NDepend.sln.");
    }
}

[CollectionDefinition("SampleTarget")]
public sealed class SampleTargetCollection : ICollectionFixture<SampleTargetFixture> { }
