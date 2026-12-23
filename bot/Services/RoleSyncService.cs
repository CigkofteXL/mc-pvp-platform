using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Models;
using RevoltDiscordBot.Options;

namespace RevoltDiscordBot.Services;

public sealed record RoleSyncResult(
    bool Success,
    string Message,
    string? MinecraftUsername = null,
    string? WebRole = null,
    IReadOnlyList<string>? AddedRoles = null,
    IReadOnlyList<string>? RemovedRoles = null);

public sealed class RoleSyncService : BackgroundService
{
    private readonly DiscordSocketClient _client;
    private readonly RevoltApiClient _api;
    private readonly DiscordOptions _discordOptions;
    private readonly ApiOptions _apiOptions;
    private readonly RoleSyncOptions _roleSyncOptions;
    private readonly ILogger<RoleSyncService> _logger;

    public RoleSyncService(
        DiscordSocketClient client,
        RevoltApiClient api,
        IOptions<DiscordOptions> discordOptions,
        IOptions<ApiOptions> apiOptions,
        IOptions<RoleSyncOptions> roleSyncOptions,
        ILogger<RoleSyncService> logger)
    {
        _client = client;
        _api = api;
        _discordOptions = discordOptions.Value;
        _apiOptions = apiOptions.Value;
        _roleSyncOptions = roleSyncOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_roleSyncOptions.Enabled)
        {
            _logger.LogInformation("Periyodik rol senkronizasyonu config uzerinden devre disi birakildi.");
            return;
        }

