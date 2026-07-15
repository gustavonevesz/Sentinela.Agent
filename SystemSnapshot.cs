namespace Sentinela.Agent;

internal sealed record SystemSnapshot(
    DateTimeOffset CollectedAt,
    string MachineName,
    string WindowsVersion,
    string CurrentUser,
    string PrimaryIpv4,
    bool IsNetworkAvailable,
    ulong TotalMemoryBytes,
    IReadOnlyList<DiskSnapshot> Disks);

internal sealed record DiskSnapshot(
    string Name,
    string VolumeLabel,
    long TotalBytes,
    long FreeBytes);
