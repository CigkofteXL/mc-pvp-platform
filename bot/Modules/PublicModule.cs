using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Models;
using RevoltDiscordBot.Options;
using RevoltDiscordBot.Services;

namespace RevoltDiscordBot.Modules;

public sealed class PublicModule : InteractionModuleBase<SocketInteractionContext>
{
    private static readonly Regex McUsernameRegex = new(@"^[a-zA-Z0-9_]{3,16}$", RegexOptions.Compiled);
    private static readonly Color BrandColor = new(0xFF, 0x4E, 0x98);
    private static readonly Color VipGoldColor = new(0xF5, 0x9E, 0x0B);
    private static readonly Color MediaPurpleColor = new(0xA8, 0x55, 0xF7);

    private static readonly ConcurrentDictionary<ulong, DateTime> StreamCooldowns = new();

    private static readonly HashSet<string> AllowedStreamHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "twitch.tv", "www.twitch.tv", "m.twitch.tv",
        "youtube.com", "www.youtube.com", "m.youtube.com", "youtu.be",
        "kick.com", "www.kick.com",
        "tiktok.com", "www.tiktok.com"
    };

    private readonly RevoltApiClient _api;
    private readonly RoleSyncService _roleSync;
    private readonly ApiOptions _apiOptions;
    private readonly DiscordOptions _discordOptions;
    private readonly ChannelOptions _channelOptions;
    private readonly RoleSyncOptions _roleSyncOptions;

    public PublicModule(
        RevoltApiClient api,
        RoleSyncService roleSync,
        IOptions<ApiOptions> apiOptions,
        IOptions<DiscordOptions> discordOptions,
        IOptions<ChannelOptions> channelOptions,
        IOptions<RoleSyncOptions> roleSyncOptions)
    {
        _api = api;
        _roleSync = roleSync;
        _apiOptions = apiOptions.Value;
        _discordOptions = discordOptions.Value;
        _channelOptions = channelOptions.Value;
        _roleSyncOptions = roleSyncOptions.Value;
    }

    [SlashCommand("profil", "Bir Minecraft oyuncusunun sunucu ve TRTier profilini gösterir.")]
    public async Task ProfileAsync(
        [Summary("nick", "Minecraft kullanıcı adı")] string nick)
    {
        var cleanNick = nick.Trim();
        if (!McUsernameRegex.IsMatch(cleanNick))
        {
            await RespondAsync("Geçersiz Minecraft kullanıcı adı! (3-16 karakter, harf/rakam/`_`)", ephemeral: true);
            return;
        }

        await DeferAsync();

        var statsTask = _api.GetPlayerStatsAsync(cleanNick);
        var userTask = _api.GetUserProfileAsync(cleanNick);
        await Task.WhenAll(statsTask, userTask);

        var stats = statsTask.Result;
        var user = userTask.Result;

        var hasStats = stats != null && (stats.Elo.HasValue || stats.KitTiers.Count > 0 || stats.TotalPoints > 0);
        if (!hasStats && user == null)
        {
            await FollowupAsync($"`{cleanNick}` için sunucu veya TRTier kaydı bulunamadı.");
            return;
        }

        var displayName = user?.Username ?? stats?.Username ?? cleanNick;
        var webRole = user?.Role ?? "Oyuncu";
        var isMediaPlus = user?.IsMediaPlus == true || webRole.Equals("Medya+", StringComparison.OrdinalIgnoreCase);
        var isVip = webRole.Contains("VIP", StringComparison.OrdinalIgnoreCase);
        var isPremiumProfile = isVip || isMediaPlus;

        var title = !string.IsNullOrWhiteSpace(user?.CustomTitle)
            ? user.CustomTitle
            : (!string.IsNullOrWhiteSpace(stats?.Title) ? stats.Title : "Savaşçı");

        var onlineText = stats?.IsOnline == true
            ? $"🟢 Çevrimiçi ({(stats.CurrentServer ?? "sunucu").ToUpperInvariant()})"
            : "⚫ Çevrimdışı";

        var favoriteKit = string.IsNullOrWhiteSpace(user?.FavoriteKit)
            ? "-"
            : user.FavoriteKit.ToUpperInvariant();

        var avatarUrl = $"https://mc-heads.net/avatar/{Uri.EscapeDataString(displayName)}/128";
        var profileUrl = $"{_apiOptions.BaseUrl.TrimEnd('/')}/profile/{Uri.EscapeDataString(displayName)}";

        var badgePrefix = isMediaPlus ? "🟣 [MEDYA+] " : isVip ? "👑 [VIP] " : "";
        var embedColor = isMediaPlus
            ? MediaPurpleColor
            : isVip
                ? VipGoldColor
                : (stats?.IsOnline == true ? Color.Green : BrandColor);

        var descBuilder = new StringBuilder();
        descBuilder.AppendLine($"**Rol:** `{webRole}`  •  **Ünvan:** {title}  •  **Durum:** {onlineText}");
        if (isPremiumProfile && !string.IsNullOrWhiteSpace(user?.Bio))
        {
            descBuilder.AppendLine($"> {Truncate(user.Bio, 180)}");
        }

        var embed = new EmbedBuilder()
            .WithColor(embedColor)
            .WithTitle($"{badgePrefix}{displayName} • MC PvP Profili")
            .WithUrl(profileUrl)
            .WithThumbnailUrl(avatarUrl)
            .WithDescription(descBuilder.ToString().Trim())
            .WithCurrentTimestamp();

        if (stats != null && (stats.Elo.HasValue || stats.Kills.HasValue || stats.Wins.HasValue))
        {
            var kills = stats.Kills ?? 0;
            var deaths = stats.Deaths ?? 0;
            var wins = stats.Wins ?? 0;
            var losses = stats.Losses ?? 0;
            var totalMatches = wins + losses;
            var kd = Math.Round(kills / (double)Math.Max(1, deaths), 2);
            var winRate = totalMatches > 0 ? Math.Round(wins * 100.0 / totalMatches, 1) : 0.0;

            var eloBuilder = new StringBuilder();
            eloBuilder.AppendLine($"Genel: **{stats.Elo ?? 1000}**");
            if (stats.DuelElo.HasValue) eloBuilder.AppendLine($"Duel: **{stats.DuelElo}**");
            if (stats.UhcElo.HasValue) eloBuilder.AppendLine($"UHC: **{stats.UhcElo}**");

            var combatBuilder = new StringBuilder();
            combatBuilder.AppendLine($"K/D: **{kd:0.00}** (`{kills}` / `{deaths}`)");
            combatBuilder.AppendLine($"Winrate: **%{winRate:0.#}** (`{wins}W` - `{losses}L`)");
            if (stats.Killstreak.HasValue) combatBuilder.AppendLine($"En İyi Seri: **{stats.Killstreak}**");

            embed.AddField("ELO Dereceleri", eloBuilder.ToString().Trim(), inline: true);
            embed.AddField("Savaş İstatistikleri", combatBuilder.ToString().Trim(), inline: true);
        }
        else
        {
            embed.AddField("Sunucu İstatistikleri", "Henüz senkronize edilmiş maç verisi yok.", inline: false);
        }

        if (stats != null && stats.KitTiers.Count > 0)
        {
            var tiersFormatted = string.Join("  •  ",
                stats.KitTiers.Select(kv => $"**{kv.Key.ToUpperInvariant()}:** `{kv.Value}`"));

            var trTierHeader = stats.GlobalRank > 0
                ? $"TRTier Dereceleri (#{stats.GlobalRank} • {stats.TotalPoints} Puan)"
                : $"TRTier Dereceleri ({stats.TotalPoints} Puan)";

            embed.AddField(trTierHeader, tiersFormatted, inline: false);
        }
        else
        {
            embed.AddField("TRTier Dereceleri", "Kayıtlı TRTier derecesi bulunamadı.", inline: false);
        }

        var extraInfo = new StringBuilder();
        extraInfo.Append($"Favori Kit: **{favoriteKit}**");
        if (user != null)
        {
            extraInfo.Append($"  •  GG Sayısı: **{user.GgCount}**");
            if (!string.IsNullOrWhiteSpace(user.DiscordTag))
                extraInfo.Append($"  •  Discord: `{user.DiscordTag}`");
        }
        if (stats?.PlaytimeHours is > 0)
        {
            extraInfo.Append($"  •  Süre: **{stats.PlaytimeHours:0.0} sa**");
        }

        embed.AddField("Profil Detayları", extraInfo.ToString(), inline: false);

        // VIP / Medya+ kullanicilarin sosyal medya baglantilarini one cikar
        if (isPremiumProfile && user != null)
        {
            var socials = new List<string>();
            if (!string.IsNullOrWhiteSpace(user.Youtube)) socials.Add($"YouTube: `{user.Youtube}`");
            if (!string.IsNullOrWhiteSpace(user.Twitch)) socials.Add($"Twitch: `{user.Twitch}`");
            if (!string.IsNullOrWhiteSpace(user.Tiktok)) socials.Add($"TikTok: `{user.Tiktok}`");

            if (socials.Count > 0)
                embed.AddField("Sosyal Medya", string.Join("  •  ", socials), inline: false);
        }

        embed.WithFooter(isPremiumProfile ? "MC PvP Platform • Özel Destekçi Profili" : "MC PvP Platform");

        await FollowupAsync(embed: embed.Build());
    }

    [SlashCommand("karsilastir", "İki Minecraft oyuncusunun PvP ve TRTier istatistiklerini kafa kafaya kıyaslar.")]
    public async Task CompareAsync(
        [Summary("nick1", "1. Minecraft kullanıcı adı")] string nick1,
        [Summary("nick2", "2. Minecraft kullanıcı adı")] string nick2)
    {
        var p1Nick = nick1.Trim();
        var p2Nick = nick2.Trim();

        if (!McUsernameRegex.IsMatch(p1Nick) || !McUsernameRegex.IsMatch(p2Nick))
        {
            await RespondAsync("Geçersiz Minecraft kullanıcı adı! (3-16 karakter, harf/rakam/`_`)", ephemeral: true);
            return;
        }

        if (p1Nick.Equals(p2Nick, StringComparison.OrdinalIgnoreCase))
        {
            await RespondAsync("Aynı oyuncuyu kendisiyle kıyaslayamazsın.", ephemeral: true);
            return;
        }

        await DeferAsync();

        var t1 = _api.GetPlayerStatsAsync(p1Nick);
        var t2 = _api.GetPlayerStatsAsync(p2Nick);
        await Task.WhenAll(t1, t2);

        var p1 = t1.Result;
        var p2 = t2.Result;

        if (p1 == null || p2 == null)
        {
            await FollowupAsync("Oyuncuların biri veya ikisi için veri alınamadı.");
            return;
        }

        var elo1 = p1.Elo ?? 1000;
        var elo2 = p2.Elo ?? 1000;
        var duel1 = p1.DuelElo ?? 1000;
        var duel2 = p2.DuelElo ?? 1000;
        var uhc1 = p1.UhcElo ?? 1000;
        var uhc2 = p2.UhcElo ?? 1000;

        var kd1 = Math.Round((p1.Kills ?? 0) / (double)Math.Max(1, p1.Deaths ?? 0), 2);
        var kd2 = Math.Round((p2.Kills ?? 0) / (double)Math.Max(1, p2.Deaths ?? 0), 2);

        var m1 = (p1.Wins ?? 0) + (p1.Losses ?? 0);
        var m2 = (p2.Wins ?? 0) + (p2.Losses ?? 0);
        var wr1 = m1 > 0 ? Math.Round((p1.Wins ?? 0) * 100.0 / m1, 1) : 0.0;
        var wr2 = m2 > 0 ? Math.Round((p2.Wins ?? 0) * 100.0 / m2, 1) : 0.0;

        var score1 = 0;
        var score2 = 0;
        if (elo1 > elo2) score1++; else if (elo2 > elo1) score2++;
        if (kd1 > kd2) score1++; else if (kd2 > kd1) score2++;
        if (wr1 > wr2) score1++; else if (wr2 > wr1) score2++;
        if (p1.TotalPoints > p2.TotalPoints) score1++; else if (p2.TotalPoints > p1.TotalPoints) score2++;

        var p1Stats = new StringBuilder()
            .AppendLine($"Genel ELO: **{elo1}** {CompareArrow(elo1, elo2)}")
            .AppendLine($"Duel / UHC: `{duel1}` / `{uhc1}`")
            .AppendLine($"K/D: **{kd1:0.00}** {CompareArrow(kd1, kd2)}")
            .AppendLine($"Winrate: **%{wr1:0.#}** {CompareArrow(wr1, wr2)}")
            .AppendLine($"TRTier Puan: **{p1.TotalPoints}** {CompareArrow(p1.TotalPoints, p2.TotalPoints)}")
            .ToString().Trim();

        var p2Stats = new StringBuilder()
            .AppendLine($"Genel ELO: **{elo2}** {CompareArrow(elo2, elo1)}")
            .AppendLine($"Duel / UHC: `{duel2}` / `{uhc2}`")
            .AppendLine($"K/D: **{kd2:0.00}** {CompareArrow(kd2, kd1)}")
            .AppendLine($"Winrate: **%{wr2:0.#}** {CompareArrow(wr2, wr1)}")
            .AppendLine($"TRTier Puan: **{p2.TotalPoints}** {CompareArrow(p2.TotalPoints, p1.TotalPoints)}")
            .ToString().Trim();

        var winnerLine = score1 == score2
            ? $"🤝 **Berabere!** ({score1} - {score2})"
            : score1 > score2
                ? $"🏆 **Önde Olan:** `{p1.Username}` ({score1} - {score2})"
                : $"🏆 **Önde Olan:** `{p2.Username}` ({score2} - {score1})";

        var embed = new EmbedBuilder()
            .WithColor(BrandColor)
            .WithTitle($"⚔️ {p1.Username}  vs  {p2.Username}")
            .WithDescription(winnerLine)
            .AddField(p1.Username, p1Stats, inline: true)
            .AddField(p2.Username, p2Stats, inline: true)
            .WithFooter("MC PvP Platform • Kafa Kafaya Karşılaştırma")
            .WithCurrentTimestamp()
            .Build();

        await FollowupAsync(embed: embed);
    }

    [SlashCommand("siralama", "Sunucu veya TRTier liderlik tablosunun ilk 10 oyuncusunu gösterir.")]
    public async Task LeaderboardAsync(
        [Summary("mod", "Görüntülenecek sıralama modu")]
        [Choice("Genel (Sunucu)", "overall")]
        [Choice("1v1 Duel", "duel")]
        [Choice("Hardcore UHC", "uhc")]
        [Choice("TRTier Genel", "trtier")]
        string mod = "overall")
    {
        await DeferAsync();

        var cleanMode = mod.Trim().ToLowerInvariant();
        if (cleanMode == "trtier")
        {
            var trList = await _api.GetTrTierLeaderboardAsync("overall", 10);
            if (trList.Count == 0)
            {
                await FollowupAsync("TRTier sıralama verisi şu an alınamadı veya boş.");
                return;
            }

            var sb = new StringBuilder();
            foreach (var item in trList)
            {
                var medal = FormatRankBadge(item.Rank);
                sb.AppendLine($"{medal} **{item.Username}** — `{item.MainTier}` • **{item.Points}** Puan ({item.Title})");
            }

            var trEmbed = new EmbedBuilder()
                .WithColor(Color.Gold)
                .WithTitle("TRTier Genel Liderlik Tablosu (İlk 10)")
                .WithDescription(sb.ToString())
                .WithFooter("Kaynak: TRTier • MC PvP Platform")
                .WithCurrentTimestamp()
                .Build();

            await FollowupAsync(embed: trEmbed);
            return;
        }

        var list = await _api.GetServerLeaderboardAsync(cleanMode, 10);
        if (list.Count == 0)
        {
            await FollowupAsync($"**{FormatModeLabel(cleanMode)}** modunda henüz kayıtlı istatistik bulunmuyor.");
            return;
        }

        var desc = new StringBuilder();
        foreach (var entry in list)
        {
            var medal = FormatRankBadge(entry.Rank);
            var statusDot = entry.IsOnline ? "🟢" : "⚫";
            desc.AppendLine(
                $"{medal} {statusDot} **{entry.Username}** — **{entry.Elo} ELO** • `{entry.Kd:0.00} K/D` • `%{entry.WinRate} WR` ({entry.Wins}W/{entry.Losses}L)");
        }

        var embed = new EmbedBuilder()
            .WithColor(BrandColor)
            .WithTitle($"MC PvP • {FormatModeLabel(cleanMode)} Sıralaması (İlk 10)")
            .WithDescription(desc.ToString())
            .WithFooter("MC PvP Platform Resmi Sunucu Sıralaması")
            .WithCurrentTimestamp()
            .Build();

        await FollowupAsync(embed: embed);
    }

    [SlashCommand("magaza", "Mağaza ürünlerini, VIP paketlerini ve kredi fiyatlarını gösterir.")]
    public async Task ShopAsync(
        [Summary("kategori", "Görüntülenecek mağaza kategorisi")]
        [Choice("VIP Üyelikler", "vip")]
        [Choice("Stat Reset & Koruma", "stat")]
        [Choice("Kozmetikler", "cosmetic")]
        [Choice("Kredi Paketleri", "dinar")]
        [Choice("Tümü (Özet)", "all")]
        string kategori = "vip")
    {
        await DeferAsync();

        var catalog = await _api.GetShopCatalogAsync();
        if (catalog == null)
        {
            await FollowupAsync("Mağaza kataloğu şu an alınamadı.");
            return;
        }

        var shopUrl = $"{_apiOptions.BaseUrl.TrimEnd('/')}/shop";
        var cat = kategori.Trim().ToLowerInvariant();

        var embed = new EmbedBuilder()
            .WithColor(VipGoldColor)
            .WithTitle("🛒 MC PvP Resmi Mağaza")
            .WithUrl(shopUrl)
            .WithDescription($"Satın alma, hediye gönderme ve anında teslimat için: **{shopUrl}**")
            .WithFooter("MC PvP Platform • Tüm teslimatlar otomatik yapılır")
            .WithCurrentTimestamp();

        if (cat is "dinar" or "all")
        {
            var dinarSb = new StringBuilder();
            foreach (var pkg in catalog.CreditPackages)
            {
                var pop = pkg.Popular ? " ⭐" : "";
                var bonus = !string.IsNullOrWhiteSpace(pkg.Bonus) ? $" ({pkg.Bonus})" : "";
                dinarSb.AppendLine($"• **{pkg.Amount}**{bonus}{pop} — `{pkg.Price}`");
            }
            if (dinarSb.Length > 0)
                embed.AddField("💰 Kredi Paketleri", dinarSb.ToString().Trim(), inline: false);
        }

        if (cat != "dinar")
        {
            var items = cat == "all"
                ? catalog.Items
                : catalog.Items.Where(i => i.Category.Equals(cat, StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var item in items.Take(8))
            {
                var pop = item.Popular ? " ⭐" : "";
                var features = item.Features.Count > 0
                    ? "\n" + string.Join("\n", item.Features.Take(3).Select(f => $"└ {f}"))
                    : "";

                embed.AddField(
                    $"{item.Name}{pop} — {item.CreditPrice} Kredi",
                    $"*{item.BillingCycle}* • {item.Desc}{features}",
                    inline: false);
            }
        }

        await FollowupAsync(embed: embed.Build());
    }

    [SlashCommand("turnuva", "Aktif turnuvaları, ödül havuzunu ve kalan kontenjanı gösterir.")]
    public async Task TournamentsAsync()
    {
        await DeferAsync();

        var tournaments = await _api.GetTournamentsAsync();
        if (tournaments.Count == 0)
        {
            await FollowupAsync("Şu an planlanmış veya aktif bir turnuva bulunmuyor.");
            return;
        }

        var siteUrl = $"{_apiOptions.BaseUrl.TrimEnd('/')}/tournaments";
        var embed = new EmbedBuilder()
            .WithColor(Color.Gold)
            .WithTitle("🏆 MC PvP Turnuvaları")
            .WithUrl(siteUrl)
            .WithDescription($"Turnuva kayıtları ve canlı braket takibi için: **{siteUrl}**")
            .WithFooter("MC PvP Turnuva Sistemi")
            .WithCurrentTimestamp();

        foreach (var t in tournaments.Take(4))
        {
            var remaining = Math.Max(0, t.BracketSize - t.RegisteredCount);
            var slotText = remaining > 0
                ? $"`{t.RegisteredCount}/{t.BracketSize}` (**Son {remaining} Slot**)"
                : $"`{t.RegisteredCount}/{t.BracketSize}` (**Dolu**)";

            var sb = new StringBuilder();
            sb.AppendLine($"**Durum:** `{t.Status}` • **Mod:** `{t.ModeLabel}`");
            sb.AppendLine($"**Ödül Havuzu:** **{t.PrizePool}** • **Tarih:** `{t.Date}`");
            sb.AppendLine($"**Kontenjan:** {slotText}");
            if (!string.IsNullOrWhiteSpace(t.Sponsor))
                sb.AppendLine($"**Sponsor:** ⭐ `{t.Sponsor}`");

            embed.AddField(t.Title, sb.ToString().Trim(), inline: false);
        }

        await FollowupAsync(embed: embed.Build());
    }

    [SlashCommand("hesabim", "Bağlı hesabının kredi bakiyesini ve son siparişlerini gizli olarak gösterir.")]
    [RequireContext(ContextType.Guild)]
    public async Task MyAccountAsync()
    {
        await DeferAsync(ephemeral: true);

        var (summary, notFound, error) = await _api.GetAccountSummaryByDiscordIdAsync(Context.User.Id);
        if (error != null)
        {
            await FollowupAsync(error, ephemeral: true);
            return;
        }

        if (notFound || summary == null)
        {
            var profileUrl = $"{_apiOptions.BaseUrl.TrimEnd('/')}/profile/me";
            await FollowupAsync(
                $"Discord hesabın henüz bir web hesabına bağlı değil. `{profileUrl}` üzerinden bağladıktan sonra tekrar deneyebilirsin.",
                ephemeral: true);
            return;
        }

        var avatarUrl = $"https://mc-heads.net/avatar/{Uri.EscapeDataString(summary.Username)}/128";
        var embed = new EmbedBuilder()
            .WithColor(BrandColor)
            .WithTitle($"👤 Hesap Özeti • {summary.Username}")
            .WithThumbnailUrl(avatarUrl)
            .AddField("Web Rolü", $"`{summary.Role}`", inline: true)
            .AddField("Bakiye", $"**{summary.Balance} Kredi**", inline: true)
            .AddField("Favori Kit / GG", $"`{(summary.FavoriteKit ?? "-").ToUpperInvariant()}` • `{summary.GgCount} GG`", inline: true)
            .WithFooter("Bu mesaj yalnızca size görünür • MC PvP Platform")
            .WithCurrentTimestamp();

        if (summary.RecentOrders.Count > 0)
        {
            var orderSb = new StringBuilder();
            foreach (var o in summary.RecentOrders)
            {
                var statusIcon = o.Status.Equals("TAMAMLANDI", StringComparison.OrdinalIgnoreCase) ? "✅" : "⏳";
                var giftNote = o.IsGift ? $" (Hediye → {o.TargetUsername})" : "";
                orderSb.AppendLine($"{statusIcon} **#{o.Id}** • `{o.ItemName}`{giftNote} — `{o.Price} Kredi` (`{o.Status}`)");
            }
            embed.AddField("Son Siparişler", orderSb.ToString().Trim(), inline: false);
        }
        else
        {
            embed.AddField("Son Siparişler", "Henüz mağaza siparişin bulunmuyor.", inline: false);
        }

        await FollowupAsync(embed: embed.Build(), ephemeral: true);
    }

    [SlashCommand("yayindayim", "Medya / Medya+ yayıncıları için canlı yayın duyurusu paylaşır.")]
    [RequireContext(ContextType.Guild)]
    public async Task GoLiveAsync(
        [Summary("link", "Twitch, YouTube, Kick veya TikTok yayın bağlantısı")] string link,
        [Summary("baslik", "Kısa yayın başlığı (opsiyonel)")] string? baslik = null)
    {
        if (Context.User is not SocketGuildUser guildUser)
        {
            await RespondAsync("Bu komut yalnızca sunucu içinde kullanılabilir.", ephemeral: true);
            return;
        }

        if (!HasMediaPermission(guildUser))
        {
            await RespondAsync("Bu komutu yalnızca **Medya / Medya+** veya yetkili rolüne sahip kullanıcılar kullanabilir.", ephemeral: true);
            return;
        }

        if (_channelOptions.StreamsChannelId == 0)
        {
            await RespondAsync("Yayın duyuru kanalı (`Channels:StreamsChannelId`) henüz yapılandırılmamış.", ephemeral: true);
            return;
        }

        var cleanLink = link.Trim();
        if (!Uri.TryCreate(cleanLink, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            !AllowedStreamHosts.Contains(uri.Host))
        {
            await RespondAsync("Lütfen geçerli bir **Twitch, YouTube, Kick veya TikTok** bağlantısı girin.", ephemeral: true);
            return;
        }

        var cooldownMinutes = Math.Clamp(_channelOptions.StreamCooldownMinutes, 15, 1440);
        var now = DateTime.UtcNow;
        if (StreamCooldowns.TryGetValue(guildUser.Id, out var nextAllowedAt) && nextAllowedAt > now)
        {
            var remaining = nextAllowedAt - now;
            await RespondAsync(
                $"Yeni bir yayın duyurusu atmak için **{(int)remaining.TotalMinutes + 1} dakika** daha beklemelisin.",
                ephemeral: true);
            return;
        }

        if (Context.Guild.GetTextChannel(_channelOptions.StreamsChannelId) is not IMessageChannel streamChannel)
        {
            await RespondAsync("Yayın duyuru kanalı bulunamadı veya botun erişim yetkisi yok.", ephemeral: true);
            return;
        }

        await DeferAsync(ephemeral: true);

        var platform = uri.Host.Contains("twitch", StringComparison.OrdinalIgnoreCase) ? "Twitch"
            : uri.Host.Contains("kick", StringComparison.OrdinalIgnoreCase) ? "Kick"
            : uri.Host.Contains("tiktok", StringComparison.OrdinalIgnoreCase) ? "TikTok"
            : "YouTube";

        var cleanTitle = string.IsNullOrWhiteSpace(baslik)
            ? "MC PvP canlı yayını başladı!"
            : Truncate(baslik, 120);

        var embed = new EmbedBuilder()
            .WithColor(MediaPurpleColor)
            .WithAuthor(guildUser.DisplayName, guildUser.GetAvatarUrl() ?? guildUser.GetDefaultAvatarUrl())
            .WithTitle($"🔴 CANLI YAYIN • {platform}")
            .WithUrl(cleanLink)
            .WithDescription($"**{cleanTitle}**\n\n👉 [Yayını İzlemek İçin Tıkla]({cleanLink})")
            .WithFooter("MC PvP Medya Ekibi")
            .WithCurrentTimestamp()
            .Build();

        await streamChannel.SendMessageAsync(text: $"🎬 {guildUser.Mention} şu an canlı yayında!", embed: embed);
        StreamCooldowns[guildUser.Id] = now.AddMinutes(cooldownMinutes);

        await FollowupAsync($"Yayın duyurun <#{_channelOptions.StreamsChannelId}> kanalında paylaşıldı!", ephemeral: true);
    }

    [SlashCommand("senkronize", "Web hesabındaki rolünü Discord sunucusundaki rollerinle eşler.")]
    [RequireContext(ContextType.Guild)]
    public async Task SyncRolesAsync()
    {
        await DeferAsync(ephemeral: true);

        if (Context.User is not SocketGuildUser guildUser)
        {
            await FollowupAsync("Bu komut yalnızca Discord sunucusu içinde kullanılabilir.", ephemeral: true);
            return;
        }

        var result = await _roleSync.SyncSingleUserAsync(guildUser);
        if (!result.Success)
        {
            await FollowupAsync(result.Message, ephemeral: true);
            return;
        }

        var embed = new EmbedBuilder()
            .WithColor(Color.Green)
            .WithTitle("Rol Senkronizasyonu Tamamlandı")
            .WithDescription(result.Message)
            .AddField("Bağlı Hesap", $"`{result.MinecraftUsername}`", inline: true)
            .AddField("Web Rolü", $"`{result.WebRole}`", inline: true)
            .WithCurrentTimestamp();

        if (result.AddedRoles is { Count: > 0 })
            embed.AddField("Eklenen Roller", string.Join(", ", result.AddedRoles.Select(r => $"`{r}`")), inline: false);

        if (result.RemovedRoles is { Count: > 0 })
            embed.AddField("Kaldırılan Roller", string.Join(", ", result.RemovedRoles.Select(r => $"`{r}`")), inline: false);

        await FollowupAsync(embed: embed.Build(), ephemeral: true);
    }

    private bool HasMediaPermission(SocketGuildUser user)
    {
        if (user.GuildPermissions.Administrator)
            return true;

        var allowedIds = new HashSet<ulong>(_discordOptions.MediaRoleIds);
        foreach (var staffId in _discordOptions.StaffRoleIds)
            allowedIds.Add(staffId);

        if (_roleSyncOptions.TryGetRoleId("Medya", out var medyaId)) allowedIds.Add(medyaId);
        if (_roleSyncOptions.TryGetRoleId("Medya+", out var medyaPlusId)) allowedIds.Add(medyaPlusId);

        return user.Roles.Any(r => allowedIds.Contains(r.Id));
    }

    private static string CompareArrow(double current, double other) =>
        current > other ? "🟢" : current < other ? "🔻" : "➖";

    private static string FormatRankBadge(int rank) => rank switch
    {
        1 => "🥇",
        2 => "🥈",
        3 => "🥉",
        _ => $"`#{rank}`"
    };

    private static string FormatModeLabel(string mode) => mode switch
    {
        "duel" => "1v1 Duel",
        "uhc" => "Hardcore UHC",
        _ => "Genel"
    };

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..(maxLength - 1)] + "…";
    }
}
