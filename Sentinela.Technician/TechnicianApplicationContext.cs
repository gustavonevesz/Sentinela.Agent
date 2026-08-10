using System.Diagnostics;

namespace Sentinela.Technician;

internal sealed class TechnicianApplicationContext : ApplicationContext
{
    private readonly TechnicianSettings _settings;
    private readonly IncidentClient _incidentClient;
    private readonly AlertWindow _alertWindow;
    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly CancellationTokenSource _shutdown = new();
    private bool _pollInProgress;
    private bool _firstPoll = true;

    public TechnicianApplicationContext(TechnicianSettings settings)
    {
        _settings = settings;
        _incidentClient = new IncidentClient(settings.ServerUrl);
        _alertWindow = new AlertWindow();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir painel", null, (_, _) => OpenDashboard());

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Shield,
            Text = "Sentinela Técnico",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => OpenDashboard();

        _pollTimer = new System.Windows.Forms.Timer
        {
            Interval = 250
        };
        _pollTimer.Tick += async (_, _) => await PollAsync();
        _pollTimer.Start();
    }

    private async Task PollAsync()
    {
        if (_pollInProgress)
        {
            return;
        }

        if (_firstPoll)
        {
            _firstPoll = false;
            _pollTimer.Interval = (int)_settings.PollInterval.TotalMilliseconds;
        }

        _pollInProgress = true;
        try
        {
            var incidents = await _incidentClient.GetActiveAsync(_shutdown.Token);
            _alertWindow.ShowIncidents(incidents);
            _trayIcon.Text = incidents.Count == 0
                ? "Sentinela Técnico - tudo normal"
                : $"Sentinela Técnico - {incidents.Count} alerta(s)";
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
            // Encerramento normal.
        }
        catch (Exception)
        {
            _alertWindow.ShowServerUnavailable(_settings.ServerUrl);
            _trayIcon.Text = "Sentinela Técnico - servidor indisponível";
        }
        finally
        {
            _pollInProgress = false;
        }
    }

    private void OpenDashboard()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = _settings.ServerUrl.AbsoluteUri,
            UseShellExecute = true
        });
    }

    protected override void ExitThreadCore()
    {
        _shutdown.Cancel();
        _pollTimer.Stop();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _alertWindow.CloseForShutdown();
        _alertWindow.Dispose();
        _incidentClient.Dispose();
        _pollTimer.Dispose();
        _shutdown.Dispose();
        base.ExitThreadCore();
    }
}
