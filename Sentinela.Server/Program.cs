using Sentinela.Server;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5080");
builder.Services.AddSingleton<DeviceRegistry>();
builder.Services.AddHostedService<OfflineDeviceMonitor>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Sentinela.Server",
    status = "Online"
}));

app.MapPost("/heartbeats", (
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

app.MapGet("/devices", (DeviceRegistry registry) =>
    Results.Ok(registry.GetAll()));

Console.WriteLine("============================================================");
Console.WriteLine(" SENTINELA SERVER");
Console.WriteLine("============================================================");
Console.WriteLine("Servidor escutando em http://0.0.0.0:5080");
Console.WriteLine("Aguardando heartbeats dos Agents...");
Console.WriteLine();

await app.RunAsync();
