using DIY.NDepend.Analysis.Discovery;
using DIY.NDepend.Core.Project;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class SolutionAndSdkDiscoveryTests(SampleTargetFixture fixture)
{
    [Fact]
    public async Task SdkDiscovery_FindsInstalledModernSdksAndRanksFutureTfms()
    {
        var env = await SdkDiscoveryService.DiscoverAsync();
        Assert.NotEmpty(env.ActiveSdkVersion);
        Assert.NotEmpty(env.Sdks);

        // Verify dynamic future-proof TFM ranking without hardcoded enums
        var best = SdkDiscoveryService.SelectBestTargetFramework(["net48", "netstandard2.0", "net8.0", "net9.0", "net12.0"]);
        Assert.Equal("net12.0", best);

        var explicitBest = SdkDiscoveryService.SelectBestTargetFramework(["net8.0", "net9.0", "net10.0"], preferredTfm: "net9.0");
        Assert.Equal("net9.0", explicitBest);
    }

    [Fact]
    public async Task SolutionLoader_LoadsModernSlnxAndClassicSln()
    {
        var slnxResult = await SolutionLoader.DiscoverAsync(fixture.SampleSlnxPath);
        Assert.Equal("slnx", slnxResult.TargetKind);
        Assert.Equal(3, slnxResult.Projects.Count);

        var mainSlnPath = Path.Combine(fixture.DiyRoot, "DIY.NDepend.sln");
        var slnResult = await SolutionLoader.DiscoverAsync(mainSlnPath);
        Assert.Equal("sln", slnResult.TargetKind);
        Assert.True(slnResult.Projects.Count >= 6);
    }

    [Fact]
    public void NdProjImporter_ImportsLegacyXmlProjectFile()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"ndproj_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var ndprojPath = Path.Combine(tempDir, "LegacyApp.ndproj");
            var xml = """
                <NDepend AppName="LegacyApp">
                  <OutputDir>.\Out</OutputDir>
                  <IDEFiles>
                    <IDEFile FilePath="..\..\tests\DIY.NDepend.SampleTarget\SampleTarget.slnx" />
                  </IDEFiles>
                  <CoverageFiles>
                    <CoverageFile FilePath=".\cov.xml" />
                  </CoverageFiles>
                  <Queries>
                    <Query IsActive="True">from t in JustMyCode.Types select t</Query>
                  </Queries>
                </NDepend>
                """;
            File.WriteAllText(ndprojPath, xml);

            var imported = NdProjImporter.Import(ndprojPath);
            Assert.Equal("LegacyApp", imported.Name);
            Assert.Single(imported.TargetPaths);
            Assert.Single(imported.CoverageFiles);
            Assert.Single(imported.InlineCustomQueries);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
