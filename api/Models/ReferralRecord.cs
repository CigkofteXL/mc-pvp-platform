namespace RevoltPvP.Api.Models;

// Oyun İçi /davet (Referral) Ödül Kaydı (Tekrar / Yan Hesap Engelli)
public class ReferralRecord
{
    public int Id { get; set; }
    public string InviterUsername { get; set; } = string.Empty;
    public string InvitedUsername { get; set; } = string.Empty;
    public int InviterRewardRd { get; set; } = 0;
    public int InvitedRewardRd { get; set; } = 0;
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
