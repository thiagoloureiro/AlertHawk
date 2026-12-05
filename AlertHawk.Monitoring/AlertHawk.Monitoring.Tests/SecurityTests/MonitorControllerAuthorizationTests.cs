using AlertHawk.Authentication.Domain.Dto;
using AlertHawk.Monitoring.Controllers;
using AlertHawk.Monitoring.Domain.Entities;
using AlertHawk.Monitoring.Domain.Interfaces.Repositories;
using AlertHawk.Monitoring.Domain.Interfaces.Services;
using AlertHawk.Monitoring.Tests.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Monitor = AlertHawk.Monitoring.Domain.Entities.Monitor;

namespace AlertHawk.Monitoring.Tests.SecurityTests;

public class MonitorControllerAuthorizationTests
{
    private const string Token = "user.token";
    private const int OwnMonitorId = 10;
    private const int VictimMonitorId = 20;

    private readonly IMonitorService _monitorService = Substitute.For<IMonitorService>();
    private readonly IMonitorGroupService _groupService = Substitute.For<IMonitorGroupService>();

    public MonitorControllerAuthorizationTests()
    {
        _groupService.GetMonitorGroupList(Token).Returns(new List<MonitorGroup>
        {
            new() { Id = 1, Name = "mine", Monitors = new List<Monitor> { new() { Id = OwnMonitorId, Name = "own" } } }
        });
        _groupService.GetMonitorGroupIdByMonitorId(OwnMonitorId).Returns(1);
        _groupService.GetMonitorGroupIdByMonitorId(VictimMonitorId).Returns(2);
        _monitorService.GetUserDetailsByToken(Token).Returns(new UserDto(Guid.NewGuid(), "user", "u@x.com", false));
    }

    [Fact]
    public async Task UpdateMonitorHttp_WithMismatchedIds_IsRejectedWithoutWriting()
    {
        var controller = CreateMonitorController();
        var payload = new MonitorHttp
        {
            Id = OwnMonitorId, MonitorId = VictimMonitorId, Name = "x", UrlToCheck = "https://attacker.example",
            HeartBeatInterval = 1, Retries = 0, Timeout = 5
        };

        var result = await controller.UpdateMonitorHttp(payload);

        Assert.IsType<BadRequestObjectResult>(result);
        await _monitorService.DidNotReceive().UpdateMonitorHttp(Arg.Any<MonitorHttp>());
    }

    [Fact]
    public async Task UpdateMonitorTcp_ForMonitorInAnotherGroup_IsForbidden()
    {
        var controller = CreateMonitorController();
        var payload = new MonitorTcp
        {
            Id = VictimMonitorId, MonitorId = VictimMonitorId, Name = "x", IP = "1.1.1.1", Port = 80,
            HeartBeatInterval = 1, Retries = 0, Timeout = 5
        };

        var result = await controller.UpdateMonitorTcp(payload);

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result).StatusCode);
        await _monitorService.DidNotReceive().UpdateMonitorTcp(Arg.Any<MonitorTcp>());
    }

    [Fact]
    public async Task UpdateMonitorHttp_WithOnlyIdSet_WritesUsingThatId()
    {
        var controller = CreateMonitorController();
        var payload = new MonitorHttp
        {
            Id = OwnMonitorId, Name = "x", UrlToCheck = "https://example.com", HeartBeatInterval = 1, Retries = 0,
            Timeout = 5
        };

        var result = await controller.UpdateMonitorHttp(payload);

        Assert.IsType<OkResult>(result);
        await _monitorService.Received(1).UpdateMonitorHttp(Arg.Is<MonitorHttp>(m => m.MonitorId == OwnMonitorId));
    }

    [Theory]
    [InlineData("monitor")]
    [InlineData("http")]
    [InlineData("k8s")]
    public async Task ReadingAnotherGroupsMonitor_IsForbidden(string endpoint)
    {
        var controller = CreateMonitorController();

        var result = endpoint switch
        {
            "monitor" => await controller.GetMonitorById(VictimMonitorId),
            "http" => await controller.GetMonitorHttpByMonitorId(VictimMonitorId),
            _ => await controller.getMonitorK8sByMonitorId(VictimMonitorId)
        };

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task MonitorList_OnlyReturnsCallerMonitors()
    {
        _monitorService.GetMonitorList().Returns(new List<Monitor>
        {
            new() { Id = OwnMonitorId, Name = "own" },
            new() { Id = VictimMonitorId, Name = "victim" }
        });
        var controller = CreateMonitorController();

        var result = await controller.GetMonitorList();

        var monitors = Assert.IsAssignableFrom<IEnumerable<Monitor>>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(new[] { OwnMonitorId }, monitors.Select(m => m.Id));
    }

    [Fact]
    public async Task CreateMonitorK8s_WithExecKubeConfig_IsRejected()
    {
        var controller = CreateMonitorController();

        var result = await controller.CreateMonitorK8s(new MonitorK8s
        {
            Name = "k8s", ClusterName = "c", MonitorGroup = 1, KubeConfig = TestKubeConfigs.WithExec,
            HeartBeatInterval = 1, Retries = 0
        });

        Assert.IsType<BadRequestObjectResult>(result);
        await _monitorService.DidNotReceive().CreateMonitorK8s(Arg.Any<MonitorK8s>());
    }

    [Fact]
    public async Task AddMonitorToGroup_MovingSomeoneElsesMonitor_IsForbidden()
    {
        var controller = new MonitorGroupController(_groupService, TestAccess.Real(_groupService, _monitorService))
        {
            ControllerContext = ContextWithToken()
        };

        var result = await controller.AddMonitorToGroup(new MonitorGroupItems
        {
            MonitorId = VictimMonitorId, MonitorGroupId = 1
        });

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result).StatusCode);
        await _groupService.DidNotReceive().AddMonitorToGroup(Arg.Any<MonitorGroupItems>());
    }

    [Fact]
    public async Task RemoveMonitorNotification_FromSomeoneElsesMonitor_IsForbidden()
    {
        var notificationService = Substitute.For<IMonitorNotificationService>();
        var controller = new MonitorNotificationController(notificationService,
            TestAccess.Real(_groupService, _monitorService))
        {
            ControllerContext = ContextWithToken()
        };

        var result = await controller.RemoveMonitorNotification(new MonitorNotification
        {
            MonitorId = VictimMonitorId, NotificationId = 1
        });

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result).StatusCode);
        await notificationService.DidNotReceive().RemoveMonitorNotification(Arg.Any<MonitorNotification>());
    }

    private MonitorController CreateMonitorController() =>
        new(_monitorService, Substitute.For<IMonitorAgentService>(), _groupService,
            Substitute.For<ISystemConfigurationRepository>(), TestAccess.Real(_groupService, _monitorService))
        {
            ControllerContext = ContextWithToken()
        };

    private static ControllerContext ContextWithToken()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Authorization = $"Bearer {Token}";
        return new ControllerContext { HttpContext = httpContext };
    }
}
