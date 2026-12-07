using DIY.NDepend.Analysis;
using DIY.NDepend.CQLinq;
using DIY.NDepend.Reporting;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class IlAndRoslynAnalysisTests(SampleTargetFixture fixture)
{
    [Fact]
    public void HybridEngine_ExtractsIlAndRoslynMetricsAccurately()
    {
        var procType = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "ComplexOrderProcessor");
        var processMethod = procType.Methods.First(m => m.Name == "ProcessOrder");

        Assert.True(processMethod.NbILInstructions > 20);
        Assert.True(processMethod.CyclomaticComplexity > 15);
        Assert.True(processMethod.SourceNestingDepth > 4);
        Assert.True(processMethod.IsUsingBoxing);
        Assert.True(processMethod.IsUsingUnboxing);
        Assert.True(processMethod.SourceFileDeclAvailable);
        Assert.Equal(7, processMethod.NbParameters);
    }

    [Fact]
    public void AsyncStateMachineAttribution_LinksCallerToCallee()
    {
        var runnerType = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "WorkflowRunner");
        var executeMethod = runnerType.Methods.First(m => m.Name == "Execute");

        Assert.True(executeMethod.IsAsync);
        Assert.Contains(executeMethod.MethodsCalled, m => m.Name == "ProcessOrder");
        Assert.Contains(runnerType.TypesUsed, t => t.Name == "ComplexOrderProcessor");
        Assert.Contains(runnerType.TypesUsed, t => t.Name == "LegacyService");
    }
}

public sealed class SourceOnlyDependencyTests
{
    [Fact]
    public async Task UnbuiltSolution_ReportsDependenciesAtAllThreeLevels()
    {
        var directory = Directory.CreateTempSubdirectory("diy-ndepend-dependencies-");
        try
        {
            var slnx = Path.Combine(directory.FullName, "Unbuilt.slnx");
            await File.WriteAllTextAsync(slnx, """
                <Solution><Project Path="App/App.csproj" /><Project Path="Library/Library.csproj" /></Solution>
                """);
            WriteProject("Library", "", """
                namespace Library;
                public class Factory<T> { public static int Create() => 42; }
                """);
            WriteProject("App", """<ProjectReference Include="../Library/Library.csproj" />""", """
                using Factory = Library.Factory<string>;
                namespace App;
                public class Consumer { public int Read() => Factory.Create(); }
                """);

            var codeBase = await new AnalysisEngine().AnalyzeAsync(slnx);
            var graphs = ReportDataBuilder.Build(AnalysisEvaluationService.Evaluate(codeBase)).Graphs;

            Assert.Contains(graphs.Assemblies.Edges, edge => edge.From == "App" && edge.To == "Library");
            Assert.Contains(graphs.Namespaces.Edges, edge => edge.From == "App::App" && edge.To == "Library::Library");
            Assert.Contains(graphs.Types.Edges, edge => edge.From == "App::App.Consumer" && edge.To == "Library::Library.Factory`1");

            void WriteProject(string name, string references, string source)
            {
                var path = directory.CreateSubdirectory(name).FullName;
                File.WriteAllText(Path.Combine(path, name + ".csproj"), $"""
                    <Project Sdk="Microsoft.NET.Sdk">
                      <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
                      <ItemGroup>{references}</ItemGroup>
                    </Project>
                    """);
                File.WriteAllText(Path.Combine(path, name + ".cs"), source);
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
