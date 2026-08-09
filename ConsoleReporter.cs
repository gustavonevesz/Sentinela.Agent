namespace Sentinela.Agent;

internal sealed class ConsoleReporter
{
    private readonly object _consoleLock = new();

    public void ShowSnapshot(SystemSnapshot snapshot)
    {
        lock (_consoleLock)
        {
            Console.WriteLine("============================================================");
            Console.WriteLine(" SENTINELA MASTER HEALTH AGENT - INFORMAÇÕES DO COMPUTADOR");
            Console.WriteLine("============================================================");
            Console.WriteLine($"Coletado em      : {snapshot.CollectedAt:dd/MM/yyyy HH:mm:ss zzz}");
            Console.WriteLine($"Nome da máquina  : {snapshot.MachineName}");
            Console.WriteLine($"Windows          : {snapshot.WindowsVersion}");
            Console.WriteLine($"Usuário atual    : {snapshot.CurrentUser}");
            Console.WriteLine($"IPv4 principal   : {snapshot.PrimaryIpv4}");
            Console.WriteLine($"Estado da rede   : {FormatNetworkState(snapshot.IsNetworkAvailable)}");
            Console.WriteLine($"Memória RAM      : {FormatBytes(snapshot.TotalMemoryBytes)}");
            Console.WriteLine();
            Console.WriteLine("Discos:");

            if (snapshot.Disks.Count == 0)
            {
                Console.WriteLine("  Nenhum disco disponível.");
            }

            foreach (var disk in snapshot.Disks)
            {
                Console.WriteLine($"  {disk.Name} ({disk.VolumeLabel})");
                Console.WriteLine($"    Total: {FormatBytes((ulong)disk.TotalBytes),10} | Livre: {FormatBytes((ulong)disk.FreeBytes),10}");
            }

            Console.WriteLine("============================================================");
            Console.WriteLine("Pressione Ctrl+C para encerrar.");
            Console.WriteLine();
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
        lock (_consoleLock)
        {
            Console.WriteLine(text);
        }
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
