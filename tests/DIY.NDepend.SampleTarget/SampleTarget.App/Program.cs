using SampleTarget.Domain;
using SampleTarget.Infrastructure;
using SampleTarget.Infrastructure.Alpha;
using SampleTarget.Infrastructure.Beta;

namespace SampleTarget.App;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var runner = new WorkflowRunner();
        await runner.Execute();
    }
}

public class WorkflowRunner
{
    // Async method without 'Async' suffix -> triggers ND6004 and tests async state-machine call attribution
    public async Task Execute()
    {
        await Task.Yield();
        var processor = new ComplexOrderProcessor();
        var score = processor.ProcessOrder(3, 12, true, true, true, false, false);
#pragma warning disable CS0618
        var legacy = new LegacyService();
#pragma warning restore CS0618
        var item = new DomainItem(score, legacy.Execute());
        var alpha = new AlphaComponent();
        var beta = new BetaComponent();
        _ = alpha.Compute(beta) + item.Id;
    }
}
