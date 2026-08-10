using System.Text.Json;

namespace Sentinela.Server;

internal sealed class DeviceMetadataStore
{
    private const int AssetTagMaximumLength = 40;
    private const int DisplayNameMaximumLength = 100;
    private const int DepartmentMaximumLength = 100;
    private const int FloorMaximumLength = 50;
    private readonly Dictionary<string, DeviceMetadata> _metadata =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    public DeviceMetadataStore(IConfiguration configuration)
    {
        var dataDirectory = configuration["SENTINELA_DATA_DIRECTORY"];
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            dataDirectory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData),
                "Sentinela Master Health",
                "Server");
        }

        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "device-metadata.json");

        foreach (var item in Load())
        {
            if (!string.IsNullOrWhiteSpace(item.MachineName))
            {
                _metadata[item.MachineName] = item;
            }
        }
    }

    public DeviceMetadata Get(string machineName)
    {
        lock (_lock)
        {
            return _metadata.TryGetValue(machineName, out var metadata)
                ? metadata
                : DeviceMetadata.Empty(machineName);
        }
    }

    public MetadataUpdateResult Update(
        string machineName,
        DeviceMetadataUpdateRequest request)
    {
        var assetTag = Normalize(request.AssetTag);
        var displayName = Normalize(request.DisplayName);
        var department = Normalize(request.Department);
        var floor = Normalize(request.Floor);

        var validationError = Validate(
            assetTag,
            displayName,
            department,
            floor);
        if (validationError is not null)
        {
            return MetadataUpdateResult.Invalid(validationError);
        }

        lock (_lock)
        {
            var duplicate = _metadata.Values.Any(item =>
                !item.MachineName.Equals(
                    machineName,
                    StringComparison.OrdinalIgnoreCase) &&
                item.AssetTag.Equals(
                    assetTag,
                    StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                return MetadataUpdateResult.Duplicate(
                    $"O patrimonio '{assetTag}' ja pertence a outro computador.");
            }

            var metadata = new DeviceMetadata(
                machineName,
                assetTag,
                displayName,
                department,
                floor);
            _metadata[machineName] = metadata;
            Persist();

            return MetadataUpdateResult.Success(metadata);
        }
    }

    private IReadOnlyList<DeviceMetadata> Load()
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        var json = File.ReadAllText(_filePath);
        return JsonSerializer.Deserialize<DeviceMetadata[]>(json, _jsonOptions)
            ?? [];
    }

    private void Persist()
    {
        var temporaryPath = $"{_filePath}.tmp";
        var values = _metadata.Values
            .OrderBy(item => item.AssetTag)
            .ThenBy(item => item.MachineName)
            .ToArray();

        try
        {
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(values, _jsonOptions));
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;

    private static string? Validate(
        string assetTag,
        string displayName,
        string department,
        string floor)
    {
        if (string.IsNullOrWhiteSpace(assetTag))
        {
            return "Informe o patrimonio do computador.";
        }

        if (assetTag.Length > AssetTagMaximumLength)
        {
            return $"O patrimonio deve ter no maximo {AssetTagMaximumLength} caracteres.";
        }

        if (displayName.Length > DisplayNameMaximumLength ||
            department.Length > DepartmentMaximumLength ||
            floor.Length > FloorMaximumLength)
        {
            return "Nome, setor ou andar excede o tamanho permitido.";
        }

        return null;
    }
}

internal sealed record DeviceMetadata(
    string MachineName,
    string AssetTag,
    string DisplayName,
    string Department,
    string Floor)
{
    public static DeviceMetadata Empty(string machineName) =>
        new(machineName, string.Empty, string.Empty, string.Empty, string.Empty);
}

internal sealed record DeviceMetadataUpdateRequest(
    string? AssetTag,
    string? DisplayName,
    string? Department,
    string? Floor);

internal enum MetadataUpdateStatus
{
    Success,
    Invalid,
    DuplicateAssetTag,
    DeviceNotFound
}

internal sealed record MetadataUpdateResult(
    MetadataUpdateStatus Status,
    string? Error,
    DeviceMetadata? Metadata)
{
    public static MetadataUpdateResult Success(DeviceMetadata metadata) =>
        new(MetadataUpdateStatus.Success, null, metadata);

    public static MetadataUpdateResult Invalid(string error) =>
        new(MetadataUpdateStatus.Invalid, error, null);

    public static MetadataUpdateResult Duplicate(string error) =>
        new(MetadataUpdateStatus.DuplicateAssetTag, error, null);

    public static MetadataUpdateResult NotFound(string error) =>
        new(MetadataUpdateStatus.DeviceNotFound, error, null);
}
