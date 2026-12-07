using System.Text.Json;
using System.Xml.Linq;
using DIY.NDepend.Reporting;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class CoverageAndReportingTests(SampleTargetFixture fixture)
{
    [Fact]
    public void CoverageImport_PopulatesMethodAndAssemblyCoverage()
    {
        Assert.True(fixture.CodeBase.CoverageDataAvailable);
        var procType = fixture.CodeBase.JustMyCode.Types.First(t => t.Name == "ComplexOrderProcessor");
        var processOrder = procType.Methods.First(m => m.Name == "ProcessOrder");

        Assert.True(processOrder.CoverageDataAvailable);
        Assert.Equal(4, processOrder.NbLinesOfCodeCovered);
        Assert.Equal(6, processOrder.NbLinesOfCodeNotCovered);
        Assert.Equal(40.0, processOrder.PercentageCoverage);
    }

    [Fact]
    public void Generators_ProduceSelfContainedHtmlValidSarifJsonMdXml()
    {
        var html = HtmlReportGenerator.Generate(fixture.Evaluation);
        Assert.Contains("DIY.NDepend", html);
        Assert.Contains("SampleTarget.slnx", html);
        Assert.DoesNotContain("https://cdn.", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://unpkg.", html, StringComparison.OrdinalIgnoreCase);

        var sarif = SarifReportGenerator.Generate(fixture.Evaluation);
        using var sarifDoc = JsonDocument.Parse(sarif);
        Assert.Equal("2.1.0", sarifDoc.RootElement.GetProperty("version").GetString());
        Assert.True(sarifDoc.RootElement.GetProperty("runs")[0].GetProperty("results").GetArrayLength() > 0);

        var json = JsonReportGenerator.Generate(fixture.Evaluation);
        using var jsonDoc = JsonDocument.Parse(json);
        Assert.True(jsonDoc.RootElement.GetProperty("rules").GetArrayLength() >= 45);

        var md = MarkdownReportGenerator.Generate(fixture.Evaluation);
        Assert.Contains("## Quality Gates", md);

        var xml = XmlReportGenerator.Generate(fixture.Evaluation);
        var xdoc = XDocument.Parse(xml);
        Assert.Equal("NDepend", xdoc.Root?.Name.LocalName);
    }
}
