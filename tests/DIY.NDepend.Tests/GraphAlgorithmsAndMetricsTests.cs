using DIY.NDepend.Core.Algorithms;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class GraphAlgorithmsAndMetricsTests(SampleTargetFixture fixture)
{
    [Fact]
    public void TarjanScc_DetectsNamespaceAndTypeCyclesAndComputesBuildOrder()
    {
        var cb = fixture.CodeBase;

        // SampleTarget assemblies themselves are acyclic -> BuildOrder must put Domain first, App last
        Assert.Empty(cb.AssemblyCycles);
        Assert.Equal(3, cb.BuildOrder.Count);
        Assert.Equal("SampleTarget.Domain", cb.BuildOrder[0].Name);
        Assert.Equal("SampleTarget.App", cb.BuildOrder[^1].Name);

        // Alpha <-> Beta namespace & type cycles must be detected
        Assert.NotEmpty(cb.NamespaceCycles);
        Assert.NotEmpty(cb.TypeCycles);
        Assert.Contains(cb.NamespaceCycles.SelectMany(c => c), n => n.FullName == "SampleTarget.Infrastructure.Alpha");
        Assert.Contains(cb.TypeCycles.SelectMany(c => c), t => t.Name == "AlphaComponent");
    }

    [Fact]
    public void CohesionInheritanceAndDeadCode_AreComputedProperly()
    {
        var god = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "DisjointGodService");
        Assert.True(god.LCOMHS > 0.8);

        var deep = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "Layer5Leaf");
        Assert.True(deep.DepthOfInheritance >= 5);

        var mutableStruct = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "MutablePoint");
        var immutableStruct = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "ImmutablePoint");
        Assert.False(mutableStruct.IsImmutable);
        Assert.True(immutableStruct.IsImmutable);

        var deadTypes = DeadCodeAnalyzer.FindDeadTypes(fixture.CodeBase);
        var deadMethods = DeadCodeAnalyzer.FindDeadMethods(fixture.CodeBase);
        var deadFields = DeadCodeAnalyzer.FindDeadFields(fixture.CodeBase);

        Assert.Contains(deadTypes.Keys, t => t.Name == "DeadHelperType");
        Assert.Contains(deadMethods.Keys, m => m.Name == "DeadMethod");
        Assert.Contains(deadFields, f => f.Name == "_deadField");
    }

    [Fact]
    public void MultiAssemblyDuplicateInternalNames_DoNotCollideDuringMetricComputation()
    {
        var cb = new DIY.NDepend.Core.CodeModel.CodeBaseModel();
        foreach (var asmName in new[] { "AsmOne", "AsmTwo" })
        {
            var asm = new DIY.NDepend.Core.CodeModel.AssemblyModel { Name = asmName, FullName = asmName };
            var ns = new DIY.NDepend.Core.CodeModel.NamespaceModel { Name = "(global)", FullName = "(global)", ParentAssemblyModel = asm };
            var privDetails = new DIY.NDepend.Core.CodeModel.TypeModel
            {
                Name = "<PrivateImplementationDetails>",
                FullName = "<PrivateImplementationDetails>",
                ParentAssemblyModel = asm,
                ParentNamespaceModel = ns,
                IsGeneratedByCompiler = true
            };
            ns.TypesList.Add(privDetails);
            asm.NamespacesList.Add(ns);
            cb.AssembliesList.Add(asm);
        }

        MetricsCalculator.ComputeAll(cb);
        Assert.Equal(2, cb.Application.Assemblies.Count);
    }
}
