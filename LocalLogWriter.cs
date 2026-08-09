using System.Text;

namespace Sentinela.Agent;

internal sealed class LocalLogWriter
{
    private const int RetentionDays = 30;
    private readonly object _fileLock = new();
    private readonly string[] _logDirectories =
    [
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Sentinela Master Health",
            "Logs"),
        Path.Combine(AppContext.BaseDirectory, "logs")
    ];
    private bool _maintenanceCompleted;

    public void WriteLine(string text)
    {
        lock (_fileLock)
        {
            if (!_maintenanceCompleted)
            {
                foreach (var directory in _logDirectories.Distinct())
                {
                    TryDeleteExpiredLogs(directory);
                }

                _maintenanceCompleted = true;
            }

            foreach (var directory in _logDirectories.Distinct())
            {
                if (TryAppendLine(directory, text))
                {
                    return;
                }
            }
        }
    }

    private static bool TryAppendLine(string directory, string text)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(
                directory,
                $"sentinela-agent-{DateTime.Now:yyyy-MM-dd}.log");

            File.AppendAllText(
                path,
                text + Environment.NewLine,
                Encoding.UTF8);

            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void TryDeleteExpiredLogs(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            var expiration = DateTime.Now.AddDays(-RetentionDays);

            foreach (var path in Directory.EnumerateFiles(
                         directory,
                         "sentinela-agent-*.log"))
            {
                if (File.GetLastWriteTime(path) < expiration)
                {
                    File.Delete(path);
                }
            }
        }
        catch (IOException)
        {
            // Falhas de manutenção de log não podem interromper o Agent.
        }
        catch (UnauthorizedAccessException)
        {
            // Usa o diretório alternativo quando o principal não está acessível.
        }
    }
}
