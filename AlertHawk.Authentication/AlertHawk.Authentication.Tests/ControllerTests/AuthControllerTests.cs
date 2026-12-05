using AlertHawk.Application.Interfaces;
using AlertHawk.Authentication.Controllers;
using AlertHawk.Authentication.Domain.Custom;
using AlertHawk.Authentication.Domain.Dto;
using AlertHawk.Authentication.Domain.Entities;
using AlertHawk.Authentication.Tests.Builders;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace AlertHawk.Authentication.Tests.ControllerTests;

public class AuthControllerTests
{
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<IJwtTokenService> _mockJwtTokenService;
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _mockUserService = new Mock<IUserService>();
        _mockJwtTokenService = new Mock<IJwtTokenService>();
        _controller = new AuthController(_mockUserService.Object, _mockJwtTokenService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [Fact]
    public async Task PostUserAuth_ValidCredentials_ReturnsOkResultWithToken()
    {
        // Arrange
        Environment.SetEnvironmentVariable("ENABLED_LOGIN_AUTH", "true");
        var userAuth = new UsersBuilder().WithUserAuth();
        var user = new UsersBuilder().WithUserEmailAndAdminIsFalse("");
        var token = "test_token";
        _mockUserService.Setup(x => x.Login(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(user);
        _mockJwtTokenService.Setup(x => x.GenerateToken(It.IsAny<UserDto>())).Returns(token);

        // Act
        var result = await _controller.PostUserAuth(userAuth);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedToken =
            Assert.IsType<string>(okResult.Value?.GetType().GetProperty("token")?.GetValue(okResult.Value));
        Assert.Equal(token, returnedToken);
    }

    [Fact]
    public async Task PostUserAuth_InvalidCredentials_ReturnsBadRequest()
    {
        // Arrange
        Environment.SetEnvironmentVariable("ENABLED_LOGIN_AUTH", "true");
        var userAuth = new UsersBuilder().WithUserAuth();
        _mockUserService.Setup(x => x.Login(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(It.IsAny<UserDto>());

        // Act
        var result = await _controller.PostUserAuth(userAuth);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
        var message = Assert.IsType<Message>(badRequestResult.Value);

        Assert.Equal("Invalid credentials.", message.Content);
    }

    [Fact]
    public async Task PostUserAuth_ExceptionThrown_ReturnsInternalServerError()
    {
        // Arrange
        Environment.SetEnvironmentVariable("ENABLED_LOGIN_AUTH", "true");
        var userAuth = new UsersBuilder().WithUserAuth();
        _mockUserService.Setup(x => x.Login(It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new Exception("Test exception"));

        // Act
        var result = await _controller.PostUserAuth(userAuth);

        // Assert
        var internalServerErrorResult = Assert.IsType<ObjectResult>(result);
        var message = Assert.IsType<Message>(internalServerErrorResult.Value);
        Assert.Equal(500, internalServerErrorResult.StatusCode);
        Assert.Equal("Something went wrong.", message.Content);
    }

    [Fact]
    public async Task RefreshUserToken_ValidToken_ReturnsOk()
    {
        // Arrange
        var token = "validToken";
        var user = new UserDto(Id: Guid.NewGuid(), Username: "testuser", Email: "user@user.com", IsAdmin: false);
        System.Security.Claims.ClaimsPrincipal? principal = null;

        _mockJwtTokenService.Setup(js => js.TryValidateToken("validJwtToken", true, out principal)).Returns(true);
        _mockUserService.Setup(us => us.GetUserByToken("validJwtToken")).ReturnsAsync(user);
        _mockJwtTokenService.Setup(js => js.GenerateToken(It.IsAny<UserDto>())).Returns(token);
        _controller.HttpContext.Request.Headers["Authorization"] = "Bearer validJwtToken";

        // Act
        var result = await _controller.RefreshUserToken();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
    }

    [Fact]
    public async Task RefreshUserToken_InvalidToken_ReturnsBadRequest()
    {
        // Arrange
        System.Security.Claims.ClaimsPrincipal? principal = null;
        _controller.HttpContext.Request.Headers["Authorization"] = "Bearer invalidJwtToken";
        _mockJwtTokenService.Setup(js => js.TryValidateToken("invalidJwtToken", true, out principal)).Returns(false);

        // Act
        var result = await _controller.RefreshUserToken();

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequestResult.StatusCode);
        var response = Assert.IsType<Message>(badRequestResult.Value);
        Assert.Equal("Invalid token.", response.Content);
        _mockUserService.Verify(us => us.GetUserByToken(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task RefreshUserToken_ExceptionThrown_ReturnsInternalServerError()
    {
        // Arrange
        System.Security.Claims.ClaimsPrincipal? principal = null;
        _controller.HttpContext.Request.Headers["Authorization"] = "Bearer validJwtToken";
        _mockJwtTokenService.Setup(js => js.TryValidateToken("validJwtToken", true, out principal)).Returns(true);
        _mockUserService.Setup(us => us.GetUserByToken(It.IsAny<string>())).ThrowsAsync(new Exception());

        // Act
        var result = await _controller.RefreshUserToken();

        // Assert
        var internalServerErrorResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status500InternalServerError, internalServerErrorResult.StatusCode);
        var response = Assert.IsType<Message>(internalServerErrorResult.Value);
        Assert.Equal("Something went wrong.", response.Content);
    }
    
    [Fact]
    public async Task PostUserAuth_DisabledAuth_ReturnsBadRequest()
    {
        var previous = Environment.GetEnvironmentVariable("ENABLED_LOGIN_AUTH");
        try
        {
            Environment.SetEnvironmentVariable("ENABLED_LOGIN_AUTH", "false");
            var response = await _controller.PostUserAuth(new UserAuth());
            Assert.IsType<BadRequestObjectResult>(response);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ENABLED_LOGIN_AUTH", previous);
        }
    }
}