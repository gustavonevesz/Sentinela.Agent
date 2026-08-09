using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Sentinela.Agent;

var settings = AgentSettings.Load(args);

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "SentinelaMasterHealthAgent";
});

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton<SystemInfoCollector>();
builder.Services.AddSingleton<LocalLogWriter>();
builder.Services.AddSingleton<ConsoleReporter>();
builder.Services.AddSingleton(serviceProvider =>
    new HeartbeatClient(
        serviceProvider.GetRequiredService<AgentSettings>().ServerUrl));
builder.Services.AddSingleton(serviceProvider =>
    new AgentUpdateClient(
        serviceProvider.GetRequiredService<AgentSettings>().ServerUrl));
builder.Services.AddSingleton<AgentRunner>();
builder.Services.AddHostedService<AgentWorker>();
builder.Services.AddHostedService<AgentUpdateWorker>();

using var host = builder.Build();

await host.RunAsync();
