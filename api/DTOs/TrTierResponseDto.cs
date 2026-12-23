using System.Text.Json.Serialization;

namespace RevoltPvP.Api.DTOs;

// TRTier API'sinden gelen asıl model
public class TrTierPlayer
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("totalPoints")]
    public int TotalPoints { get; set; }

    [JsonPropertyName("position")]
    public int Position { get; set; }

    [JsonPropertyName("region")]
    public string Region { get; set; } = "TR";

    [JsonPropertyName("title")]
    public TrTierTitle? Title { get; set; }

    [JsonPropertyName("kitTiers")]
    public Dictionary<string, string> KitTiers { get; set; } = new();

    [JsonPropertyName("peakTiers")]
    public Dictionary<string, string> PeakTiers { get; set; } = new();
}

public class TrTierTitle
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("points")]
    public int Points { get; set; }
}

// Sitemizin frontend'ine fırlatacağımız format
public class FormattedLeaderboardItem
{
    public int Rank { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Clan { get; set; } = "[PVP]";
    public string Title { get; set; } = "Dövüşçü";
    public string MainTier { get; set; } = "LT3";
    public string TierColor { get; set; } = string.Empty;
    public int Points { get; set; }
    public Dictionary<string, string> KitTiers { get; set; } = new();
}
