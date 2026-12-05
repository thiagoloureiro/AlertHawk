using AlertHawk.Monitoring.Domain.Entities;
using AlertHawk.Monitoring.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace AlertHawk.Monitoring.Domain.Classes;

public class MonitorAccessService : IMonitorAccessService
{
    private readonly IMonitorGroupService _monitorGroupService;
    private readonly IMonitorService _monitorService;
    private readonly ILogger<MonitorAccessService> _logger;

    // Registered as scoped, so these memoize the Auth round-trips for the lifetime of one request.
    private string? _cachedToken;
    private List<MonitorGroup>? _cachedGroups;
    private bool? _cachedIsAdmin;

    public MonitorAccessService(IMonitorGroupService monitorGroupService, IMonitorService monitorService,
        ILogger<MonitorAccessService> logger)
    {
        _monitorGroupService = monitorGroupService;
        _monitorService = monitorService;
        _logger = logger;
    }

    public async Task<bool> IsAdmin(string? jwtToken)
    {
        if (string.IsNullOrEmpty(jwtToken))
        {
            return false;
        }

        ResetCacheIfTokenChanged(jwtToken);
        if (_cachedIsAdmin.HasValue)
        {
            return _cachedIsAdmin.Value;
        }

        try
        {
            var user = await _monitorService.GetUserDetailsByToken(jwtToken);
            _cachedIsAdmin = user is { IsAdmin: true };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not resolve admin status from the Auth service; denying admin access");
            _cachedIsAdmin = false;
        }

        return _cachedIsAdmin.Value;
    }

    public async Task<bool> CanAccessGroup(string? jwtToken, int groupId)
    {
        if (string.IsNullOrEmpty(jwtToken) || groupId <= 0)
        {
            return false;
        }

        var groupIds = await GetAccessibleGroupIds(jwtToken);
        return groupIds.Contains(groupId) || await IsAdmin(jwtToken);
    }

    public async Task<bool> CanAccessMonitor(string? jwtToken, int monitorId)
    {
        if (string.IsNullOrEmpty(jwtToken) || monitorId <= 0)
        {
            return false;
        }

        var monitorGroupId = await _monitorGroupService.GetMonitorGroupIdByMonitorId(monitorId);
        if (monitorGroupId > 0 && (await GetAccessibleGroupIds(jwtToken)).Contains(monitorGroupId))
        {
            return true;
        }

        return await IsAdmin(jwtToken);
    }

    public async Task<IReadOnlySet<int>> GetAccessibleGroupIds(string? jwtToken)
    {
        var groups = await GetGroups(jwtToken);
        return groups.Select(g => g.Id).ToHashSet();
    }

    public async Task<IReadOnlySet<int>> GetAccessibleMonitorIds(string? jwtToken)
    {
        var groups = await GetGroups(jwtToken);
        return groups.SelectMany(g => g.Monitors ?? Enumerable.Empty<Entities.Monitor>())
            .Select(m => m.Id)
            .ToHashSet();
    }

    private async Task<List<MonitorGroup>> GetGroups(string? jwtToken)
    {
        if (string.IsNullOrEmpty(jwtToken))
        {
            return new List<MonitorGroup>();
        }

        ResetCacheIfTokenChanged(jwtToken);
        if (_cachedGroups != null)
        {
            return _cachedGroups;
        }

        try
        {
            var groups = await _monitorGroupService.GetMonitorGroupList(jwtToken);
            _cachedGroups = groups?.ToList() ?? new List<MonitorGroup>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not resolve group membership from the Auth service; denying access");
            _cachedGroups = new List<MonitorGroup>();
        }

        return _cachedGroups;
    }

    private void ResetCacheIfTokenChanged(string jwtToken)
    {
        if (_cachedToken == jwtToken)
        {
            return;
        }

        _cachedToken = jwtToken;
        _cachedGroups = null;
        _cachedIsAdmin = null;
    }
}
