using System.IO.Compression;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Sentinela.Server;

internal sealed class AgentPackageService
{
    private static readonly string[] PackageContentFiles =
    [
        "Install-SentinelaAgent.ps1",
        "Uninstall-SentinelaAgent.ps1",
        "Update-SentinelaAgent.ps1",
        "LEIA-ME.txt"
    ];

    public AgentPackageService(
        IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        ServerUrl = ResolveServerUrl(configuration);
        UpdatesEnabled = ResolveUpdatesEnabled(configuration);

        var downloadsDirectory = Path.Combine(
            environment.ContentRootPath,
            "downloads");
        var executablePath = Path.Combine(
            downloadsDirectory,
            "Sentinela.Agent.exe");
        ExecutablePath = executablePath;
        var packageContentDirectory = Path.Combine(
            environment.ContentRootPath,
            "package-content");

        PackagePath = Path.Combine(
            downloadsDirectory,
            "Sentinela.Agent.package.zip");

        if (!File.Exists(executablePath))
        {
            return;
        }

        AvailableVersion = FileVersionInfo
            .GetVersionInfo(executablePath)
            .ProductVersion?
            .Split('+', 2)[0];
        SizeBytes = new FileInfo(executablePath).Length;
        using (var executableStream = File.OpenRead(executablePath))
        {
            Sha256 = Convert.ToHexString(
                SHA256.HashData(executableStream));
        }

        RolloutDelayMaxSeconds = ResolveRolloutDelay(configuration);

        Directory.CreateDirectory(downloadsDirectory);
        CreatePackage(
            executablePath,
            PackagePath,
            ServerUrl,
            packageContentDirectory);
        IsAvailable = true;
    }

    public bool IsAvailable { get; }
    public bool UpdatesEnabled { get; }
    public string? AvailableVersion { get; }
    public string? Sha256 { get; }
    public long SizeBytes { get; }
    public int RolloutDelayMaxSeconds { get; }
    public string ExecutablePath { get; }
    public string PackagePath { get; }
    public Uri ServerUrl { get; }

    private static void CreatePackage(
        string executablePath,
        string packagePath,
        Uri serverUrl,
        string packageContentDirectory)
    {
        var temporaryPath = $"{packagePath}.tmp";
        File.Delete(temporaryPath);

        try
        {
            using (var archive = ZipFile.Open(temporaryPath, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(
                    executablePath,
                    "Sentinela.Agent.exe",
                    CompressionLevel.NoCompression);

                var settingsEntry = archive.CreateEntry("sentinela-server.txt");
                using (var writer = new StreamWriter(settingsEntry.Open()))
                {
                    writer.Write(serverUrl.ToString().TrimEnd('/'));
                }

                foreach (var fileName in PackageContentFiles)
                {
                    var sourcePath = Path.Combine(
                        packageContentDirectory,
                        fileName);

                    if (!File.Exists(sourcePath))
                    {
                        throw new InvalidOperationException(
                            $"Arquivo obrigatório do pacote não encontrado: {fileName}");
                    }

                    archive.CreateEntryFromFile(
                        sourcePath,
                        fileName,
                        CompressionLevel.Optimal);
                }
            }

            File.Move(temporaryPath, packagePath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static Uri ResolveServerUrl(IConfiguration configuration)
    {
        var configuredUrl = configuration["SENTINELA_PUBLIC_URL"];
        if (!string.IsNullOrWhiteSpace(configuredUrl))
        {
            return ParseServerUrl(configuredUrl);
        }

        var address = NetworkInterface.GetAllNetworkInterfaces()
            .Where(networkInterface =>
                networkInterface.OperationalStatus == OperationalStatus.Up &&
                networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                networkInterface.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .Select(networkInterface => networkInterface.GetIPProperties())
            .Where(properties => properties.GatewayAddresses.Any(gateway =>
                gateway.Address.AddressFamily == AddressFamily.InterNetwork))
            .SelectMany(properties => properties.UnicastAddresses)
            .Select(unicast => unicast.Address)
            .FirstOrDefault(candidate =>
                candidate.AddressFamily == AddressFamily.InterNetwork &&
                !System.Net.IPAddress.IsLoopback(candidate));

        return new Uri($"http://{address ?? System.Net.IPAddress.Loopback}:5080");
    }

    private static Uri ParseServerUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) ||
            url.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                "SENTINELA_PUBLIC_URL deve ser um endereço HTTP ou HTTPS válido.");
        }

        return url;
    }

    private static int ResolveRolloutDelay(IConfiguration configuration)
    {
        const int defaultDelaySeconds = 3600;
        var configuredValue = configuration["SENTINELA_UPDATE_ROLLOUT_SECONDS"];

        return int.TryParse(configuredValue, out var seconds)
            ? Math.Clamp(seconds, 0, 86400)
            : defaultDelaySeconds;
    }

    private static bool ResolveUpdatesEnabled(IConfiguration configuration)
    {
        var configuredValue = configuration["SENTINELA_AGENT_UPDATES_ENABLED"];
        return !bool.TryParse(configuredValue, out var enabled) || enabled;
    }
}
