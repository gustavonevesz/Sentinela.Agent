using Microsoft.Extensions.Hosting;

namespace Sentinela.Agent;

internal sealed class AgentWorker(AgentRunner runner) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        runner.RunAsync(stoppingToken);
}
