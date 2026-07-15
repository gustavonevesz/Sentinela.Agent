using System.Net.Http.Json;
using System.Reflection;

namespace Sentinela.Agent;

internal sealed class HeartbeatClient
{
    private readonly HttpClient _httpClient;

    public HeartbeatClient(string serverUrl)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(serverUrl),
            Timeout = TimeSpan.FromSeconds(5)
        };
    }

    public async Task<HeartbeatDelivery> SendAsync(
        SystemSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var request = new HeartbeatRequest(
            snapshot.MachineName,
            snapshot.CollectedAt,
            snapshot.PrimaryIpv4,
            snapshot.IsNetworkAvailable,
            GetAgentVersion());

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/heartbeats",
                request,
                cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return new HeartbeatDelivery(true, "Entregue");
            }

            return new HeartbeatDelivery(
                false,
                $"HTTP {(int)response.StatusCode}");
        }
        catch (HttpRequestException exception)
        {
            return new HeartbeatDelivery(false, exception.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new HeartbeatDelivery(false, "Tempo limite excedido");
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
}

internal sealed record HeartbeatDelivery(
    bool WasDelivered,
    string Description);
