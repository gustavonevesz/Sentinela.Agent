using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Sentinela.Server;

internal sealed class DeviceEventStore
{
    private readonly string _connectionString;
    private readonly object _lock = new();

    public DeviceEventStore(IConfiguration configuration)
    {
        var dataDirectory = ServerDataDirectory.Resolve(configuration);
        Directory.CreateDirectory(dataDirectory);
        var databasePath = Path.Combine(dataDirectory, "sentinela-history.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            DefaultTimeout = 5
        }.ToString();

        Initialize();
    }

    public bool HasAnyForDevice(string machineName)
    {
        lock (_lock)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT EXISTS(
                    SELECT 1
                    FROM device_events
                    WHERE machine_name = $machineName
                    LIMIT 1);
                """;
            command.Parameters.AddWithValue("$machineName", machineName);
            return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
        }
    }

    public void Add(DeviceEventEntry entry)
    {
        lock (_lock)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO device_events (
                    machine_name,
                    asset_tag,
                    display_name,
                    department,
                    floor,
                    event_type,
                    description,
                    occurred_at,
                    ipv4,
                    agent_version)
                VALUES (
                    $machineName,
                    $assetTag,
                    $displayName,
                    $department,
                    $floor,
                    $eventType,
                    $description,
                    $occurredAt,
                    $ipv4,
                    $agentVersion);
                """;
            command.Parameters.AddWithValue("$machineName", entry.MachineName);
            command.Parameters.AddWithValue("$assetTag", entry.AssetTag);
            command.Parameters.AddWithValue("$displayName", entry.DisplayName);
            command.Parameters.AddWithValue("$department", entry.Department);
            command.Parameters.AddWithValue("$floor", entry.Floor);
            command.Parameters.AddWithValue("$eventType", entry.EventType);
            command.Parameters.AddWithValue("$description", entry.Description);
            command.Parameters.AddWithValue(
                "$occurredAt",
                entry.OccurredAt.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$ipv4", entry.Ipv4);
            command.Parameters.AddWithValue("$agentVersion", entry.AgentVersion);
            command.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<DeviceEvent> GetRecent(int requestedLimit)
    {
        var limit = Math.Clamp(requestedLimit, 1, 500);

        lock (_lock)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT
                    id,
                    machine_name,
                    asset_tag,
                    display_name,
                    department,
                    floor,
                    event_type,
                    description,
                    occurred_at,
                    ipv4,
                    agent_version
                FROM device_events
                ORDER BY id DESC
                LIMIT $limit;
                """;
            command.Parameters.AddWithValue("$limit", limit);

            using var reader = command.ExecuteReader();
            var events = new List<DeviceEvent>();
            while (reader.Read())
            {
                events.Add(new DeviceEvent(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetString(6),
                    reader.GetString(7),
                    DateTimeOffset.Parse(
                        reader.GetString(8),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind),
                    reader.GetString(9),
                    reader.GetString(10)));
            }

            return events;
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

                CREATE TABLE IF NOT EXISTS device_events (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    machine_name TEXT NOT NULL,
                    asset_tag TEXT NOT NULL,
                    display_name TEXT NOT NULL,
                    department TEXT NOT NULL,
                    floor TEXT NOT NULL,
                    event_type TEXT NOT NULL,
                    description TEXT NOT NULL,
                    occurred_at TEXT NOT NULL,
                    ipv4 TEXT NOT NULL,
                    agent_version TEXT NOT NULL
                );

                CREATE INDEX IF NOT EXISTS ix_device_events_machine_name
                    ON device_events(machine_name);
                CREATE INDEX IF NOT EXISTS ix_device_events_occurred_at
                    ON device_events(occurred_at DESC);
                """;
            command.ExecuteNonQuery();
        }
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}

internal sealed record DeviceEventEntry(
    string MachineName,
    string AssetTag,
    string DisplayName,
    string Department,
    string Floor,
    string EventType,
    string Description,
    DateTimeOffset OccurredAt,
    string Ipv4,
    string AgentVersion);

internal sealed record DeviceEvent(
    long Id,
    string MachineName,
    string AssetTag,
    string DisplayName,
    string Department,
    string Floor,
    string EventType,
    string Description,
    DateTimeOffset OccurredAt,
    string Ipv4,
    string AgentVersion);

internal static class DeviceEventTypes
{
    public const string Discovered = "discovered";
    public const string Offline = "offline";
    public const string Online = "online";
    public const string MetadataUpdated = "metadata-updated";
}
