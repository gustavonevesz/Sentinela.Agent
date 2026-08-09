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

            var inventoryDelivery = await heartbeatClient.SendInventoryAsync(
                snapshot,
                cancellationToken);
            var inventoryWasDelivered = inventoryDelivery.WasDelivered;
            reporter.ShowInventoryDelivery(inventoryDelivery);

            reporter.ShowHeartbeat(snapshot);
            var heartbeatDelivery = await heartbeatClient.SendHeartbeatAsync(
                snapshot,
                cancellationToken);
            reporter.ShowHeartbeatDelivery(heartbeatDelivery);

            using var timer = new PeriodicTimer(HeartbeatInterval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                snapshot = collector.Collect();

                if (snapshot.IsNetworkAvailable != previousNetworkState)
                {
                    reporter.ShowNetworkChange(snapshot.IsNetworkAvailable);
                    previousNetworkState = snapshot.IsNetworkAvailable;
                }

                if (!inventoryWasDelivered)
                {
                    inventoryDelivery = await heartbeatClient.SendInventoryAsync(
                        snapshot,
                        cancellationToken);
                    inventoryWasDelivered = inventoryDelivery.WasDelivered;
                    reporter.ShowInventoryDelivery(inventoryDelivery);
                }

                reporter.ShowHeartbeat(snapshot);

                heartbeatDelivery = await heartbeatClient.SendHeartbeatAsync(
                    snapshot,
                    cancellationToken);
                reporter.ShowHeartbeatDelivery(heartbeatDelivery);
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
