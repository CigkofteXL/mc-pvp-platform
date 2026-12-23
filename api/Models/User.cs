namespace RevoltPvP.Api.Models;

// 1. KULLANICI MODELİ
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Oyuncu"; // Kurucu, Koordinatör, Yönetici, Gardiyan, Etkinlik Yöneticisi, Medya Yöneticisi, Moderatör, Rehber, Medya, Medya+, VIP, Oyuncu
    public int Balance { get; set; } = 0; // Kredi bakiyesi
    public bool IsMediaPlus { get; set; } = false;
    public int TokenVersion { get; set; } = 1; // Anlık JWT iptali (rol değişimi / şifre değişimi / web ban)

    // Web Sitesi Yasaklama (Web Ban)
    public bool IsWebBanned { get; set; } = false;
    public string? WebBanReason { get; set; }
    public DateTime? WebBannedAt { get; set; }
    public string? WebBannedBy { get; set; }

    // Discord Eşleme
    public string? DiscordId { get; set; }
    public string? DiscordTag { get; set; }

    // Profil Detayları (/profile/me ve /profile/[user] için)
    public string? Bio { get; set; }
    public string? FavoriteKit { get; set; } = "pot";
    public string? CustomTitle { get; set; } = "Savaşçı";
    public string? Youtube { get; set; }
    public string? Twitch { get; set; }
    public string? Tiktok { get; set; }

    // Sosyal Sayaçlar
    public int GgCount { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
