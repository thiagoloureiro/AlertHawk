using AlertHawk.Monitoring.Domain.Classes;
using AlertHawk.Monitoring.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AlertHawk.Monitoring.Tests.Utils;

public static class TestAccess
{
    /// <summary>For tests about business behaviour, not authorization.</summary>
    public static IMonitorAccessService AllowAll()
    {
        var mock = new Mock<IMonitorAccessService>();
        mock.Setup(x => x.IsAdmin(It.IsAny<string?>())).ReturnsAsync(true);
        mock.Setup(x => x.CanAccessGroup(It.IsAny<string?>(), It.IsAny<int>())).ReturnsAsync(true);
        mock.Setup(x => x.CanAccessMonitor(It.IsAny<string?>(), It.IsAny<int>())).ReturnsAsync(true);
        return mock.Object;
    }

    /// <summary>Real access rules on top of the test's own service doubles.</summary>
    public static IMonitorAccessService Real(IMonitorGroupService monitorGroupService, IMonitorService monitorService) =>
        new MonitorAccessService(monitorGroupService, monitorService, NullLogger<MonitorAccessService>.Instance);

    public static IMonitorAccessService Real(IMonitorService monitorService) =>
        Real(Mock.Of<IMonitorGroupService>(), monitorService);
}
