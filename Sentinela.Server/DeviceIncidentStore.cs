using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Sentinela.Server;

internal sealed class DeviceIncidentStore
{
    private readonly string _connectionString;
    private readonly object _lock = new();
    private readonly HashSet<string> _activeOfflineMachines =
        new(StringComparer.OrdinalIgnoreCase);

    public DeviceIncidentStore(IConfiguration configuration)
    {
        var dataDirectory = ServerDataDirectory.Resolve(configuration);
        Directory.CreateDirectory(dataDirectory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "sentinela-history.db"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            DefaultTimeout = 5
        }.ToString();

        Initialize();
        LoadActiveOfflineMachines();
    }

    public bool OpenOffline(IncidentDeviceSnapshot device, DateTimeOffset openedAt)
    {
        lock (_lock)
        {
            if (_activeOfflineMachines.Contains(device.MachineName))
            {
                return false;
            }

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT OR IGNORE INTO device_incidents (
                    machine_name,
                    asset_tag,
                    display_name,
                    department,
                    floor,
                    incident_type,
                    severity,
                    description,
                    opened_at,
                    last_updated_at,
                    resolved_at,
                    ipv4,
                    agent_version)
                VALUES (
                    $machineName,
                    $assetTag,
                    $displayName,
                    $department,
                    $floor,
                    $incidentType,
                    $severity,
                    $description,
                    $openedAt,
                    $openedAt,
                    NULL,
                    $ipv4,
                    $agentVersion);
                """;
            AddDeviceParameters(command, device);
            command.Parameters.AddWithValue("$incidentType", DeviceIncidentTypes.Offline);
            command.Parameters.AddWithValue("$severity", DeviceIncidentSeverities.Critical);
            command.Parameters.AddWithValue(
                "$description",
                "O computador parou de enviar heartbeats ao servidor.");
            command.Parameters.AddWithValue("$openedAt", FormatDate(openedAt));
            var opened = command.ExecuteNonQuery() == 1;
            if (opened)
            {
                _activeOfflineMachines.Add(device.MachineName);
            }

            return opened;
        }
    }

    public bool ResolveOffline(
        IncidentDeviceSnapshot device,
        DateTimeOffset resolvedAt)
    {
        lock (_lock)
        {
            if (!_activeOfflineMachines.Contains(device.MachineName))
            {
                return false;
            }

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE device_incidents
                SET
                    asset_tag = $assetTag,
                    display_name = $displayName,
                    department = $department,
                    floor = $floor,
                    resolved_at = $resolvedAt,
                    last_updated_at = $resolvedAt,
                    ipv4 = $ipv4,
                    agent_version = $agentVersion
                WHERE machine_name = $machineName
                  AND incident_type = $incidentType
                  AND resolved_at IS NULL;
                """;
            AddDeviceParameters(command, device);
            command.Parameters.AddWithValue("$incidentType", DeviceIncidentTypes.Offline);
            command.Parameters.AddWithValue("$resolvedAt", FormatDate(resolvedAt));
            var resolved = command.ExecuteNonQuery() > 0;
            _activeOfflineMachines.Remove(device.MachineName);
            return resolved;
        }
    }

    public void UpdateActiveMetadata(IncidentDeviceSnapshot device)
    {
        lock (_lock)
        {
            if (!_activeOfflineMachines.Contains(device.MachineName))
            {
                return;
            }

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE device_incidents
                SET
                    asset_tag = $assetTag,
                    display_name = $displayName,
                    department = $department,
                    floor = $floor
                WHERE machine_name = $machineName
                  AND resolved_at IS NULL;
                """;
            AddDeviceParameters(command, device);
            command.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<DeviceIncident> GetRecent(
        int requestedLimit,
        bool includeResolved)
    {
        var limit = Math.Clamp(requestedLimit, 1, 500);

        lock (_lock)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT
                    id,
                    machine_name,
                    asset_tag,
                    display_name,
                    department,
                    floor,
                    incident_type,
                    severity,
                    description,
                    opened_at,
                    last_updated_at,
                    resolved_at,
                    ipv4,
                    agent_version
                FROM device_incidents
                {(includeResolved ? string.Empty : "WHERE resolved_at IS NULL")}
                ORDER BY
                    CASE WHEN resolved_at IS NULL THEN 0 ELSE 1 END,
                    opened_at DESC
                LIMIT $limit;
                """;
            command.Parameters.AddWithValue("$limit", limit);

            using var reader = command.ExecuteReader();
            var incidents = new List<DeviceIncident>();
            while (reader.Read())
            {
                incidents.Add(new DeviceIncident(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetString(6),
                    reader.GetString(7),
                    reader.GetString(8),
                    ParseDate(reader.GetString(9)),
                    ParseDate(reader.GetString(10)),
                    reader.IsDBNull(11) ? null : ParseDate(reader.GetString(11)),
                    reader.GetString(12),
                    reader.GetString(13)));
            }

            return incidents;
        }
    }

    private void Initialize()
    {
        lock (_lock)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA busy_timeout = 5000;

                CREATE TABLE IF NOT EXISTS device_incidents (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    machine_name TEXT NOT NULL,
                    asset_tag TEXT NOT NULL,
                    display_name TEXT NOT NULL,
                    department TEXT NOT NULL,
                    floor TEXT NOT NULL,
                    incident_type TEXT NOT NULL,
                    severity TEXT NOT NULL,
                    description TEXT NOT NULL,
                    opened_at TEXT NOT NULL,
                    last_updated_at TEXT NOT NULL,
                    resolved_at TEXT NULL,
                    ipv4 TEXT NOT NULL,
                    agent_version TEXT NOT NULL
                );

                CREATE UNIQUE INDEX IF NOT EXISTS ux_device_incidents_active
                    ON device_incidents(machine_name, incident_type)
                    WHERE resolved_at IS NULL;
                CREATE INDEX IF NOT EXISTS ix_device_incidents_opened_at
                    ON device_incidents(opened_at DESC);
                """;
            command.ExecuteNonQuery();
        }
    }

    private void LoadActiveOfflineMachines()
    {
        lock (_lock)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT machine_name
                FROM device_incidents
                WHERE incident_type = $incidentType
                  AND resolved_at IS NULL;
                """;
            command.Parameters.AddWithValue("$incidentType", DeviceIncidentTypes.Offline);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                _activeOfflineMachines.Add(reader.GetString(0));
            }
        }
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static void AddDeviceParameters(
        SqliteCommand command,
        IncidentDeviceSnapshot device)
    {
        command.Parameters.AddWithValue("$machineName", device.MachineName);
        command.Parameters.AddWithValue("$assetTag", device.AssetTag);
        command.Parameters.AddWithValue("$displayName", device.DisplayName);
        command.Parameters.AddWithValue("$department", device.Department);
        command.Parameters.AddWithValue("$floor", device.Floor);
        command.Parameters.AddWithValue("$ipv4", device.Ipv4);
        command.Parameters.AddWithValue("$agentVersion", device.AgentVersion);
    }

    private static string FormatDate(DateTimeOffset value) =>
        value.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.Parse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
}

internal sealed record IncidentDeviceSnapshot(
    string MachineName,
    string AssetTag,
    string DisplayName,
    string Department,
    string Floor,
    string Ipv4,
    string AgentVersion);

internal sealed record DeviceIncident(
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

internal static class DeviceIncidentTypes
{
    public const string Offline = "offline";
}

internal static class DeviceIncidentSeverities
{
    public const string Critical = "critical";
}
