// Market Satın Alma & Hediye DTO (Sunucu Kataloğu ile Doğrulanır)
public class QuickBuyDto
{
    public string Username { get; set; } = string.Empty;
    public string? TargetUsername { get; set; }
    public bool IsGift { get; set; } = false;
    public string? ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Price { get; set; }
    public string? BillingCycle { get; set; }
    public string? GrantRole { get; set; }
    public string? ServerCommand { get; set; }
    public string? CreatorCode { get; set; }
}
