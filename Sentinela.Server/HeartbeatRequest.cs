namespace Sentinela.Server;

internal sealed record HeartbeatRequest(
    string MachineName,
    DateTimeOffset CollectedAt,
    string Ipv4,
    bool IsNetworkAvailable,
    string AgentVersion);
