using System.Text.Json;

namespace Sentinela.Technician;

internal sealed record TechnicianSettings(
    Uri ServerUrl,
    TimeSpan PollInterval)
{
    private const string DefaultServerUrl = "http://127.0.0.1:5080";

    public static TechnicianSettings Load()
    {
        var configuredUrl = Environment.GetEnvironmentVariable(
            "SENTINELA_SERVER_URL");
        var pollIntervalSeconds = 2;
        var settingsPath = Path.Combine(
            AppContext.BaseDirectory,
            "sentinela-technician-settings.json");

        if (File.Exists(settingsPath))
        {
            try
            {
                using var document = JsonDocument.Parse(
                    File.ReadAllText(settingsPath));
                var root = document.RootElement;

                if (string.IsNullOrWhiteSpace(configuredUrl) &&
                    root.TryGetProperty("ServerUrl", out var serverUrlProperty))
                {
                    configuredUrl = serverUrlProperty.GetString();
                }

                if (root.TryGetProperty(
                    "PollIntervalSeconds",
                    out var pollInterval) &&
                    pollInterval.TryGetInt32(out var parsedInterval))
                {
                    pollIntervalSeconds = parsedInterval;
                }
            }
            catch (JsonException)
            {
                // A indisponibilidade será exibida pela interface de alertas.
            }
        }

        var serverUrl = CreateServerUri(configuredUrl ?? DefaultServerUrl);
        return new TechnicianSettings(
            serverUrl,
            TimeSpan.FromSeconds(Math.Clamp(pollIntervalSeconds, 2, 60)));
    }

    private static Uri CreateServerUri(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            uri = new Uri(DefaultServerUrl);
        }

        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }
}
