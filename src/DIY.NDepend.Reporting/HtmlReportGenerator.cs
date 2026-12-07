using DIY.NDepend.Core.Trends;
using DIY.NDepend.CQLinq;

namespace DIY.NDepend.Reporting;

public static class HtmlReportGenerator
{
    public static string Generate(AnalysisEvaluationResult eval, TrendStoreData? trends = null)
    {
        var payload = ReportDataBuilder.Build(eval, trends);
        return WebUiAssets.BuildSpaHtml(payload, liveMode: false);
    }
}
