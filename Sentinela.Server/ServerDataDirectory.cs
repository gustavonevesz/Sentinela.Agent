namespace Sentinela.Server;

internal static class ServerDataDirectory
{
    public static string Resolve(IConfiguration configuration)
    {
        var configuredPath = configuration["SENTINELA_DATA_DIRECTORY"];
        return string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData),
                "Sentinela Master Health",
                "Server")
            : configuredPath;
    }
}