        var intervalMinutes = Math.Clamp(_roleSyncOptions.IntervalMinutes, 1, 60);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        // Bot hazir olana kadar bekle
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_client.ConnectionState == ConnectionState.Connected)
                {
                    await SyncAllLinkedUsersAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Periyodik rol senkronizasyonu sirasinda hata olustu.");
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

    public async Task SyncAllLinkedUsersAsync(CancellationToken ct = default)
    {
        var managedRoleIds = _roleSyncOptions.GetAllManagedRoleIds();
        if (managedRoleIds.Count == 0)
        {
            _logger.LogDebug("RoleSync:RoleMap bos oldugu icin periyodik senkronizasyon atlandi.");
            return;
        }

        var guild = _client.GetGuild(_discordOptions.GuildId);
        if (guild == null)
        {
            _logger.LogWarning("Guild bulunamadi (GuildId={GuildId}).", _discordOptions.GuildId);
            return;
        }

        var linkedUsers = await _api.GetLinkedUsersAsync(ct);
        if (linkedUsers == null || linkedUsers.Count == 0)
            return;

        if (!guild.HasAllMembers)
        {
            await guild.DownloadUsersAsync();
        }

        var updatedCount = 0;

        foreach (var linked in linkedUsers)
        {
            if (ct.IsCancellationRequested) break;
            if (!ulong.TryParse(linked.DiscordId, out var discordId)) continue;

            var member = guild.GetUser(discordId);
            if (member == null || member.IsBot) continue;

            var result = await ApplyRolesToMemberAsync(guild, member, linked, managedRoleIds);
            if (result.Success && ((result.AddedRoles?.Count ?? 0) > 0 || (result.RemovedRoles?.Count ?? 0) > 0))
            {
                updatedCount++;
                await Task.Delay(250, ct);
            }
        }

        if (updatedCount > 0)
        {
            _logger.LogInformation("Periyodik rol senkronizasyonu tamamlandi. Guncellenen uye: {Count}", updatedCount);
        }
    }

    public async Task<RoleSyncResult> SyncSingleUserAsync(SocketGuildUser member, CancellationToken ct = default)
    {
        var managedRoleIds = _roleSyncOptions.GetAllManagedRoleIds();
        if (managedRoleIds.Count == 0)
        {
            return new RoleSyncResult(false, "Sunucu rol eşlemeleri (`RoleSync:RoleMap`) henüz yapılandırılmamış.");
        }

        var (linkedUser, notFound, error) = await _api.GetLinkedUserByDiscordIdAsync(member.Id, ct);
        if (error != null)
        {
            return new RoleSyncResult(false, error);
        }

        if (notFound || linkedUser == null)
        {
            var profileUrl = $"{_apiOptions.BaseUrl.TrimEnd('/')}/profile/me";
            return new RoleSyncResult(
                false,
                $"Discord hesabın henüz bir web hesabına bağlı değil. `{profileUrl}` üzerinden Discord hesabını bağladıktan sonra tekrar `/senkronize` komutunu kullanabilirsin.");
        }

        return await ApplyRolesToMemberAsync(member.Guild, member, linkedUser, managedRoleIds);
    }

    private async Task<RoleSyncResult> ApplyRolesToMemberAsync(
        SocketGuild guild,
        SocketGuildUser member,
        LinkedDiscordUser linked,
        HashSet<ulong> managedRoleIds)
    {
        var botMember = guild.CurrentUser;
        if (botMember == null || !botMember.GuildPermissions.ManageRoles)
        {
            return new RoleSyncResult(false, "Botun sunucuda `Rolleri Yönet (Manage Roles)` yetkisi eksik.");
        }

        var botMaxPosition = botMember.Roles.Max(r => r.Position);
        var desiredRoleIds = new HashSet<ulong>();

        var canonicalRole = RoleSyncOptions.NormalizeRoleKey(linked.Role);
        if (_roleSyncOptions.TryGetRoleId(canonicalRole, out var primaryRoleId))
        {
            desiredRoleIds.Add(primaryRoleId);
        }

        if (linked.IsMediaPlus && _roleSyncOptions.TryGetRoleId("Medya+", out var mediaPlusRoleId))
        {
            desiredRoleIds.Add(mediaPlusRoleId);
        }

        var currentManagedRoles = member.Roles
            .Where(r => managedRoleIds.Contains(r.Id))
            .Select(r => r.Id)
            .ToHashSet();

        var rolesToAdd = new List<IRole>();
        var rolesToRemove = new List<IRole>();

        foreach (var targetId in desiredRoleIds)
        {
            if (currentManagedRoles.Contains(targetId)) continue;
            var role = guild.GetRole(targetId);
            if (role == null) continue;
            if (role.Position >= botMaxPosition)
            {
                _logger.LogWarning("Rol hiyerarsisi engeli: Bot '{Role}' rolunu veremiyor (Bot pos={BotPos}, Role pos={RolePos}).", role.Name, botMaxPosition, role.Position);
                continue;
            }
            rolesToAdd.Add(role);
        }

        foreach (var existingId in currentManagedRoles)
        {
            if (desiredRoleIds.Contains(existingId)) continue;
            var role = guild.GetRole(existingId);
            if (role == null) continue;
            if (role.Position >= botMaxPosition)
            {
                _logger.LogWarning("Rol hiyerarsisi engeli: Bot '{Role}' rolunu alamiyor (Bot pos={BotPos}, Role pos={RolePos}).", role.Name, botMaxPosition, role.Position);
                continue;
            }
            rolesToRemove.Add(role);
        }

        try
        {
            if (rolesToAdd.Count > 0)
                await member.AddRolesAsync(rolesToAdd);

            if (rolesToRemove.Count > 0)
                await member.RemoveRolesAsync(rolesToRemove);

            var addedNames = rolesToAdd.Select(r => r.Name).ToList();
            var removedNames = rolesToRemove.Select(r => r.Name).ToList();

            var summaryMsg = addedNames.Count == 0 && removedNames.Count == 0
                ? "Discord rollerin web hesabınla zaten güncel."
                : "Discord rollerin başarıyla senkronize edildi.";

            return new RoleSyncResult(
                true,
                summaryMsg,
                linked.Username,
                canonicalRole,
                addedNames,
                removedNames);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Uye rolleri guncellenirken hata olustu: {UserId} ({Username})", member.Id, linked.Username);
            return new RoleSyncResult(false, "Roller güncellenirken Discord tarafında yetki veya bağlantı hatası oluştu.");
        }
    }
}
