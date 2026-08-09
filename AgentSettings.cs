namespace Sentinela.Agent;

internal sealed record AgentSettings(Uri ServerUrl)
{
    private const string ArgumentName = "--server-url";
    private const string EnvironmentVariableName = "SENTINELA_SERVER_URL";
    private const string SettingsFileName = "sentinela-server.txt";

    public static AgentSettings Load(string[] arguments)
    {
        var configuredUrl = ReadFromArguments(arguments)
            ?? Environment.GetEnvironmentVariable(EnvironmentVariableName)
            ?? ReadFromSettingsFile()
            ?? "http://127.0.0.1:5080";

        if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var serverUrl) ||
            serverUrl.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                $"Endereço do servidor inválido: '{configuredUrl}'.");
        }

        return new AgentSettings(serverUrl);
    }

    private static string? ReadFromArguments(string[] arguments)
    {
        for (var index = 0; index < arguments.Length; index++)
        {
            if (arguments[index].StartsWith(
                    $"{ArgumentName}=",
                    StringComparison.OrdinalIgnoreCase))
            {
                return arguments[index][(ArgumentName.Length + 1)..];
            }

            if (arguments[index].Equals(
                    ArgumentName,
                    StringComparison.OrdinalIgnoreCase) &&
                index + 1 < arguments.Length)
            {
                return arguments[index + 1];
            }
        }

        return null;
    }

    private static string? ReadFromSettingsFile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, SettingsFileName);
        return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }
}
