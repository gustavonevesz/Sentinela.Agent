namespace Sentinela.Server;

internal sealed class DeviceRegistry
{
    private static readonly TimeSpan OfflineTolerance = TimeSpan.FromSeconds(15);
    private readonly Dictionary<string, DeviceState> _devices =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private readonly DeviceMetadataStore _metadataStore;

    public DeviceRegistry(DeviceMetadataStore metadataStore)
    {
        _metadataStore = metadataStore;
    }

    public void Receive(HeartbeatRequest heartbeat, DateTimeOffset receivedAt)
    {
        lock (_lock)
        {
            var isNew = !_devices.TryGetValue(heartbeat.MachineName, out var previous);
            var returnedOnline = previous is { IsOnline: false };
            var metadata = _metadataStore.Get(heartbeat.MachineName);

            _devices[heartbeat.MachineName] = new DeviceState(
                heartbeat.MachineName,
                metadata.AssetTag,
                metadata.DisplayName,
                metadata.Department,
                metadata.Floor,
                previous?.WindowsVersion,
                previous?.CurrentUser,
                heartbeat.Ipv4,
                heartbeat.AgentVersion,
                previous?.TotalMemoryBytes,
                previous?.Disks ?? [],
                heartbeat.CollectedAt,
                receivedAt,
                true);

            var eventDescription = isNew
                ? "NOVO AGENT"
                : returnedOnline
                    ? "ONLINE NOVAMENTE"
                    : "Heartbeat recebido";

            Console.WriteLine(
                $"[{receivedAt:HH:mm:ss}] {eventDescription} | " +
                $"{heartbeat.MachineName} | IP: {heartbeat.Ipv4} | " +
                $"Agent: {heartbeat.AgentVersion}");
        }
    }

    public void ReceiveInventory(InventoryRequest inventory, DateTimeOffset receivedAt)
    {
        lock (_lock)
        {
            _devices.TryGetValue(inventory.MachineName, out var previous);
            var metadata = _metadataStore.Get(inventory.MachineName);

            _devices[inventory.MachineName] = new DeviceState(
                inventory.MachineName,
                metadata.AssetTag,
                metadata.DisplayName,
                metadata.Department,
                metadata.Floor,
                inventory.WindowsVersion,
                inventory.CurrentUser,
                inventory.Ipv4,
                inventory.AgentVersion,
                inventory.TotalMemoryBytes,
                inventory.Disks.Select(disk => new DiskState(
                    disk.Name,
                    disk.VolumeLabel,
                    disk.TotalBytes,
                    disk.FreeBytes)).ToArray(),
                inventory.CollectedAt,
                receivedAt,
                true);

            Console.WriteLine(
                $"[{receivedAt:HH:mm:ss}] INVENTÁRIO RECEBIDO | " +
                $"{inventory.MachineName} | RAM: {inventory.TotalMemoryBytes} bytes | " +
                $"Discos: {inventory.Disks.Count}");
        }
    }

    public IReadOnlyList<DeviceState> GetAll()
    {
        lock (_lock)
        {
            return _devices.Values
                .OrderBy(device => device.MachineName)
                .ToArray();
        }
    }

    public MetadataUpdateResult UpdateMetadata(
        string machineName,
        DeviceMetadataUpdateRequest request)
    {
        lock (_lock)
        {
            if (!_devices.TryGetValue(machineName, out var device))
            {
                return MetadataUpdateResult.NotFound(
                    "O computador ainda nao foi registrado pelo Agent.");
            }

            var result = _metadataStore.Update(machineName, request);
            if (result.Status != MetadataUpdateStatus.Success ||
                result.Metadata is null)
            {
                return result;
            }

            _devices[machineName] = device with
            {
                AssetTag = result.Metadata.AssetTag,
                DisplayName = result.Metadata.DisplayName,
                Department = result.Metadata.Department,
                Floor = result.Metadata.Floor
            };

            return result;
        }
    }

    public void MarkOfflineDevices(DateTimeOffset now)
    {
        lock (_lock)
        {
            foreach (var (machineName, device) in _devices.ToArray())
            {
                if (!device.IsOnline || now - device.LastReceivedAt <= OfflineTolerance)
                {
                    continue;
                }

                _devices[machineName] = device with { IsOnline = false };
                Console.WriteLine(
                    $"[{now:HH:mm:ss}] OFFLINE | {machineName} | " +
                    $"Último contato: {device.LastReceivedAt:HH:mm:ss}");
            }
        }
    }
}

internal sealed record DeviceState(
    string MachineName,
    string AssetTag,
    string DisplayName,
    string Department,
    string Floor,
    string? WindowsVersion,
    string? CurrentUser,
    string Ipv4,
    string AgentVersion,
    ulong? TotalMemoryBytes,
    IReadOnlyList<DiskState> Disks,
    DateTimeOffset CollectedAt,
    DateTimeOffset LastReceivedAt,
    bool IsOnline);

internal sealed record DiskState(
    string Name,
    string VolumeLabel,
    long TotalBytes,
    long FreeBytes);
