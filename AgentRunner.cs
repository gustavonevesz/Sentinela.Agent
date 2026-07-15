namespace Sentinela.Agent;

internal sealed class AgentRunner(
    SystemInfoCollector collector,
    ConsoleReporter reporter,
    HeartbeatClient heartbeatClient)
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(10);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = collector.Collect();
            var previousNetworkState = snapshot.IsNetworkAvailable;

            reporter.ShowSnapshot(snapshot);

            using var timer = new PeriodicTimer(HeartbeatInterval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                snapshot = collector.Collect();

                if (snapshot.IsNetworkAvailable != previousNetworkState)
                {
                    reporter.ShowNetworkChange(snapshot.IsNetworkAvailable);
                    previousNetworkState = snapshot.IsNetworkAvailable;
                }

                reporter.ShowHeartbeat(snapshot);

                var delivery = await heartbeatClient.SendAsync(snapshot, cancellationToken);
                reporter.ShowHeartbeatDelivery(delivery);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Encerramento solicitado pelo usuário.
        }
        finally
        {
            reporter.ShowShutdown();
        }
    }
}
