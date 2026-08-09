using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace Sentinela.Agent;

internal sealed class AgentUpdateWorker(
    AgentUpdateClient updateClient,
    LocalLogWriter logWriter,
    IHostApplicationLifetime applicationLifetime) : BackgroundService
{
    private const string ServiceName = "SentinelaMasterHealthAgent";
    private const string UpdaterFileName = "Update-SentinelaAgent.ps1";
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!WindowsServiceHelpers.IsWindowsService())
        {
            WriteLog("Atualização automática inativa no modo terminal.");
            return;
        }

        try
        {
            await Task.Delay(InitialDelay, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var release = await updateClient.GetReleaseAsync(stoppingToken);
                    if (release is not null && updateClient.IsNewerThanCurrent(release))
                    {
                        EnsureUpdaterExists();
                        var rolloutDelay = CalculateRolloutDelay(release);

                        WriteLog(
                            $"Atualização {release.Version} disponível. " +
                            $"Instalação em {rolloutDelay.TotalSeconds:N0} segundos.");

                        await Task.Delay(rolloutDelay, stoppingToken);

                        release = await updateClient.GetReleaseAsync(stoppingToken);
                        if (release is null || !updateClient.IsNewerThanCurrent(release))
                        {
                            continue;
                        }

                        WriteLog($"Baixando atualização {release.Version}.");
                        var updatePath = await updateClient.DownloadAndValidateAsync(
                            release,
                            stoppingToken);

                        StartUpdater(updatePath, release.Version!);
                        WriteLog(
                            $"Atualização {release.Version} validada; " +
                            "reiniciando o Serviço.");
                        applicationLifetime.StopApplication();
                        return;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    WriteLog($"Falha na atualização automática: {exception.Message}");
                }

                await Task.Delay(CheckInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Encerramento normal do Serviço.
        }
    }

    private static TimeSpan CalculateRolloutDelay(AgentRelease release)
    {
        var maximumSeconds = Math.Clamp(
            release.RolloutDelayMaxSeconds,
            0,
            86400);
        if (maximumSeconds == 0)
        {
            return TimeSpan.Zero;
        }

        var identity = $"{Environment.MachineName}|{release.Version}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        var value = BitConverter.ToUInt32(hash, 0);
        return TimeSpan.FromSeconds(value % (maximumSeconds + 1));
    }

    private static void EnsureUpdaterExists()
    {
        var updaterPath = Path.Combine(AppContext.BaseDirectory, UpdaterFileName);
        if (!File.Exists(updaterPath))
        {
            throw new FileNotFoundException(
                "O script do atualizador não está instalado.",
                updaterPath);
        }
    }

    private static void StartUpdater(string updatePath, string version)
    {
        var updaterPath = Path.Combine(AppContext.BaseDirectory, UpdaterFileName);
        var currentExecutable = Environment.ProcessPath
            ?? throw new InvalidOperationException(
                "Não foi possível localizar o executável atual.");
        var powershellPath = Path.Combine(
            Environment.SystemDirectory,
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");

        var startInfo = new ProcessStartInfo
        {
            FileName = powershellPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = AppContext.BaseDirectory
        };

        foreach (var argument in new[]
                 {
                     "-NoProfile",
                     "-NonInteractive",
                     "-ExecutionPolicy",
                     "Bypass",
                     "-File",
                     updaterPath,
                     "-ServiceName",
                     ServiceName,
                     "-CurrentExecutable",
                     currentExecutable,
                     "-NewExecutable",
                     updatePath,
                     "-TargetVersion",
                     version,
                     "-CurrentProcessId",
                     Environment.ProcessId.ToString()
                 })
        {
            startInfo.ArgumentList.Add(argument);
        }

        _ = Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "Não foi possível iniciar o atualizador.");
    }

    private void WriteLog(string message) =>
        logWriter.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] {message}");
}
