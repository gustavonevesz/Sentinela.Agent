namespace Sentinela.Technician;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var singleInstance = new Mutex(
            initiallyOwned: true,
            name: @"Local\SentinelaMasterHealthTechnician",
            createdNew: out var isFirstInstance);

        if (!isFirstInstance)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TechnicianApplicationContext(
            TechnicianSettings.Load()));
    }
}
