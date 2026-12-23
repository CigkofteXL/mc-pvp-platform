using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Options;

namespace RevoltDiscordBot.Services;

public sealed class StatusPresenceService : BackgroundService
{
    private readonly DiscordSocketClient _client;
    private readonly RevoltApiClient _api;
    private readonly PresenceOptions _options;
    private readonly ILogger<StatusPresenceService> _logger;

    private string? _lastStatusText;
    private UserStatus? _lastUserStatus;

    public StatusPresenceService(
        DiscordSocketClient client,
        RevoltApiClient api,
        IOptions<PresenceOptions> options,
        ILogger<StatusPresenceService> logger)
    {
        _client = client;
        _api = api;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = Math.Clamp(_options.RefreshIntervalSeconds, 30, 120);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        // Bot baglanana kadar kisa bekleme
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_client.ConnectionState == ConnectionState.Connected)
                {
                    await UpdatePresenceAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Bot presence guncellenirken hata olustu.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task UpdatePresenceAsync(CancellationToken ct)
    {
        var status = await _api.GetServerStatusAsync(ct);

        string activityText;
        UserStatus userStatus;

        if (status == null)
        {
            activityText = _options.ServerIp;
            userStatus = UserStatus.Idle;
        }
        else if (!status.Online)
        {
            activityText = $"Sunucu çevrimdışı • {_options.ServerIp}";
            userStatus = UserStatus.Idle;
        }
        else
        {
            var duelOnline = status.Duel is { Online: true } ? status.Duel.OnlinePlayers : 0;
            var uhcOnline = status.Uhc is { Online: true } ? status.Uhc.OnlinePlayers : 0;
            var total = status.TotalOnline;

            activityText = $"{total} oyuncu • Duel: {duelOnline} | UHC: {uhcOnline}";
            userStatus = UserStatus.Online;
        }

        if (_lastUserStatus != userStatus)
        {
            await _client.SetStatusAsync(userStatus);
            _lastUserStatus = userStatus;
        }

        if (!string.Equals(_lastStatusText, activityText, StringComparison.Ordinal))
        {
            await _client.SetActivityAsync(new Game(activityText, ActivityType.Watching));
            _lastStatusText = activityText;
            _logger.LogInformation("Discord durumu guncellendi: {Status}", activityText);
        }
    }
}
