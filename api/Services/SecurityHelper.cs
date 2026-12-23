using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RevoltPvP.Api.Services;

public static class SecurityHelper
{
    private static readonly Regex McUsernameRegex = new(@"^[a-zA-Z0-9_]{3,16}$", RegexOptions.Compiled);
    // Tekil '&' Minecraft renk kodları (&b, &d, &f vb.) için serbest; '&&' zincirleme ve tehlikeli karakterler yasaklı
    private static readonly Regex DisallowedCommandChars = new(@"[\r\n\0;`|]|&&", RegexOptions.Compiled);
    private static readonly Regex DurationTokenRegex = new(@"^(\d+)(s|m|h|d|w)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static int GetRoleLevel(string? role) => (role ?? "").Trim().ToLowerInvariant() switch
    {
        "kurucu" => 1,
        "koordinatör" or "koordinator" => 2,
        "yönetici" or "yonetici" => 3,
        "gardiyan" => 4,
        "medya yöneticisi" or "medya yoneticisi" => 5,
        "etkinlik yöneticisi" or "etkinlik yoneticisi" => 6,
        "moderatör" or "moderator" => 7,
        "rehber" => 8,
        "medya" => 9,
        "medya+" => 10,
        _ => 99
    };

    public static bool IsFounder(string? role) => GetRoleLevel(role) == 1;
    public static bool IsAdminRole(string? role) => GetRoleLevel(role) <= 3;
    public static bool IsModOrHigher(string? role) => GetRoleLevel(role) <= 7;
    public static bool IsStaffRole(string? role) => GetRoleLevel(role) <= 8;

    public static string? GetAuthenticatedUsername(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
            ? user.FindFirstValue(ClaimTypes.Name)?.Trim()
            : null;

    public static string GetAuthenticatedRole(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
            ? user.FindFirstValue(ClaimTypes.Role)?.Trim() ?? ""
            : "";

    public static bool FixedTimeStringEquals(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            return false;

        var bytesA = Encoding.UTF8.GetBytes(a);
        var bytesB = Encoding.UTF8.GetBytes(b);
        return bytesA.Length == bytesB.Length &&
               CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }

    public static bool IsValidBridgeSecret(HttpRequest req, IConfiguration config)
    {
        var expected = config["Bridge:Secret"];
        if (string.IsNullOrWhiteSpace(expected)) return false;

        if (!req.Headers.TryGetValue("X-Bridge-Secret", out var provided))
            return false;

        return FixedTimeStringEquals(provided.ToString(), expected);
    }

    public static bool IsValidMinecraftUsername(string? username) =>
        !string.IsNullOrWhiteSpace(username) && McUsernameRegex.IsMatch(username.Trim());

    public static string GenerateSecureToken(int byteLength = 32)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static bool TryMapRoleToMcGroup(string role, out string canonicalRole, out string mcGroup)
    {
        switch ((role ?? "").Trim().ToLowerInvariant())
        {
            case "kurucu":
                canonicalRole = "Kurucu"; mcGroup = "admin"; return true;
            case "koordinatör":
            case "koordinator":
                canonicalRole = "Koordinatör"; mcGroup = "admin"; return true;
            case "yönetici":
            case "yonetici":
                canonicalRole = "Yönetici"; mcGroup = "admin"; return true;
            case "gardiyan":
                canonicalRole = "Gardiyan"; mcGroup = "moderator"; return true;
            case "medya yöneticisi":
            case "medya yoneticisi":
                canonicalRole = "Medya Yöneticisi"; mcGroup = "moderator"; return true;
            case "etkinlik yöneticisi":
            case "etkinlik yoneticisi":
                canonicalRole = "Etkinlik Yöneticisi"; mcGroup = "moderator"; return true;
            case "moderatör":
            case "moderator":
                canonicalRole = "Moderatör"; mcGroup = "moderator"; return true;
            case "rehber":
                canonicalRole = "Rehber"; mcGroup = "rehber"; return true;
            case "medya":
                canonicalRole = "Medya"; mcGroup = "medya"; return true;
            case "medya+":
                canonicalRole = "Medya+"; mcGroup = "medya"; return true;
            case "oyuncu":
            case "player":
                canonicalRole = "Oyuncu"; mcGroup = "default"; return true;
            default:
                canonicalRole = ""; mcGroup = ""; return false;
        }
    }

    public static bool IsValidSafeCommand(string? command, out string sanitized)
    {
        sanitized = (command ?? "").Trim();
        if (string.IsNullOrWhiteSpace(sanitized) || sanitized.Length > 300)
            return false;

        if (DisallowedCommandChars.IsMatch(sanitized))
            return false;

        if (sanitized.StartsWith('/'))
            sanitized = sanitized.TrimStart('/');

        return !string.IsNullOrWhiteSpace(sanitized);
    }

    public static bool IsCommandAllowedForRole(string command, string role)
    {
        var level = GetRoleLevel(role);
        if (level > 8) return false;

        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;

        var verb = parts[0].ToLowerInvariant();

        // Kritik sunucu komutları web panelinden hiçbir rol için çalıştırılamaz
        var globallyBlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "op", "deop", "stop", "restart", "reload", "rl", "execute",
            "plugman", "console", "sudo", "give", "gamemode", "gm",
            "ban-ip", "pardon-ip", "gamerule"
        };
        if (globallyBlocked.Contains(verb))
            return false;

        // Kurucu, Koordinatör, Yönetici (AdminOnly)
        if (level <= 3)
        {
            var adminAllowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "lp", "pregen", "start", "setslots", "announce", "broadcast", "alert",
                "tempban", "ban", "tempmute", "mute", "unban", "unmute", "kick", "warn",
                "chat", "spawn", "whitelist", "save-all", "title", "uhc"
            };
            return adminAllowed.Contains(verb);
        }

        // Gardiyan (4): Moderasyon + UHC/Etkinlik
        if (level == 4)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "tempban", "ban", "tempmute", "mute", "unban", "unmute", "kick", "warn",
                "chat", "broadcast", "pregen", "start", "setslots", "announce", "spawn"
            };
            return allowed.Contains(verb);
        }

