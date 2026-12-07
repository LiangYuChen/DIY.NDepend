using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DIY.NDepend.Visual;
using Xunit;

namespace DIY.NDepend.Tests;

[Collection("SampleTarget")]
public sealed class VisualServerApiTests(SampleTargetFixture fixture)
{
    [Fact]
    public async Task VisualServerHost_ServesUiReportAndLiveCqlinqApi()
    {
        await using var host = VisualServerHost.Create(port: 0);
        await host.State.AnalyzeAsync(new AnalyzeRequest(fixture.SampleSlnxPath));
        await host.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };

        var htmlResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, htmlResp.StatusCode);
        var html = await htmlResp.Content.ReadAsStringAsync();
        Assert.Contains("const LIVE_MODE = true;", html);

        var health = await client.GetFromJsonAsync<JsonElement>("/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());

        var report = await client.GetFromJsonAsync<JsonElement>("/api/report");
        Assert.True(report.GetProperty("summary").GetProperty("typesCount").GetInt32() > 0);

        var queryResp = await client.PostAsJsonAsync("/api/query", new
        {
            query = "from t in JustMyCode.Types orderby t.NbLinesOfCode descending select new { t.FullName, t.NbLinesOfCode }"
        });
        Assert.Equal(HttpStatusCode.OK, queryResp.StatusCode);
        var queryJson = await queryResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(queryJson.GetProperty("success").GetBoolean());
        Assert.True(queryJson.GetProperty("totalCount").GetInt32() > 0);

        var sarifResp = await client.GetAsync("/api/export/sarif");
        Assert.Equal(HttpStatusCode.OK, sarifResp.StatusCode);
    }
}
