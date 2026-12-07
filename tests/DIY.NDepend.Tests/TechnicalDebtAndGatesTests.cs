using DIY.NDepend.Core.Snapshots;
using DIY.NDepend.Core.TechnicalDebt;
using DIY.NDepend.Core.Trends;
using DIY.NDepend.CQLinq;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class TechnicalDebtAndGatesTests(SampleTargetFixture fixture)
{
    [Fact]
    public void SuppressMessage_SuppressesTargetedIssue()
    {
        var suppressed = fixture.Evaluation.IssuesSet.AllIssues
            .Where(i => i.RuleId == "ND7005" && i.CodeElementName == "FormatLabel")
            .ToList();

        Assert.Single(suppressed);
        Assert.True(suppressed[0].IsSuppressed);
    }

    [Fact]
    public void DebtRatingAndQualityGates_ComputeExpectedResults()
    {
        var issuesSet = fixture.Evaluation.IssuesSet;
        Assert.True(issuesSet.TotalDebt > Debt.Zero);
        Assert.NotEmpty(issuesSet.QualityGates);
        Assert.Contains(issuesSet.QualityGates, g => g.Definition.Id == "QG02" && g.Fail); // ND2002 critical rule violated
    }

    [Fact]
    public void SnapshotCompareAndTrends_DetectBreakingChangesAndPersist()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"nd_snap_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var snapPath = Path.Combine(tempDir, "base.ndsnapshot");
            var snapshot = SnapshotStore.CreateFrom(fixture.CodeBase, fixture.Evaluation.IssuesSet);
            snapshot.Types.Add(new SnapshotType
            {
                FullName = "SampleTarget.Domain.RemovedPublicApiType",
                AssemblyName = "SampleTarget.Domain",
                Visibility = Core.CodeModel.Visibility.Public,
                IsPubliclyVisible = true
            });
            SnapshotStore.Save(snapPath, snapshot);

            var loaded = SnapshotStore.Load(snapPath);
            var compare = new CompareContext(fixture.CodeBase, loaded);
            var evalWithDiff = AnalysisEvaluationService.Evaluate(fixture.CodeBase, compare);

            Assert.NotNull(evalWithDiff.IssuesSetDiff);
            Assert.Contains(evalWithDiff.IssuesSet.ActiveIssues, i => i.RuleId == "ND8001");

            var trendPath = Path.Combine(tempDir, "trends.json");
            var store = new TrendStore(trendPath, "SampleTarget");
            store.AppendPoint(BuiltInTrendMetricsCatalog.CreatePoint(fixture.CodeBase, evalWithDiff.IssuesSet));
            store.Save();

            var reloadedStore = new TrendStore(trendPath);
            Assert.Single(reloadedStore.Data.DataPoints);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
