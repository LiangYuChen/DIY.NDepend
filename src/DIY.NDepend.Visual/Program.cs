using System.Diagnostics;

namespace DIY.NDepend.Visual;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var port = 5190;
        var noBrowser = false;
        var build = false;
        string? target = null;
        string? tfm = null;
        string? baseline = null;

        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a.ToLowerInvariant())
            {
                case "--port" or "-p":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out var p)) port = p;
                    break;
                case "--no-browser":
                    noBrowser = true;
                    break;
                case "--build":
                    build = true;
                    break;
                case "--tfm":
                    if (i + 1 < args.Length) tfm = args[++i];
                    break;
                case "--baseline":
                    if (i + 1 < args.Length) baseline = args[++i];
                    break;
                case "--help" or "-h":
                    System.Console.WriteLine("Usage: DIY.NDepend.Visual [target] [--port 5190] [--no-browser] [--build] [--tfm <tfm>] [--baseline <snapshot>]");
                    return 0;
                default:
                    if (!a.StartsWith('-')) target ??= a;
                    break;
            }
        }

        await using var host = VisualServerHost.Create(port);
        if (!string.IsNullOrWhiteSpace(target))
        {
            System.Console.WriteLine($"Analyzing '{target}'...");
            await host.State.AnalyzeAsync(new AnalyzeRequest(target, build, tfm, baseline)).ConfigureAwait(false);
        }

        await host.StartAsync().ConfigureAwait(false);
        System.Console.WriteLine($"Visual DIY.NDepend listening at {host.BaseUrl}");
        System.Console.WriteLine("Press Ctrl+C to stop.");

        if (!noBrowser)
        {
            try
            {
                Process.Start(new ProcessStartInfo(host.BaseUrl) { UseShellExecute = true });
            }
            catch
            {
                // Ignore if headless environment cannot spawn browser
            }
        }

        await host.WaitForShutdownAsync().ConfigureAwait(false);
        return 0;
    }
}
