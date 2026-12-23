namespace RevoltPvP.Api.Models;

// OYUNCU SON KARŞILAŞMALAR KAYDI (/profile/[user] için Duel & UHC maç geçmişi)
public class PlayerMatchRecord
{
    public int Id { get; set; }
    public string? MatchCode { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Server { get; set; } = "duel"; // duel, uhc
    public string Mode { get; set; } = "1v1 Arena"; // 1v1 PotPvP, Solo UHC, vb.
    public string Opponent { get; set; } = "Rakip";
    public string Result { get; set; } = "GALİBİYET"; // GALİBİYET, MAĞLUBİYET, BERABERE
    public string Score { get; set; } = "-"; // Örn: "2 - 1" veya "6 Kill (#1)"
    public string? EloChange { get; set; } // Örn: "+18 ELO" veya "-12 ELO"
    public DateTime PlayedAt { get; set; } = DateTime.UtcNow;
}
