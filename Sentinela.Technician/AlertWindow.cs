using System.Drawing.Drawing2D;

namespace Sentinela.Technician;

internal sealed class AlertWindow : Form
{
    private const int MaximumVisibleIncidents = 4;
    private const int WindowWidth = 390;
    private readonly Font _eyebrowFont = new("Segoe UI", 8, FontStyle.Bold);
    private readonly Font _titleFont = new("Segoe UI", 13, FontStyle.Bold);
    private readonly Font _identityFont = new("Segoe UI", 10, FontStyle.Bold);
    private readonly Font _detailFont = new("Segoe UI", 8);
    private readonly Font _statusFont = new("Segoe UI", 7, FontStyle.Bold);
    private IReadOnlyList<AlertDisplayItem> _items = [];
    private bool _allowClose;

    public AlertWindow()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(28, 18, 21);
        DoubleBuffered = true;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "SentinelaTechnicianAlert";
        ShowIcon = false;
        ShowInTaskbar = false;
        Size = new Size(WindowWidth, 150);
        StartPosition = FormStartPosition.Manual;
        Text = "Sentinela Técnico";
        TopMost = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WsExNoActivate = 0x08000000;
            const int WsExToolWindow = 0x00000080;
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExNoActivate | WsExToolWindow;
            return parameters;
        }
    }

    public void ShowIncidents(IReadOnlyList<DeviceIncidentDto> incidents)
    {
        if (incidents.Count == 0)
        {
            Hide();
            _items = [];
            return;
        }

        _items = incidents.Select(incident => new AlertDisplayItem(
            incident.AssetTag.Length > 0
                ? incident.AssetTag
                : incident.DisplayName.Length > 0
                    ? incident.DisplayName
                    : incident.MachineName,
            incident.MachineName,
            new[] { incident.Department, incident.Floor }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .DefaultIfEmpty("Local não informado")
                .Aggregate((left, right) => $"{left} · {right}"),
            $"Sem comunicação desde {incident.OpenedAt:dd/MM/yyyy HH:mm:ss}",
            IsServerUnavailable: false)).ToArray();

        UpdateWindowBounds();
        Invalidate();
        if (!Visible)
        {
            Show();
        }
    }

    public void ShowServerUnavailable(Uri serverUrl)
    {
        _items =
        [
            new AlertDisplayItem(
                "Servidor Sentinela indisponível",
                serverUrl.Authority,
                "A equipe de TI está sem receber novos alertas.",
                "Nova tentativa automática em instantes",
                IsServerUnavailable: true)
        ];
        UpdateWindowBounds();
        Invalidate();
        if (!Visible)
        {
            Show();
        }
    }

    public void CloseForShutdown()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs eventArgs)
    {
        if (!_allowClose)
        {
            eventArgs.Cancel = true;
            return;
        }

        base.OnFormClosing(eventArgs);
    }

    protected override void WndProc(ref Message message)
    {
        const int WmClose = 0x0010;
        if (message.Msg == WmClose && !_allowClose)
        {
            return;
        }

        base.WndProc(ref message);
    }

    protected override void OnPaint(PaintEventArgs eventArgs)
    {
        base.OnPaint(eventArgs);
        var graphics = eventArgs.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(BackColor);

        using var borderPen = new Pen(Color.FromArgb(113, 49, 55));
        graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);

        DrawText(
            graphics,
            "SENTINELA TÉCNICO",
            _eyebrowFont,
            Color.FromArgb(191, 119, 126),
            new Rectangle(18, 14, 230, 18));
        DrawText(
            graphics,
            _items.Any(item => item.IsServerUnavailable)
                ? "Monitoramento interrompido"
                : $"{_items.Count} incidente(s) ativo(s)",
            _titleFont,
            Color.FromArgb(247, 231, 233),
            new Rectangle(18, 32, 350, 28));

        var visibleItems = _items.Take(MaximumVisibleIncidents).ToArray();
        for (var index = 0; index < visibleItems.Length; index++)
        {
            DrawIncident(graphics, visibleItems[index], 66 + (index * 92));
        }

        var remaining = _items.Count - visibleItems.Length;
        if (remaining > 0)
        {
            DrawText(
                graphics,
                $"+{remaining} outros incidentes disponíveis no painel",
                _detailFont,
                Color.FromArgb(212, 145, 150),
                new Rectangle(18, Height - 27, Width - 36, 18),
                TextFormatFlags.HorizontalCenter);
        }
    }

    private void DrawIncident(
        Graphics graphics,
        AlertDisplayItem item,
        int top)
    {
        var accentColor = item.IsServerUnavailable
            ? Color.FromArgb(232, 200, 106)
            : Color.FromArgb(255, 98, 107);
        var card = new Rectangle(14, top, Width - 28, 82);
        using var cardBrush = new SolidBrush(Color.FromArgb(38, 21, 25));
        using var cardBorder = new Pen(Color.FromArgb(91, 41, 47));
        graphics.FillRectangle(cardBrush, card);
        graphics.DrawRectangle(cardBorder, card);
        using var pulseBrush = new SolidBrush(accentColor);
        graphics.FillEllipse(pulseBrush, 27, top + 14, 9, 9);

        DrawText(
            graphics,
            item.IsServerUnavailable ? "SERVIDOR" : "SEM COMUNICAÇÃO",
            _statusFont,
            accentColor,
            new Rectangle(45, top + 10, 155, 16));
        DrawText(
            graphics,
            "AGUARDANDO RETORNO",
            _statusFont,
            accentColor,
            new Rectangle(205, top + 10, 140, 16),
            TextFormatFlags.Right);
        DrawText(
            graphics,
            item.Identity,
            _identityFont,
            Color.FromArgb(241, 231, 233),
            new Rectangle(45, top + 27, 300, 20),
            TextFormatFlags.EndEllipsis);
        DrawText(
            graphics,
            $"{item.MachineName} · {item.Location}",
            _detailFont,
            Color.FromArgb(169, 139, 144),
            new Rectangle(45, top + 47, 300, 16),
            TextFormatFlags.EndEllipsis);
        DrawText(
            graphics,
            item.Status,
            _detailFont,
            Color.FromArgb(212, 145, 150),
            new Rectangle(45, top + 63, 300, 15),
            TextFormatFlags.EndEllipsis);
    }

    private void UpdateWindowBounds()
    {
        var visibleCount = Math.Min(_items.Count, MaximumVisibleIncidents);
        var remainingHeight = _items.Count > visibleCount ? 32 : 10;
        Height = 66 + (visibleCount * 92) + remainingHeight;

        var workingArea = Screen.PrimaryScreen?.WorkingArea
            ?? SystemInformation.WorkingArea;
        Location = new Point(
            workingArea.Right - Width - 16,
            workingArea.Bottom - Height - 16);
    }

    private static void DrawText(
        Graphics graphics,
        string text,
        Font font,
        Color color,
        Rectangle bounds,
        TextFormatFlags flags = TextFormatFlags.Left)
    {
        TextRenderer.DrawText(
            graphics,
            text,
            font,
            bounds,
            color,
            flags | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _eyebrowFont.Dispose();
            _titleFont.Dispose();
            _identityFont.Dispose();
            _detailFont.Dispose();
            _statusFont.Dispose();
        }

        base.Dispose(disposing);
    }
}

internal sealed record AlertDisplayItem(
    string Identity,
    string MachineName,
    string Location,
    string Status,
    bool IsServerUnavailable);
