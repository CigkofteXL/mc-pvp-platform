// Admin & Staff Aksiyon DTO'ları
public class AssignRoleDto
{
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? McGroup { get; set; }
    public string? Server { get; set; } = "all";
}

public class PushCommandDto
{
    public string Command { get; set; } = string.Empty;
    public string? Server { get; set; } = "all";
    public string? IssuedBy { get; set; }
}

public class TreasuryActionDto
{
    public string Target { get; set; } = string.Empty;
    public string Action { get; set; } = "add"; // add, remove, set
    public int Amount { get; set; }
    public string? Issuer { get; set; }
}

public class UpdateTierDto
{
    public string Kit { get; set; } = "uhc";
    public string Tier { get; set; } = "HT3";
    public int Points { get; set; } = 0;
}

public class RedeemCodeDto
{
    public string Username { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class FriendRequestDto
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
}

public class TransferRdDto
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public int Amount { get; set; }
}

public class CreatePunishmentRecordDto
{
    public string Username { get; set; } = string.Empty;
    public string Type { get; set; } = "MUTE";
    public string Reason { get; set; } = string.Empty;
    public string? Duration { get; set; }
    public string? IssuedBy { get; set; }
    public string? Server { get; set; } = "all";
    public bool? IsActive { get; set; }
    public DateTime? ExpiresAt { get; set; }
}

public class CreatePlayerMessageLogDto
{
    public string Username { get; set; } = string.Empty;
    public string? Source { get; set; } = "Minecraft";
    public string? Channel { get; set; } = "global";
    public string Content { get; set; } = string.Empty;
    public DateTime? CreatedAt { get; set; }
}

public class BulkPromoRequestDto
{
    public int Count { get; set; } = 10;
    public int RdAmount { get; set; } = 100;
    public int MaxUses { get; set; } = 1;
    public string? Prefix { get; set; } = "PVP";
    public string? RewardLabel { get; set; }
}

public class UpdateTournamentDto
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? PrizePool { get; set; }
    public string? Sponsor { get; set; }
    public string? Date { get; set; }
    public string? Status { get; set; }
    public int? BracketSize { get; set; }
}
