using AlertHawk.Application.Interfaces;
using AlertHawk.Authentication.Domain.Dto;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace AlertHawk.Application.Services;

public class JwtTokenService : IJwtTokenService
{
    private const int DefaultExpiryHours = 24;
    private const int DefaultRefreshGraceHours = 168; // 7 days past expiry
    private readonly string _secret;
    private readonly string? _issuers;
    private readonly string? _audiences;
    private readonly int _expiryHours;
    private readonly int _refreshGraceHours;

    public JwtTokenService(IConfiguration configuration)
    {
        _secret = configuration["Jwt:Key"]
                  ?? throw new InvalidOperationException("Jwt:Key is undefined.");
        if (Encoding.UTF8.GetByteCount(_secret) < 32)
        {
            throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");
        }

        _issuers = configuration["Jwt:Issuers"];
        _audiences = configuration["Jwt:Audiences"];
        _expiryHours = ResolveExpiryHours(configuration["Jwt:ExpiryHours"]);
        _refreshGraceHours = ResolveExpiryHours(configuration["Jwt:RefreshGraceHours"], DefaultRefreshGraceHours);
    }

    public string GenerateToken(UserDto? user)
    {
        var claims = new[]
        {
            new Claim("id", user?.Id.ToString() ?? string.Empty),
            new Claim("givenname", user.Username),
            new Claim("surname", user.Username),
            new Claim("emailaddress", user.Email),
            new Claim("isAdmin", user.IsAdmin.ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            _issuers?.Split(",")[0],
            _audiences?.Split(",")[0],
            claims,
            notBefore: now,
            expires: now.AddHours(_expiryHours),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public bool TryValidateToken(string token, bool allowExpired, out ClaimsPrincipal? principal)
    {
        principal = null;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = _issuers?.Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            ValidateAudience = true,
            ValidAudiences = _audiences?.Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret)),
            RequireExpirationTime = true,
            ValidateLifetime = true,
            // Refresh allows a bounded window past expiry; normal validation stays strict.
            ClockSkew = allowExpired ? TimeSpan.FromHours(_refreshGraceHours) : TimeSpan.Zero,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };

        try
        {
            principal = new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);
            return principal != null;
        }
        catch (SecurityTokenException)
        {
            return false;
        }
    }

    internal static int ResolveExpiryHours(string? configuredValue, int defaultValue = DefaultExpiryHours)
    {
        if (!int.TryParse(configuredValue, out var expiryHours) || expiryHours <= 0)
        {
            return defaultValue;
        }

        return expiryHours;
    }
}
