namespace AlertHawk.Monitoring.Domain.Interfaces.Services;

/// <summary>
/// Single source of truth for "can the caller touch this monitor / group".
/// Membership comes from the Auth service; admins can access everything.
/// Every check fails closed when the token is missing or the Auth service can't be reached.
/// </summary>
public interface IMonitorAccessService
{
    Task<bool> IsAdmin(string? jwtToken);

    Task<bool> CanAccessGroup(string? jwtToken, int groupId);

    Task<bool> CanAccessMonitor(string? jwtToken, int monitorId);

    /// <summary>Group ids the caller is a member of (does not include admin bypass).</summary>
    Task<IReadOnlySet<int>> GetAccessibleGroupIds(string? jwtToken);

    /// <summary>Monitor ids inside the caller's groups (does not include admin bypass).</summary>
    Task<IReadOnlySet<int>> GetAccessibleMonitorIds(string? jwtToken);
}
