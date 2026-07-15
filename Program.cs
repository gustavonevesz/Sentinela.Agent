using Sentinela.Agent;

using var cancellationSource = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellationSource.Cancel();
};

var runner = new AgentRunner(
    new SystemInfoCollector(),
    new ConsoleReporter(),
    new HeartbeatClient(
        Environment.GetEnvironmentVariable("SENTINELA_SERVER_URL")
        ?? "http://192.168.0.4:5080"));

await runner.RunAsync(cancellationSource.Token);
