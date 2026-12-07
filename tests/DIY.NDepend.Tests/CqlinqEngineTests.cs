using DIY.NDepend.CQLinq;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class CqlinqEngineTests(SampleTargetFixture fixture)
{
    [Fact]
    public void BuiltInRules_AllCompileWithZeroErrors_AndDetectIntentionalViolations()
    {
        var results = fixture.Evaluation.IssuesSet.RuleResults;
        Assert.True(results.Count >= 45);
        Assert.All(results, r =>
        {
            Assert.False(r.HasCompilationError, $"Rule {r.Rule.Id} failed compilation: {r.ErrorMessage}");
            Assert.False(r.HasExecutionError, $"Rule {r.Rule.Id} failed execution: {r.ErrorMessage}");
        });

        var violatedIds = results.Where(r => r.IsViolated).Select(r => r.Rule.Id).ToHashSet();
        Assert.Contains("ND1001", violatedIds); // Methods too complex
        Assert.Contains("ND1005", violatedIds); // Deep nesting
        Assert.Contains("ND1007", violatedIds); // Poor cohesion LCOMHS
        Assert.Contains("ND2002", violatedIds); // Namespace dependency cycle
        Assert.Contains("ND3003", violatedIds); // Inheritance tree too deep
        Assert.Contains("ND3004", violatedIds); // Mutable struct
        Assert.Contains("ND3006", violatedIds); // Public instance field
        Assert.Contains("ND4001", violatedIds); // Dead types
        Assert.Contains("ND6001", violatedIds); // BadNamedRepository interface
        Assert.Contains("ND6004", violatedIds); // Async method without Async suffix
        Assert.Contains("ND7001", violatedIds); // Boxing
    }

    [Fact]
    public void InteractiveCqlinq_SupportsTopLevelLetAndReportsErrorsCleanly()
    {
        var ctx = new CqlinqContext { CodeBase = fixture.CodeBase };

        var ok = CqlinqCompiler.ExecuteInteractive("""
            // <Name>Complex Methods Query</Name>
            warnif count > 0
            let minCc = 10
            from m in JustMyCode.Methods
            where m.CyclomaticComplexity >= minCc
            orderby m.CyclomaticComplexity descending
            select new { m.FullName, m.CyclomaticComplexity }
            """, ctx);

        Assert.True(ok.Success);
        Assert.NotEmpty(ok.Rows);
        Assert.Contains(ok.Rows, r => r["FullName"]?.ToString()?.Contains("ProcessOrder") == true);

        var bad = CqlinqCompiler.ExecuteInteractive("from x in UnknownCollection select x", ctx);
        Assert.False(bad.Success);
        Assert.NotEmpty(bad.Diagnostics);
    }
}