        // Etkinlik Yöneticisi (6): UHC / Etkinlik komutları
        if (level == 6)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "pregen", "start", "setslots", "announce", "broadcast"
            };
            return allowed.Contains(verb);
        }

        // Moderatör (7): Moderasyon & Sohbet
        if (level == 7)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "tempban", "ban", "tempmute", "mute", "unban", "unmute", "kick", "warn",
                "chat", "broadcast", "spawn"
            };
            return allowed.Contains(verb);
        }

        // Rehber (8): Yalnızca güvenli yardım & susturma komutları
        var supportAllowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "warn", "tempmute", "spawn", "broadcast"
        };
        return supportAllowed.Contains(verb);
    }

    public static DateTime? ParseDurationToExpiryUtc(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration)) return null;
        var match = DurationTokenRegex.Match(duration.Trim());
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var value) || value <= 0)
            return null;

        var unit = match.Groups[2].Value.ToLowerInvariant();
        return unit switch
        {
            "s" => DateTime.UtcNow.AddSeconds(value),
            "m" => DateTime.UtcNow.AddMinutes(value),
            "h" => DateTime.UtcNow.AddHours(value),
            "d" => DateTime.UtcNow.AddDays(value),
            "w" => DateTime.UtcNow.AddDays(value * 7),
            _ => null
        };
    }

    public static IEnumerable<string> ResolveTargetServers(string? server)
    {
        var s = (server ?? "all").Trim().ToLowerInvariant();
        if (s == "duel") return new[] { "duel" };
        if (s == "uhc") return new[] { "uhc" };
        return new[] { "duel", "uhc" };
    }
}
