namespace RevoltPvP.Api.Models;

// 7. PROMOSYON / ÇEKİLİŞ KODLARI (/profile/me, /panel/admin ve /panel/media için)
public class PromoCode
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string RewardLabel { get; set; } = "50 Kredi";
    public int RdAmount { get; set; } = 50;
    public int MaxUses { get; set; } = 25;
    public int CurrentUses { get; set; } = 0;
    public string CreatedBy { get; set; } = "Admin";
    public string UsedByUsersJson { get; set; } = "[]"; // Aynı kişinin 2 kez kullanmasını engeller
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
