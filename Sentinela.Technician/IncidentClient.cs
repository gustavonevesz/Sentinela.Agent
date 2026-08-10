using System.Net.Http.Json;

namespace Sentinela.Technician;

internal sealed class IncidentClient : IDisposable
{
    private readonly HttpClient _httpClient;

    public IncidentClient(Uri serverUrl)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = serverUrl,
            Timeout = TimeSpan.FromSeconds(5)
        };
    }

    public async Task<IReadOnlyList<DeviceIncidentDto>> GetActiveAsync(
        CancellationToken cancellationToken)
    {
        var incidents = await _httpClient.GetFromJsonAsync<List<DeviceIncidentDto>>(
            "api/incidents?limit=500",
            cancellationToken);
        return incidents ?? [];
    }

    public void Dispose() => _httpClient.Dispose();
}

internal sealed record DeviceIncidentDto(
    long Id,
    string MachineName,
    string AssetTag,
    string DisplayName,
    string Department,
    string Floor,
    string IncidentType,
    string Severity,
    string Description,
    DateTimeOffset OpenedAt,
    DateTimeOffset LastUpdatedAt,
    DateTimeOffset? ResolvedAt,
    string Ipv4,
    string AgentVersion);
