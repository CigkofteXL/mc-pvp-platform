using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Options;
using RevoltDiscordBot.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

// Ayar modelleri
builder.Services.Configure<DiscordOptions>(builder.Configuration.GetSection(DiscordOptions.SectionName));
builder.Services.Configure<ApiOptions>(builder.Configuration.GetSection(ApiOptions.SectionName));
builder.Services.Configure<BridgeOptions>(builder.Configuration.GetSection(BridgeOptions.SectionName));
builder.Services.Configure<PresenceOptions>(builder.Configuration.GetSection(PresenceOptions.SectionName));
builder.Services.Configure<ChannelOptions>(builder.Configuration.GetSection(ChannelOptions.SectionName));
builder.Services.Configure<RoleSyncOptions>(builder.Configuration.GetSection(RoleSyncOptions.SectionName));

// Discord.Net istemcisi ve InteractionService
builder.Services.AddSingleton(new DiscordSocketClient(new DiscordSocketConfig
{
    GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMembers,
    AlwaysDownloadUsers = true,
    LogLevel = LogSeverity.Info
}));

builder.Services.AddSingleton(sp =>
{
    var client = sp.GetRequiredService<DiscordSocketClient>();
    return new InteractionService(client.Rest, new InteractionServiceConfig
    {
        DefaultRunMode = RunMode.Async,
        LogLevel = LogSeverity.Info
    });
});

// API HTTP istemcisi
builder.Services.AddHttpClient<RevoltApiClient>((sp, client) =>
{
    var apiOpts = sp.GetRequiredService<IOptions<ApiOptions>>().Value;
    var baseUrl = string.IsNullOrWhiteSpace(apiOpts.BaseUrl)
        ? "http://localhost:5000"
        : apiOpts.BaseUrl.TrimEnd('/');

    client.BaseAddress = new Uri(baseUrl + "/");
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(apiOpts.TimeoutSeconds, 3, 60));
    client.DefaultRequestHeaders.UserAgent.ParseAdd("McPvpDiscordBot/2.0");
});

// Arka plan ve domain servisleri
builder.Services.AddSingleton<RoleSyncService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<RoleSyncService>());
builder.Services.AddHostedService<StatusPresenceService>();
builder.Services.AddHostedService<LiveFeedService>();
builder.Services.AddHostedService<DiscordBotHostedService>();

using var host = builder.Build();
await host.RunAsync();
