using Sentinela.Server;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Hosting.WindowsServices;

var isWindowsService = OperatingSystem.IsWindows() &&
    WindowsServiceHelpers.IsWindowsService();
var builder = isWindowsService
    ? WebApplication.CreateBuilder(new WebApplicationOptions
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    })
    : WebApplication.CreateBuilder(args);
var persistentSettingsPath = Path.Combine(
    AppContext.BaseDirectory,
    "sentinela-server-settings.json");

builder.Configuration
    .AddJsonFile(persistentSettingsPath, optional: true, reloadOnChange: false)
    .AddEnvironmentVariables();

var listenUrl = builder.Configuration["SENTINELA_LISTEN_URL"]
    ?? "http://0.0.0.0:5080";

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "HH:mm:ss ";
});

builder.WebHost.UseUrls(listenUrl);
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "SentinelaMasterHealthServer";
});
builder.Services.AddSingleton<DeviceMetadataStore>();
builder.Services.AddSingleton<DeviceEventStore>();
builder.Services.AddSingleton<DeviceIncidentStore>();
builder.Services.AddSingleton<DeviceRegistry>();
builder.Services.AddSingleton<DownloadAccessService>();
builder.Services.AddSingleton<AgentPackageService>();
builder.Services.AddHostedService<OfflineDeviceMonitor>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("agent-download", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("agent-update", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapPost("/api/heartbeats", (
    HeartbeatRequest heartbeat,
    DeviceRegistry registry) =>
{
    if (string.IsNullOrWhiteSpace(heartbeat.MachineName))
    {
        return Results.BadRequest(new { error = "MachineName é obrigatório." });
    }

    registry.Receive(heartbeat, DateTimeOffset.Now);
    return Results.NoContent();
});

app.MapPost("/api/inventory", (
    InventoryRequest inventory,
    DeviceRegistry registry) =>
{
    if (string.IsNullOrWhiteSpace(inventory.MachineName))
    {
        return Results.BadRequest(new { error = "MachineName é obrigatório." });
    }

    registry.ReceiveInventory(inventory, DateTimeOffset.Now);
    return Results.NoContent();
});

app.MapGet("/api/devices", (DeviceRegistry registry) =>
    Results.Ok(registry.GetAll()));

app.MapGet("/api/events", (int? limit, DeviceEventStore eventStore) =>
    Results.Ok(eventStore.GetRecent(limit ?? 50)));

app.MapGet("/api/incidents", (
    int? limit,
    bool? includeResolved,
    DeviceIncidentStore incidentStore) =>
    Results.Ok(incidentStore.GetRecent(
        limit ?? 50,
        includeResolved ?? false)));

app.MapPut("/api/devices/{machineName}/metadata", (
    string machineName,
    DeviceMetadataUpdateRequest request,
    DeviceRegistry registry) =>
{
    var result = registry.UpdateMetadata(machineName, request);
    return result.Status switch
    {
        MetadataUpdateStatus.Success => Results.Ok(result.Metadata),
        MetadataUpdateStatus.Invalid => Results.BadRequest(new { error = result.Error }),
        MetadataUpdateStatus.DuplicateAssetTag => Results.Conflict(new { error = result.Error }),
        MetadataUpdateStatus.DeviceNotFound => Results.NotFound(new { error = result.Error }),
        _ => Results.Problem("Nao foi possivel atualizar o cadastro do computador.")
    };
});

app.MapGet("/api/agent-release", (AgentPackageService package) =>
    Results.Ok(new
    {
        IsAvailable = package.IsAvailable && package.UpdatesEnabled,
        Version = package.AvailableVersion,
        DownloadUrl = package.IsAvailable && package.UpdatesEnabled
            ? "/downloads/agent-update"
            : null,
        package.Sha256,
        package.SizeBytes,
        package.RolloutDelayMaxSeconds
    }));

app.MapGet("/downloads/agent-update", (
    HttpRequest request,
    AgentPackageService package) =>
{
    if (!package.IsAvailable || !package.UpdatesEnabled)
    {
        return Results.Problem(
            package.IsAvailable
                ? "As atualizações automáticas estão pausadas."
                : "O Agent ainda não foi publicado no servidor.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    Console.WriteLine(
        $"[{DateTimeOffset.Now:HH:mm:ss}] ATUALIZAÇÃO DO AGENT | " +
        $"Origem: {request.HttpContext.Connection.RemoteIpAddress} | " +
        $"Versão: {package.AvailableVersion}");

    return Results.File(
        package.ExecutablePath,
        "application/octet-stream",
        "Sentinela.Agent.exe",
        enableRangeProcessing: true);
})
.RequireRateLimiting("agent-update");

app.MapPost("/downloads/agent", async (
    HttpRequest request,
    DownloadAccessService access,
    AgentPackageService package,
    CancellationToken cancellationToken) =>
{
    var form = await request.ReadFormAsync(cancellationToken);
    var accessCode = form["accessCode"].ToString();

    if (!access.IsValid(accessCode))
    {
        return Results.Content(
            "Código de acesso inválido.",
            "text/plain; charset=utf-8",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!package.IsAvailable)
    {
        return Results.Problem(
            "O Agent ainda não foi publicado no servidor.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    Console.WriteLine(
        $"[{DateTimeOffset.Now:HH:mm:ss}] DOWNLOAD DO AGENT | " +
        $"Origem: {request.HttpContext.Connection.RemoteIpAddress}");

    return Results.File(
        package.PackagePath,
        "application/zip",
        "Sentinela.Agent.zip",
        enableRangeProcessing: true);
})
.RequireRateLimiting("agent-download");

Console.WriteLine("============================================================");
Console.WriteLine(" SENTINELA MASTER HEALTH SERVER");
Console.WriteLine("============================================================");
Console.WriteLine($"Servidor escutando em {listenUrl}");
Console.WriteLine("Aguardando heartbeats dos Agents...");
Console.WriteLine();
Console.WriteLine("DOWNLOAD TEMPORÁRIO DO AGENT");
Console.WriteLine("Página: http://localhost:5080/download.html");
Console.WriteLine($"Código: {app.Services.GetRequiredService<DownloadAccessService>().AccessCode}");
Console.WriteLine($"Agent configurado para: {app.Services.GetRequiredService<AgentPackageService>().ServerUrl}");
Console.WriteLine($"Versão disponível: {app.Services.GetRequiredService<AgentPackageService>().AvailableVersion ?? "indisponível"}");
Console.WriteLine($"Atualizações automáticas: {(app.Services.GetRequiredService<AgentPackageService>().UpdatesEnabled ? "ativas" : "pausadas")}");
Console.WriteLine();

await app.RunAsync();
