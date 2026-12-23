using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Models;
using RevoltDiscordBot.Options;

namespace RevoltDiscordBot.Services;

public sealed class LiveFeedService : BackgroundService
{
    private const string StatusBoardTitle = "MC PvP • Canlı Sunucu Durumu";
    private static readonly Color BrandColor = new(0xFF, 0x4E, 0x98);

    private readonly DiscordSocketClient _client;
    private readonly RevoltApiClient _api;
    private readonly ApiOptions _apiOptions;
    private readonly PresenceOptions _presenceOptions;
    private readonly ChannelOptions _channels;
    private readonly ILogger<LiveFeedService> _logger;

    private ulong? _statusBoardMessageId;
    private bool _uhcSeeded;
    private readonly HashSet<string> _seenMatchCodes = new(StringComparer.OrdinalIgnoreCase);
    private bool _ordersSeeded;
    private int _lastOrderId;

    public LiveFeedService(
        DiscordSocketClient client,
        RevoltApiClient api,
        IOptions<ApiOptions> apiOptions,
        IOptions<PresenceOptions> presenceOptions,
        IOptions<ChannelOptions> channels,
        ILogger<LiveFeedService> logger)
    {
        _client = client;
        _api = api;
        _apiOptions = apiOptions.Value;
        _presenceOptions = presenceOptions.Value;
        _channels = channels.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var anyEnabled =
            _channels.StatusBoardChannelId != 0 ||
            _channels.UhcResultsChannelId != 0 ||
            _channels.ShopFeedChannelId != 0;

        if (!anyEnabled)
        {
            _logger.LogInformation("LiveFeedService: Tum kanal ID'leri 0 oldugu icin canli akis servisi beklemede.");
            return;
        }

        var intervalSeconds = Math.Clamp(_channels.FeedPollIntervalSeconds, 30, 300);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_client.ConnectionState == ConnectionState.Connected)
                {
                    if (_channels.StatusBoardChannelId != 0)
                        await UpdateStatusBoardAsync(stoppingToken);

                    if (_channels.UhcResultsChannelId != 0)
                        await PollUhcResultsAsync(stoppingToken);

                    if (_channels.ShopFeedChannelId != 0)
                        await PollShopFeedAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LiveFeedService dongusunde hata olustu.");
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

    private async Task UpdateStatusBoardAsync(CancellationToken ct)
    {
        if (_client.GetChannel(_channels.StatusBoardChannelId) is not IMessageChannel channel)
            return;

        var status = await _api.GetServerStatusAsync(ct);
        if (status == null) return;

        var duel = status.Duel;
        var uhc = status.Uhc;
        var siteUrl = _apiOptions.BaseUrl.TrimEnd('/');
        var serverIp = string.IsNullOrWhiteSpace(_presenceOptions.ServerIp) ? "play.example.com" : _presenceOptions.ServerIp.Trim();

        var duelText = duel is { Online: true }
            ? $"🟢 **Çevrimiçi**\nOyuncu: **{duel.OnlinePlayers}/{duel.MaxPlayers}**\nTPS: `{duel.Tps:0.0}`"
            : "🔴 **Çevrimdışı**\nOyuncu: `0`";

        var uhcText = uhc is { Online: true }
            ? $"🟢 **Çevrimiçi**\nOyuncu: **{uhc.OnlinePlayers}/{uhc.MaxPlayers}**\nTPS: `{uhc.Tps:0.0}`"
            : "🔴 **Çevrimdışı**\nOyuncu: `0`";

        var version = duel?.Version ?? uhc?.Version ?? "1.21.2 - 26.x";
        var overallLabel = status.Online
            ? $"🟢 **Aktif** — Toplam **{status.TotalOnline} / {status.TotalMax}** oyuncu"
            : "🔴 **Sunucular Şu An Çevrimdışı**";

        var embed = new EmbedBuilder()
            .WithColor(status.Online ? Color.Green : Color.Red)
            .WithTitle(StatusBoardTitle)
            .WithUrl(siteUrl)
            .WithDescription($"{overallLabel}\nSunucu IP: **`{serverIp}`**  •  Sürüm: `{version}`")
            .AddField("⚔️ 1v1 Duel", duelText, inline: true)
            .AddField("🔥 Hardcore UHC", uhcText, inline: true)
            .AddField("🌐 Web & Mağaza", $"[Site]({siteUrl}) • [Mağaza]({siteUrl}/shop) • [Sıralama]({siteUrl}/leaderboard)", inline: false)
            .WithFooter($"Ortalama TPS: {status.AverageTps:0.0} • Otomatik güncellenir")
            .WithCurrentTimestamp()
            .Build();

        try
        {
            IUserMessage? existingMsg = null;

            if (_statusBoardMessageId.HasValue)
            {
                existingMsg = await channel.GetMessageAsync(_statusBoardMessageId.Value) as IUserMessage;
            }
            else if (_client.CurrentUser != null)
            {
                var recent = await channel.GetMessagesAsync(10).FlattenAsync();
                existingMsg = recent
                    .OfType<IUserMessage>()
                    .FirstOrDefault(m =>
                        m.Author.Id == _client.CurrentUser.Id &&
                        m.Embeds.Any(e => string.Equals(e.Title, StatusBoardTitle, StringComparison.Ordinal)));

                if (existingMsg != null)
                    _statusBoardMessageId = existingMsg.Id;
            }

            if (existingMsg != null)
            {
                await existingMsg.ModifyAsync(props => props.Embed = embed);
            }
            else
            {
                var sent = await channel.SendMessageAsync(embed: embed);
                _statusBoardMessageId = sent.Id;
                _logger.LogInformation("Canli sunucu panosu olusturuldu (Channel={ChannelId}, Message={MessageId}).", _channels.StatusBoardChannelId, sent.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Canli sunucu panosu guncellenirken hata olustu.");
            _statusBoardMessageId = null;
        }
    }

    private async Task PollUhcResultsAsync(CancellationToken ct)
    {
        if (_client.GetChannel(_channels.UhcResultsChannelId) is not IMessageChannel channel)
            return;

        var logs = await _api.GetMatchLogsAsync(ct);
        if (logs.Count == 0) return;

        // Ilk calistirmada eski maclari spam etmemek icin tohumla
        if (!_uhcSeeded)
        {
            foreach (var log in logs)
            {
                if (!string.IsNullOrWhiteSpace(log.Id))
                    _seenMatchCodes.Add(log.Id);
            }
            _uhcSeeded = true;
            _logger.LogInformation("UHC sonuc akisi tohumlandi ({Count} kayit).", _seenMatchCodes.Count);
            return;
        }

        // Yeni maclari eskiden yeniye dogru gonder
        var newMatches = logs
            .Where(l => !string.IsNullOrWhiteSpace(l.Id) && !_seenMatchCodes.Contains(l.Id))
            .Reverse()
            .ToList();

        foreach (var match in newMatches)
        {
            var winner = string.IsNullOrWhiteSpace(match.Winner) ? "Bilinmiyor" : match.Winner.Trim();
            var avatarUrl = $"https://mc-heads.net/avatar/{Uri.EscapeDataString(winner)}/128";
            var scenarios = match.Scenarios.Count > 0 ? string.Join(", ", match.Scenarios) : "Standart";

            var embed = new EmbedBuilder()
                .WithColor(Color.Gold)
                .WithTitle($"🏆 UHC Maç Sonucu • {match.Id}")
                .WithThumbnailUrl(avatarUrl)
                .WithDescription($"**Şampiyon:** `{winner}` (**{match.WinnerKills} Kill**)")
                .AddField("Mod", match.Mode, inline: true)
                .AddField("Oyuncu Sayısı", $"{match.TotalPlayers} Oyuncu", inline: true)
                .AddField("Süre", string.IsNullOrWhiteSpace(match.Duration) ? "-" : match.Duration, inline: true)
                .AddField("Senaryolar", scenarios, inline: false)
                .WithFooter($"MC PvP UHC • {match.Date}")
                .WithCurrentTimestamp()
                .Build();

            await channel.SendMessageAsync(embed: embed);
            _seenMatchCodes.Add(match.Id);
            await Task.Delay(400, ct);
        }
    }

    private async Task PollShopFeedAsync(CancellationToken ct)
    {
        if (_client.GetChannel(_channels.ShopFeedChannelId) is not IMessageChannel channel)
            return;

        if (!_ordersSeeded)
        {
            var initial = await _api.GetRecentOrdersAsync(afterId: null, limit: 1, ct: ct);
            if (initial == null) return;

            _lastOrderId = initial.Count > 0 ? initial.Max(o => o.Id) : 0;
            _ordersSeeded = true;
            _logger.LogInformation("Magaza akisi tohumlandi (LastOrderId={OrderId}).", _lastOrderId);
            return;
        }

        var newOrders = await _api.GetRecentOrdersAsync(afterId: _lastOrderId, limit: 10, ct: ct);
        if (newOrders == null || newOrders.Count == 0) return;

        var shopUrl = $"{_apiOptions.BaseUrl.TrimEnd('/')}/shop";

        foreach (var order in newOrders)
        {
            var avatarUser = order.IsGift ? order.TargetUsername : order.BuyerUsername;
            var avatarUrl = $"https://mc-heads.net/avatar/{Uri.EscapeDataString(avatarUser)}/128";

            var embed = new EmbedBuilder()
                .WithColor(order.IsGift ? BrandColor : Color.Gold)
                .WithThumbnailUrl(avatarUrl)
                .WithTitle(order.IsGift ? "🎁 Yeni Mağaza Hediyesi!" : "🛒 Yeni Mağaza Desteği!")
                .WithUrl(shopUrl)
                .WithDescription(order.IsGift
                    ? $"**{order.BuyerUsername}**, **{order.TargetUsername}** oyuncusuna **{order.ItemName}** hediye etti!"
                    : $"**{order.BuyerUsername}**, mağazadan **{order.ItemName}** satın alarak sunucuya destek oldu!")
                .AddField("Ürün", $"`{order.ItemName}`", inline: true)
                .AddField("Değer", $"`{order.Price} Kredi`", inline: true)
                .WithFooter($"Sipariş #{order.Id} • {shopUrl}")
                .WithCurrentTimestamp()
                .Build();

            await channel.SendMessageAsync(embed: embed);
            if (order.Id > _lastOrderId)
                _lastOrderId = order.Id;

            await Task.Delay(400, ct);
        }
    }
}
