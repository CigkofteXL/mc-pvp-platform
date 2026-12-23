using System.ComponentModel.DataAnnotations;

namespace RevoltPvP.Api.DTOs;

public class LoginDto
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public class AuthResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Token { get; set; }
    public string? Username { get; set; }
    public string? Role { get; set; }
    public int Balance { get; set; } = 0;
    public bool IsMediaPlus { get; set; } = false;
}

public class UpdateProfileDto
{
    public string? DiscordTag { get; set; }
    public string? Bio { get; set; }
    public string? FavoriteKit { get; set; }
    public string? CustomTitle { get; set; }
    public string? Youtube { get; set; }
    public string? Twitch { get; set; }
    public string? Tiktok { get; set; }
}

public class UserProfileDto
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int Balance { get; set; } = 0;
    public bool IsMediaPlus { get; set; } = false;
    public string? DiscordId { get; set; }
    public string? DiscordTag { get; set; }
    public string? Bio { get; set; }
    public string? FavoriteKit { get; set; }
    public string? CustomTitle { get; set; }
    public string? Youtube { get; set; }
    public string? Twitch { get; set; }
    public string? Tiktok { get; set; }
    public int GgCount { get; set; }
}

public class DiscordTokenResponse
{
    public string access_token { get; set; } = string.Empty;
    public string token_type { get; set; } = string.Empty;
}

public class DiscordUserResponse
{
    public string id { get; set; } = string.Empty;
    public string username { get; set; } = string.Empty;
    public string? email { get; set; }
}
