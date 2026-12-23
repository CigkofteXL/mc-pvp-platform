using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;

namespace RevoltPvP.Api.Services;

public interface IAuthService
{
    Task<AuthResponseDto> LoginAsync(LoginDto dto);
    Task<AuthResponseDto> LoginWithoutPasswordAsync(string username);
}

public class AuthService : IAuthService
{
    private static readonly string DummyPasswordHash =
        BCrypt.Net.BCrypt.HashPassword("McPvpPlatform_Timing_Guard_Dummy_Password_2026!");

    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public AuthService(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto)
    {
        var normalizedUser = (dto.Username ?? "").Trim();
        var password = dto.Password ?? "";

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == normalizedUser);
        if (user == null)
        {
            // Timing attack koruması: kullanıcı yoksa da BCrypt süresi harcanır
            BCrypt.Net.BCrypt.Verify(password, DummyPasswordHash);
            return new AuthResponseDto { Success = false, Message = "Kullanıcı adı veya şifre hatalı." };
        }

        bool isValid;
        try
        {
            isValid = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
        }
        catch
        {
            isValid = false;
        }

        if (!isValid)
        {
            return new AuthResponseDto { Success = false, Message = "Kullanıcı adı veya şifre hatalı." };
        }

        if (user.IsWebBanned)
        {
            var reason = string.IsNullOrWhiteSpace(user.WebBanReason) ? "Kural ihlali" : user.WebBanReason;
            return new AuthResponseDto { Success = false, Message = $"Hesabınız web sitesinden yasaklandı. Sebep: {reason}" };
        }

        var token = GenerateJwtToken(user);

        return new AuthResponseDto
        {
            Success = true,
            Message = "Giriş başarılı!",
            Token = token,
            Username = user.Username,
            Role = user.Role,
            Balance = user.Balance,
            IsMediaPlus = user.IsMediaPlus || user.Role.Equals("Medya+", StringComparison.OrdinalIgnoreCase)
        };
    }

    public async Task<AuthResponseDto> LoginWithoutPasswordAsync(string username)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
        if (user == null)
            return new AuthResponseDto { Success = false, Message = "Kullanıcı bulunamadı." };

        if (user.IsWebBanned)
        {
            var reason = string.IsNullOrWhiteSpace(user.WebBanReason) ? "Kural ihlali" : user.WebBanReason;
            return new AuthResponseDto { Success = false, Message = $"Hesabınız web sitesinden yasaklandı. Sebep: {reason}" };
        }

        var token = GenerateJwtToken(user);
        return new AuthResponseDto
        {
            Success = true,
            Message = "Giriş başarılı!",
            Token = token,
            Username = user.Username,
            Role = user.Role,
            Balance = user.Balance,
            IsMediaPlus = user.IsMediaPlus || user.Role.Equals("Medya+", StringComparison.OrdinalIgnoreCase)
        };
    }

    private string GenerateJwtToken(User user)
    {
        var rawKey = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(rawKey) || Encoding.UTF8.GetByteCount(rawKey) < 32)
            throw new InvalidOperationException("Jwt:Key yapılandırılmamış veya en az 32 bayt uzunluğunda değil.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(rawKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("tv", user.TokenVersion.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
