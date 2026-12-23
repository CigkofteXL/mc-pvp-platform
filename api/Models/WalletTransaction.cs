namespace RevoltPvP.Api.Models;

// CÜZDAN HAREKETLERİ (Yükleme, Market, Hediye, Transfer, E-Pin, Kasa)
public class WalletTransaction
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Type { get; set; } = "PURCHASE"; // PURCHASE, GIFT_SENT, GIFT_RECEIVED, TRANSFER_OUT, TRANSFER_IN, REDEEM, SHOPIER, TREASURY
    public int Amount { get; set; } // + giriş, - çıkış
    public int BalanceAfter { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Counterparty { get; set; }
    public string? ReferenceId { get; set; } // Örn: Shopier OrderId, E-Pin kodu, Sipariş No
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
