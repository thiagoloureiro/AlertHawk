using AlertHawk.Authentication.Domain.Dto;
using System.Security.Claims;

namespace AlertHawk.Application.Interfaces;

public interface IJwtTokenService
{
    string GenerateToken(UserDto? user);

    /// <summary>
    /// Cryptographically validates a JWT. When <paramref name="allowExpired"/> is true,
    /// signature/issuer/audience are still checked but lifetime may be within the refresh grace window.
    /// </summary>
    bool TryValidateToken(string token, bool allowExpired, out ClaimsPrincipal? principal);
}
