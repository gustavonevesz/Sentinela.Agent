namespace Sentinela.Server;

internal sealed record HeartbeatRequest(
    string MachineName,
    DateTimeOffset CollectedAt,
    string Ipv4,
    bool IsNetworkAvailable,
    string AgentVersion);

internal sealed record InventoryRequest(
    string MachineName,
    DateTimeOffset CollectedAt,
    string WindowsVersion,
    string CurrentUser,
    string Ipv4,
    ulong TotalMemoryBytes,
    IReadOnlyList<DiskRequest> Disks,
    string AgentVersion);

internal sealed record DiskRequest(
    string Name,
    string VolumeLabel,
    long TotalBytes,
    long FreeBytes);
