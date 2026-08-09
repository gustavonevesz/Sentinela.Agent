using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;

namespace Sentinela.Agent;

internal sealed class AgentUpdateClient : IDisposable
{
    private readonly HttpClient _httpClient;

    public AgentUpdateClient(Uri serverUrl)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = serverUrl,
            Timeout = TimeSpan.FromMinutes(15)
        };
    }

    public async Task<AgentRelease?> GetReleaseAsync(
        CancellationToken cancellationToken)
    {
        return await _httpClient.GetFromJsonAsync<AgentRelease>(
            "/api/agent-release",
            cancellationToken);
    }

    public bool IsNewerThanCurrent(AgentRelease release)
    {
        if (!release.IsAvailable ||
            !TryParseVersion(release.Version, out var availableVersion))
        {
            return false;
        }

        var currentVersion = Assembly
            .GetExecutingAssembly()
            .GetName()
            .Version ?? new Version(0, 0, 0, 0);

        return availableVersion > currentVersion;
    }

    public async Task<string> DownloadAndValidateAsync(
        AgentRelease release,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(release.Version) ||
            string.IsNullOrWhiteSpace(release.DownloadUrl) ||
            string.IsNullOrWhiteSpace(release.Sha256))
        {
            throw new InvalidOperationException(
                "O manifesto de atualização está incompleto.");
        }

        var versionDirectoryName = string.Concat(release.Version.Select(character =>
            char.IsLetterOrDigit(character) || character is '.' or '-' or '_'
                ? character
                : '_'));
        var updateDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Sentinela Master Health",
            "Updates",
            versionDirectoryName);
        var temporaryPath = Path.Combine(
            updateDirectory,
            "Sentinela.Agent.exe.download");
        var readyPath = Path.Combine(
            updateDirectory,
            "Sentinela.Agent.exe.ready");

        Directory.CreateDirectory(updateDirectory);
        File.Delete(temporaryPath);

        using var response = await _httpClient.GetAsync(
            release.DownloadUrl,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        await using (var source = await response.Content.ReadAsStreamAsync(
                         cancellationToken))
        await using (var destination = new FileStream(
                         temporaryPath,
                         FileMode.CreateNew,
                         FileAccess.Write,
                         FileShare.None,
                         81920,
                         FileOptions.Asynchronous))
        {
            await source.CopyToAsync(destination, cancellationToken);
        }

        var fileInfo = new FileInfo(temporaryPath);
        if (release.SizeBytes > 0 && fileInfo.Length != release.SizeBytes)
        {
            File.Delete(temporaryPath);
            throw new InvalidOperationException(
                $"Tamanho da atualização inválido: {fileInfo.Length} bytes.");
        }

        string actualHash;
        await using (var hashStream = File.OpenRead(temporaryPath))
        {
            actualHash = Convert.ToHexString(
                await SHA256.HashDataAsync(hashStream, cancellationToken));
        }

        if (!actualHash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(temporaryPath);
            throw new InvalidOperationException(
                "O hash SHA-256 da atualização é inválido.");
        }

        File.Move(temporaryPath, readyPath, overwrite: true);
        return readyPath;
    }

    public void Dispose() => _httpClient.Dispose();

    private static bool TryParseVersion(
        string? value,
        out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var cleanValue = value.Split(['+', '-'], 2)[0];
        if (!Version.TryParse(cleanValue, out var parsed))
        {
            return false;
        }

        version = new Version(
            Math.Max(parsed.Major, 0),
            Math.Max(parsed.Minor, 0),
            Math.Max(parsed.Build, 0),
            Math.Max(parsed.Revision, 0));
        return true;
    }
}

internal sealed record AgentRelease(
    bool IsAvailable,
    string? Version,
    string? DownloadUrl,
    string? Sha256,
    long SizeBytes,
    int RolloutDelayMaxSeconds);
