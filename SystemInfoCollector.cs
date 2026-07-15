using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Sentinela.Agent;

internal sealed class SystemInfoCollector
{
    public SystemSnapshot Collect()
    {
        var primaryNetwork = GetPrimaryNetwork();
        var networkAvailable = primaryNetwork is not null;

        return new SystemSnapshot(
            DateTimeOffset.Now,
            Environment.MachineName,
            RuntimeInformation.OSDescription,
            Environment.UserName,
            primaryNetwork?.Address.ToString() ?? "Indisponível",
            networkAvailable,
            GetTotalPhysicalMemory(),
            GetDisks());
    }

    private static PrimaryNetwork? GetPrimaryNetwork()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(networkInterface =>
                networkInterface.OperationalStatus == OperationalStatus.Up &&
                networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                networkInterface.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .Select(networkInterface => new
            {
                Interface = networkInterface,
                Properties = networkInterface.GetIPProperties(),
                Address = networkInterface.GetIPProperties().UnicastAddresses
                    .Select(unicast => unicast.Address)
                    .FirstOrDefault(address =>
                        address.AddressFamily == AddressFamily.InterNetwork &&
                        !System.Net.IPAddress.IsLoopback(address))
            })
            .Where(item =>
                item.Address is not null &&
                item.Properties.GatewayAddresses.Any(gateway =>
                gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                !gateway.Address.Equals(System.Net.IPAddress.Any)))
            .OrderByDescending(item => item.Interface.NetworkInterfaceType is
                NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
            .Select(item => new PrimaryNetwork(item.Address!))
            .FirstOrDefault();
    }

    private static IReadOnlyList<DiskSnapshot> GetDisks()
    {
        var disks = new List<DiskSnapshot>();

        foreach (var drive in DriveInfo.GetDrives().Where(drive => drive.IsReady))
        {
            try
            {
                disks.Add(new DiskSnapshot(
                    drive.Name,
                    string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Sem rótulo" : drive.VolumeLabel,
                    drive.TotalSize,
                    drive.AvailableFreeSpace));
            }
            catch (IOException)
            {
                // A unidade pode ficar indisponível entre a descoberta e a leitura.
            }
            catch (UnauthorizedAccessException)
            {
                // Ignora unidades às quais o usuário atual não possui acesso.
            }
        }

        return disks;
    }

    private static ulong GetTotalPhysicalMemory()
    {
        var status = new MemoryStatusEx();

        if (!GlobalMemoryStatusEx(status))
        {
            throw new InvalidOperationException(
                "Não foi possível consultar a memória física do Windows.");
        }

        return status.TotalPhysical;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private sealed class MemoryStatusEx
    {
        public MemoryStatusEx()
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        }

        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    private sealed record PrimaryNetwork(System.Net.IPAddress Address);
}
