namespace Sentinela.Agent;

internal sealed class ConsoleReporter(LocalLogWriter logWriter)
{
    private readonly object _outputLock = new();

    public void ShowSnapshot(SystemSnapshot snapshot)
    {
        lock (_outputLock)
        {
            WriteLineUnsafe("============================================================");
            WriteLineUnsafe(" SENTINELA MASTER HEALTH AGENT - INFORMAÇÕES DO COMPUTADOR");
            WriteLineUnsafe("============================================================");
            WriteLineUnsafe($"Coletado em      : {snapshot.CollectedAt:dd/MM/yyyy HH:mm:ss zzz}");
            WriteLineUnsafe($"Nome da máquina  : {snapshot.MachineName}");
            WriteLineUnsafe($"Windows          : {snapshot.WindowsVersion}");
            WriteLineUnsafe($"Usuário atual    : {snapshot.CurrentUser}");
            WriteLineUnsafe($"IPv4 principal   : {snapshot.PrimaryIpv4}");
            WriteLineUnsafe($"Estado da rede   : {FormatNetworkState(snapshot.IsNetworkAvailable)}");
            WriteLineUnsafe($"Memória RAM      : {FormatBytes(snapshot.TotalMemoryBytes)}");
            WriteLineUnsafe(string.Empty);
            WriteLineUnsafe("Discos:");

            if (snapshot.Disks.Count == 0)
            {
                WriteLineUnsafe("  Nenhum disco disponível.");
            }

            foreach (var disk in snapshot.Disks)
            {
                WriteLineUnsafe($"  {disk.Name} ({disk.VolumeLabel})");
                WriteLineUnsafe($"    Total: {FormatBytes((ulong)disk.TotalBytes),10} | Livre: {FormatBytes((ulong)disk.FreeBytes),10}");
            }

            WriteLineUnsafe("============================================================");
            WriteLineUnsafe(Environment.UserInteractive
                ? "Pressione Ctrl+C para encerrar."
                : "Executando como Serviço do Windows.");
            WriteLineUnsafe(string.Empty);
        }
    }

    public void ShowHeartbeat(SystemSnapshot snapshot)
    {
        WriteLine(
            $"[{snapshot.CollectedAt:HH:mm:ss}] Heartbeat | " +
            $"Máquina: {snapshot.MachineName} | " +
            $"Rede: {FormatNetworkState(snapshot.IsNetworkAvailable)} | " +
            $"IPv4: {snapshot.PrimaryIpv4}");
    }

    public void ShowNetworkChange(bool isAvailable)
    {
        var description = isAvailable
            ? "CONEXÃO DE REDE RESTABELECIDA"
            : "CONEXÃO DE REDE PERDIDA";

        WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] ATENÇÃO: {description}.");
    }

    public void ShowHeartbeatDelivery(DeliveryResult delivery)
    {
        var message = delivery.WasDelivered
            ? "Heartbeat entregue ao servidor."
            : $"Servidor indisponível; nova tentativa no próximo heartbeat. ({delivery.Description})";

        WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] {message}");
    }

    public void ShowInventoryDelivery(DeliveryResult delivery)
    {
        var message = delivery.WasDelivered
            ? "Inventário entregue ao servidor."
            : $"Inventário pendente; nova tentativa em breve. ({delivery.Description})";

        WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] {message}");
    }

    public void ShowShutdown() =>
        WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] Sentinela Master Health Agent encerrado corretamente.");

    private void WriteLine(string text)
    {
        lock (_outputLock)
        {
            WriteLineUnsafe(text);
        }
    }

    private void WriteLineUnsafe(string text)
    {
        if (Environment.UserInteractive)
        {
            Console.WriteLine(text);
        }

        logWriter.WriteLine(text);
    }

    private static string FormatNetworkState(bool isAvailable) =>
        isAvailable ? "Conectada" : "Desconectada";

    private static string FormatBytes(ulong bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return $"{value:N2} {units[unitIndex]}";
    }
}
