namespace Sentinela.Server;

internal sealed class DeviceRegistry
{
    private static readonly TimeSpan OfflineTolerance = TimeSpan.FromSeconds(15);
    private readonly Dictionary<string, DeviceState> _devices =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private readonly DeviceMetadataStore _metadataStore;
    private readonly DeviceEventStore _eventStore;
    private readonly DeviceIncidentStore _incidentStore;

    public DeviceRegistry(
        DeviceMetadataStore metadataStore,
        DeviceEventStore eventStore,
        DeviceIncidentStore incidentStore)
    {
        _metadataStore = metadataStore;
        _eventStore = eventStore;
        _incidentStore = incidentStore;
    }

    public void Receive(HeartbeatRequest heartbeat, DateTimeOffset receivedAt)
    {
        lock (_lock)
        {
            var isNew = !_devices.TryGetValue(heartbeat.MachineName, out var previous);
            var returnedOnline = previous is { IsOnline: false };
            var metadata = _metadataStore.Get(heartbeat.MachineName);
            var incidentDevice = new IncidentDeviceSnapshot(
                heartbeat.MachineName,
                metadata.AssetTag,
                metadata.DisplayName,
                metadata.Department,
                metadata.Floor,
                heartbeat.Ipv4,
                heartbeat.AgentVersion);
            var resolvedIncident = TryResolveOfflineIncident(
                incidentDevice,
                receivedAt);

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
                : returnedOnline || resolvedIncident
                    ? "ONLINE NOVAMENTE"
                    : "Heartbeat recebido";

            Console.WriteLine(
                $"[{receivedAt:HH:mm:ss}] {eventDescription} | " +
                $"{heartbeat.MachineName} | IP: {heartbeat.Ipv4} | " +
                $"Agent: {heartbeat.AgentVersion}");

            if (isNew && !HasRecordedEvents(heartbeat.MachineName))
            {
                TryAddEvent(new DeviceEventEntry(
                    heartbeat.MachineName,
                    metadata.AssetTag,
                    metadata.DisplayName,
                    metadata.Department,
                    metadata.Floor,
                    DeviceEventTypes.Discovered,
                    "Computador detectado pelo Sentinela.",
                    receivedAt,
                    heartbeat.Ipv4,
                    heartbeat.AgentVersion));
            }
            else if (returnedOnline || resolvedIncident)
            {
                TryAddEvent(new DeviceEventEntry(
                    heartbeat.MachineName,
                    metadata.AssetTag,
                    metadata.DisplayName,
                    metadata.Department,
                    metadata.Floor,
                    DeviceEventTypes.Online,
                    "Conexao com o computador restabelecida.",
                    receivedAt,
                    heartbeat.Ipv4,
                    heartbeat.AgentVersion));
            }
        }
    }

    public void ReceiveInventory(InventoryRequest inventory, DateTimeOffset receivedAt)
    {
        lock (_lock)
        {
            var isNew = !_devices.TryGetValue(inventory.MachineName, out var previous);
            var returnedOnline = previous is { IsOnline: false };
            var metadata = _metadataStore.Get(inventory.MachineName);
            var incidentDevice = new IncidentDeviceSnapshot(
                inventory.MachineName,
                metadata.AssetTag,
                metadata.DisplayName,
                metadata.Department,
                metadata.Floor,
                inventory.Ipv4,
                inventory.AgentVersion);
            var resolvedIncident = TryResolveOfflineIncident(
                incidentDevice,
                receivedAt);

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

            if (isNew && !HasRecordedEvents(inventory.MachineName))
            {
                TryAddEvent(new DeviceEventEntry(
                    inventory.MachineName,
                    metadata.AssetTag,
                    metadata.DisplayName,
                    metadata.Department,
                    metadata.Floor,
                    DeviceEventTypes.Discovered,
                    "Computador detectado pelo Sentinela.",
                    receivedAt,
                    inventory.Ipv4,
                    inventory.AgentVersion));
            }
            else if (returnedOnline || resolvedIncident)
            {
                TryAddEvent(new DeviceEventEntry(
                    inventory.MachineName,
                    metadata.AssetTag,
                    metadata.DisplayName,
                    metadata.Department,
                    metadata.Floor,
                    DeviceEventTypes.Online,
                    "Conexao com o computador restabelecida.",
                    receivedAt,
                    inventory.Ipv4,
                    inventory.AgentVersion));
            }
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

            var updatedDevice = device with
            {
                AssetTag = result.Metadata.AssetTag,
                DisplayName = result.Metadata.DisplayName,
                Department = result.Metadata.Department,
                Floor = result.Metadata.Floor
            };
            _devices[machineName] = updatedDevice;

            TryUpdateActiveIncident(ToIncidentSnapshot(updatedDevice));

            TryAddEvent(new DeviceEventEntry(
                machineName,
                result.Metadata.AssetTag,
                result.Metadata.DisplayName,
                result.Metadata.Department,
                result.Metadata.Floor,
                DeviceEventTypes.MetadataUpdated,
                "Cadastro administrativo atualizado.",
                DateTimeOffset.Now,
                device.Ipv4,
                device.AgentVersion));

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

                if (!TryOpenOfflineIncident(ToIncidentSnapshot(device), now))
                {
                    continue;
                }

                TryAddEvent(new DeviceEventEntry(
                    machineName,
                    device.AssetTag,
                    device.DisplayName,
                    device.Department,
                    device.Floor,
                    DeviceEventTypes.Offline,
                    "Conexao com o computador perdida.",
                    now,
                    device.Ipv4,
                    device.AgentVersion));
            }
        }
    }

    private void TryAddEvent(DeviceEventEntry entry)
    {
        try
        {
            _eventStore.Add(entry);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"[{DateTimeOffset.Now:HH:mm:ss}] " +
                $"Falha ao gravar historico: {exception.Message}");
        }
    }

    private bool HasRecordedEvents(string machineName)
    {
        try
        {
            return _eventStore.HasAnyForDevice(machineName);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"[{DateTimeOffset.Now:HH:mm:ss}] " +
                $"Falha ao consultar historico: {exception.Message}");
            return true;
        }
    }

    private bool TryOpenOfflineIncident(
        IncidentDeviceSnapshot device,
        DateTimeOffset openedAt)
    {
        try
        {
            return _incidentStore.OpenOffline(device, openedAt);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"[{DateTimeOffset.Now:HH:mm:ss}] " +
                $"Falha ao abrir incidente: {exception.Message}");
            return true;
        }
    }

    private bool TryResolveOfflineIncident(
        IncidentDeviceSnapshot device,
        DateTimeOffset resolvedAt)
    {
        try
        {
            return _incidentStore.ResolveOffline(device, resolvedAt);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"[{DateTimeOffset.Now:HH:mm:ss}] " +
                $"Falha ao resolver incidente: {exception.Message}");
            return false;
        }
    }

    private void TryUpdateActiveIncident(IncidentDeviceSnapshot device)
    {
        try
        {
            _incidentStore.UpdateActiveMetadata(device);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"[{DateTimeOffset.Now:HH:mm:ss}] " +
                $"Falha ao atualizar incidente: {exception.Message}");
        }
    }

    private static IncidentDeviceSnapshot ToIncidentSnapshot(DeviceState device) =>
        new(
            device.MachineName,
            device.AssetTag,
            device.DisplayName,
            device.Department,
            device.Floor,
            device.Ipv4,
            device.AgentVersion);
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
