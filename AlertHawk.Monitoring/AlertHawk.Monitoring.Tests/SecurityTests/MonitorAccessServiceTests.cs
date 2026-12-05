using AlertHawk.Authentication.Domain.Dto;
using AlertHawk.Monitoring.Domain.Entities;
using AlertHawk.Monitoring.Domain.Interfaces.Services;
using AlertHawk.Monitoring.Tests.Utils;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Monitor = AlertHawk.Monitoring.Domain.Entities.Monitor;

namespace AlertHawk.Monitoring.Tests.SecurityTests;

public class MonitorAccessServiceTests
{
    private const string Token = "user.token";
    private readonly IMonitorGroupService _groupService = Substitute.For<IMonitorGroupService>();
    private readonly IMonitorService _monitorService = Substitute.For<IMonitorService>();

    public MonitorAccessServiceTests()
    {
        _groupService.GetMonitorGroupList(Token).Returns(new List<MonitorGroup>
        {
            new() { Id = 1, Name = "mine", Monitors = new List<Monitor> { new() { Id = 10, Name = "m10" } } }
        });
        _groupService.GetMonitorGroupIdByMonitorId(10).Returns(1);
        _groupService.GetMonitorGroupIdByMonitorId(20).Returns(2);
        _monitorService.GetUserDetailsByToken(Token).Returns(new UserDto(Guid.NewGuid(), "user", "u@x.com", false));
    }

    [Fact]
    public async Task Member_CanAccessOwnGroupAndMonitor()
    {
        var access = TestAccess.Real(_groupService, _monitorService);

        Assert.True(await access.CanAccessGroup(Token, 1));
        Assert.True(await access.CanAccessMonitor(Token, 10));
    }

    [Fact]
    public async Task Member_CannotAccessOtherGroupsOrTheirMonitors()
    {
        var access = TestAccess.Real(_groupService, _monitorService);

        Assert.False(await access.CanAccessGroup(Token, 2));
        Assert.False(await access.CanAccessMonitor(Token, 20));
    }

    [Fact]
    public async Task Admin_CanAccessAnyGroupOrMonitor()
    {
        _monitorService.GetUserDetailsByToken(Token).Returns(new UserDto(Guid.NewGuid(), "admin", "a@x.com", true));
        var access = TestAccess.Real(_groupService, _monitorService);

        Assert.True(await access.CanAccessGroup(Token, 2));
        Assert.True(await access.CanAccessMonitor(Token, 20));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MissingToken_IsDenied(string? token)
    {
        var access = TestAccess.Real(_groupService, _monitorService);

        Assert.False(await access.CanAccessGroup(token, 1));
        Assert.False(await access.CanAccessMonitor(token, 10));
        Assert.False(await access.IsAdmin(token));
    }

    [Fact]
    public async Task AuthServiceFailure_FailsClosed()
    {
        _groupService.GetMonitorGroupList(Token).ThrowsAsync(new HttpRequestException("auth down"));
        _monitorService.GetUserDetailsByToken(Token).ThrowsAsync(new HttpRequestException("auth down"));
        var access = TestAccess.Real(_groupService, _monitorService);

        Assert.False(await access.CanAccessGroup(Token, 1));
        Assert.False(await access.CanAccessMonitor(Token, 10));
    }

    [Fact]
    public async Task UngroupedMonitor_OnlyAdminCanAccess()
    {
        _groupService.GetMonitorGroupIdByMonitorId(30).Returns(0);
        var access = TestAccess.Real(_groupService, _monitorService);

        Assert.False(await access.CanAccessMonitor(Token, 30));
    }

    [Fact]
    public async Task GetAccessibleMonitorIds_ReturnsMonitorsInCallerGroups()
    {
        var access = TestAccess.Real(_groupService, _monitorService);

        var ids = await access.GetAccessibleMonitorIds(Token);

        Assert.Equal(new[] { 10 }, ids);
    }
}
