using System.Net.Http.Json;
using System.Reflection;

namespace Sentinela.Agent;

internal sealed class HeartbeatClient
{
    private readonly HttpClient _httpClient;

    public HeartbeatClient(Uri serverUrl)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = serverUrl,
            Timeout = TimeSpan.FromSeconds(5)
        };
    }

    public Task<DeliveryResult> SendHeartbeatAsync(
        SystemSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var request = new HeartbeatRequest(
            snapshot.MachineName,
            snapshot.CollectedAt,
            snapshot.PrimaryIpv4,
            snapshot.IsNetworkAvailable,
            GetAgentVersion());

        return PostAsync("/api/heartbeats", request, cancellationToken);
    }

    public Task<DeliveryResult> SendInventoryAsync(
        SystemSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var request = new InventoryRequest(
            snapshot.MachineName,
            snapshot.CollectedAt,
            snapshot.WindowsVersion,
            snapshot.CurrentUser,
            snapshot.PrimaryIpv4,
            snapshot.TotalMemoryBytes,
            snapshot.Disks.Select(disk => new DiskRequest(
                disk.Name,
                disk.VolumeLabel,
                disk.TotalBytes,
                disk.FreeBytes)).ToArray(),
            GetAgentVersion());

        return PostAsync("/api/inventory", request, cancellationToken);
    }

    private async Task<DeliveryResult> PostAsync<TRequest>(
        string path,
        TRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                path,
                request,
                cancellationToken);

            return response.IsSuccessStatusCode
                ? new DeliveryResult(true, "Entregue")
                : new DeliveryResult(false, $"HTTP {(int)response.StatusCode}");
        }
        catch (HttpRequestException exception)
        {
            return new DeliveryResult(false, exception.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DeliveryResult(false, "Tempo limite excedido");
        }
    }

    private static string GetAgentVersion() =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString()
        ?? "0.1.0";

    private sealed record HeartbeatRequest(
        string MachineName,
        DateTimeOffset CollectedAt,
        string Ipv4,
        bool IsNetworkAvailable,
        string AgentVersion);

    private sealed record InventoryRequest(
        string MachineName,
        DateTimeOffset CollectedAt,
        string WindowsVersion,
        string CurrentUser,
        string Ipv4,
        ulong TotalMemoryBytes,
        IReadOnlyList<DiskRequest> Disks,
        string AgentVersion);

    private sealed record DiskRequest(
        string Name,
        string VolumeLabel,
        long TotalBytes,
        long FreeBytes);
}

internal sealed record DeliveryResult(
    bool WasDelivered,
    string Description);
