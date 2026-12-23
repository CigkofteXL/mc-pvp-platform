using System.Text;
using System.Text.RegularExpressions;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Options;
using RevoltDiscordBot.Services;

namespace RevoltDiscordBot.Modules;

public sealed class StaffModule : InteractionModuleBase<SocketInteractionContext>
{
    private static readonly Regex McUsernameRegex = new(@"^[a-zA-Z0-9_]{3,16}$", RegexOptions.Compiled);

    private readonly RevoltApiClient _api;
    private readonly DiscordOptions _discordOptions;

    public StaffModule(
        RevoltApiClient api,
        IOptions<DiscordOptions> discordOptions)
    {
        _api = api;
        _discordOptions = discordOptions.Value;
    }

    [SlashCommand("sicil", "Bir oyuncunun ceza geçmişini ve son mesaj özetini görüntüler (Sadece Yetkili).")]
    [RequireContext(ContextType.Guild)]
    public async Task PlayerRecordAsync(
        [Summary("nick", "İncelenecek Minecraft kullanıcı adı")] string nick)
    {
        if (Context.User is not SocketGuildUser guildUser)
        {
            await RespondAsync("Bu komut yalnızca sunucu içinde kullanılabilir.", ephemeral: true);
            return;
        }

        if (!HasStaffPermission(guildUser))
        {
            await RespondAsync("Bu komutu kullanmak için yetkili rolüne sahip olmalısınız.", ephemeral: true);
            return;
        }

        var cleanNick = nick.Trim();
        if (!McUsernameRegex.IsMatch(cleanNick))
        {
            await RespondAsync("Geçersiz Minecraft kullanıcı adı! (3-16 karakter, harf/rakam/`_`)", ephemeral: true);
            return;
        }

        await DeferAsync(ephemeral: true);

        var (record, error) = await _api.GetPlayerRecordAsync(cleanNick);
        if (error != null || record == null)
        {
            await FollowupAsync(error ?? "Oyuncu sicili alınamadı.", ephemeral: true);
            return;
        }

        var hasActive = record.Summary.ActivePunishments > 0;
        var avatarUrl = $"https://mc-heads.net/avatar/{Uri.EscapeDataString(record.Username)}/128";

        var embed = new EmbedBuilder()
            .WithColor(hasActive ? Color.Red : Color.DarkTeal)
            .WithTitle($"Oyuncu Sicili • {record.Username}")
            .WithThumbnailUrl(avatarUrl)
            .WithCurrentTimestamp();

        if (record.UserProfile != null)
        {
            var profileText = new StringBuilder();
            profileText.AppendLine($"**Web Rolü:** `{record.UserProfile.Role}`");
            profileText.AppendLine($"**Bakiye:** `{record.UserProfile.Balance} Kredi`");
            profileText.AppendLine($"**Favori Kit:** `{(record.UserProfile.FavoriteKit ?? "-").ToUpperInvariant()}`");
            if (!string.IsNullOrWhiteSpace(record.UserProfile.DiscordTag))
                profileText.AppendLine($"**Discord:** `{record.UserProfile.DiscordTag}`");

            embed.AddField("Hesap Özeti", profileText.ToString().Trim(), inline: true);
        }
        else
        {
            embed.AddField("Hesap Özeti", "Site hesabı bulunamadı.", inline: true);
        }

        var summaryText = new StringBuilder();
        summaryText.AppendLine($"**Toplam Ceza:** `{record.Summary.TotalPunishments}` (Aktif: `{record.Summary.ActivePunishments}`)");
        summaryText.AppendLine($"**Ban:** `{record.Summary.TotalBans}` • **Mute:** `{record.Summary.TotalMutes}`");
        summaryText.AppendLine($"**Kayıtlı Mesaj:** `{record.Summary.TotalMessages}`");
        embed.AddField("Sicil Özeti", summaryText.ToString().Trim(), inline: true);

        // Son 5 ceza
        if (record.Punishments.Count > 0)
        {
            var punishSb = new StringBuilder();
            foreach (var p in record.Punishments.Take(5))
            {
                var badge = p.IsActive ? "🔴" : "⚪";
                var reason = Truncate(p.Reason, 70);
                var dateStr = p.CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                punishSb.AppendLine($"{badge} **[{p.Type}]** `{p.StatusLabel}` • {reason}");
                punishSb.AppendLine($"   └ Süre: `{p.Duration}` • Yetkili: `{p.IssuedBy}` • `{p.Server}` • {dateStr}");
            }

            embed.AddField($"Son Cezalar (İlk {Math.Min(5, record.Punishments.Count)}/{record.Punishments.Count})", punishSb.ToString().Trim(), inline: false);
        }
        else
        {
            embed.AddField("Son Cezalar", "Temiz — kayıtlı ceza bulunmuyor.", inline: false);
        }

        // Son 5 mesaj
        if (record.Messages.Count > 0)
        {
            var msgSb = new StringBuilder();
            foreach (var m in record.Messages.Take(5))
            {
                var dateStr = m.CreatedAt.ToLocalTime().ToString("dd.MM HH:mm");
                var content = Truncate(m.Content.Replace('\n', ' ').Replace('\r', ' '), 90);
                msgSb.AppendLine($"• `[{m.Source}/{m.Channel}]` ({dateStr}): {content}");
            }

            embed.AddField($"Son Mesajlar (İlk {Math.Min(5, record.Messages.Count)}/{record.Messages.Count})", msgSb.ToString().Trim(), inline: false);
        }
        else
        {
            embed.AddField("Son Mesajlar", "Kayıtlı mesaj bulunmuyor.", inline: false);
        }

        embed.WithFooter($"Sorgulayan: {guildUser.Username} • Yalnızca size görünür");

        await FollowupAsync(embed: embed.Build(), ephemeral: true);
    }

    private bool HasStaffPermission(SocketGuildUser user)
    {
        if (user.GuildPermissions.Administrator)
            return true;

        if (_discordOptions.StaffRoleIds.Count == 0)
            return false;

        var allowed = _discordOptions.StaffRoleIds.ToHashSet();
        return user.Roles.Any(r => allowed.Contains(r.Id));
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return "-";
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..(maxLength - 1)] + "…";
    }
}
