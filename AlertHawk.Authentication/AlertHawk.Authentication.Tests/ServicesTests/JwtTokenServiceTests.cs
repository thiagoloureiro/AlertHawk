using AlertHawk.Application.Services;
using AlertHawk.Authentication.Domain.Dto;
using Microsoft.Extensions.Configuration;
using Moq;
using System.IdentityModel.Tokens.Jwt;

namespace AlertHawk.Authentication.Tests.ServicesTests;

public class JwtTokenServiceTests
{
    [Fact]
    public void GenerateToken_DefaultExpiry_IsTwentyFourHours()
    {
        var service = CreateService();
        var user = new UserDto(Guid.NewGuid(), "testuser", "user@example.com", false);

        var before = DateTime.UtcNow;
        var token = service.GenerateToken(user);
        var after = DateTime.UtcNow;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.InRange(jwt.ValidTo, before.AddHours(24).AddSeconds(-1), after.AddHours(24).AddSeconds(1));
        Assert.Equal(user.Email, jwt.Claims.First(c => c.Type == "emailaddress").Value);
        Assert.Equal(user.Id.ToString(), jwt.Claims.First(c => c.Type == "id").Value);
    }

    [Fact]
    public void GenerateToken_ConfiguredExpiryHours_IsHonored()
    {
        var service = CreateService(expiryHours: "2");
        var user = new UserDto(Guid.NewGuid(), "testuser", "user@example.com", false);

        var before = DateTime.UtcNow;
        var token = service.GenerateToken(user);
        var after = DateTime.UtcNow;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.InRange(jwt.ValidTo, before.AddHours(2).AddSeconds(-1), after.AddHours(2).AddSeconds(1));
    }

    [Theory]
    [InlineData(null, 24)]
    [InlineData("", 24)]
    [InlineData("0", 24)]
    [InlineData("-1", 24)]
    [InlineData("abc", 24)]
    [InlineData("8", 8)]
    public void ResolveExpiryHours_FallsBackToTwentyFourWhenInvalid(string? value, int expected)
    {
        Assert.Equal(expected, JwtTokenService.ResolveExpiryHours(value));
    }

    [Fact]
    public void TryValidateToken_ValidToken_ReturnsTrue()
    {
        var service = CreateService();
        var user = new UserDto(Guid.NewGuid(), "testuser", "user@example.com", false);
        var token = service.GenerateToken(user);

        var ok = service.TryValidateToken(token, allowExpired: false, out var principal);

        Assert.True(ok);
        Assert.NotNull(principal);
        Assert.Equal(user.Email, principal!.FindFirst("emailaddress")?.Value);
    }

    [Fact]
    public void TryValidateToken_TamperedToken_ReturnsFalse()
    {
        var service = CreateService();
        var user = new UserDto(Guid.NewGuid(), "testuser", "user@example.com", false);
        var token = service.GenerateToken(user) + "x";

        Assert.False(service.TryValidateToken(token, allowExpired: true, out _));
    }

    private static JwtTokenService CreateService(string? expiryHours = null)
    {
        var mockConfiguration = new Mock<IConfiguration>();
        mockConfiguration.Setup(c => c["Jwt:Key"]).Returns("unit-test-signing-key-that-is-long-enough");
        mockConfiguration.Setup(c => c["Jwt:Issuers"]).Returns("test-issuer");
        mockConfiguration.Setup(c => c["Jwt:Audiences"]).Returns("test-audience");
        mockConfiguration.Setup(c => c["Jwt:ExpiryHours"]).Returns(expiryHours);

        return new JwtTokenService(mockConfiguration.Object);
    }
}
