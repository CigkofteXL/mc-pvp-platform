namespace RevoltPvP.Api.Models;

// 11. YEREL TRTIER OVERRIDE TABLOSU (Admin/Staff panelinden verilen Tier'lar için)
public class LocalTierOverride
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Kit { get; set; } = "uhc";
    public string Tier { get; set; } = "HT3";
    public int BonusPoints { get; set; } = 0;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
