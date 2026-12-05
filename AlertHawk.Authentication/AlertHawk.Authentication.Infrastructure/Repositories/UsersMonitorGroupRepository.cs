using AlertHawk.Authentication.Domain.Entities;
using AlertHawk.Authentication.Infrastructure.Interfaces;
using Microsoft.Extensions.Configuration;
using System.Diagnostics.CodeAnalysis;

namespace AlertHawk.Authentication.Infrastructure.Repositories;

[ExcludeFromCodeCoverage]
public class UsersMonitorGroupRepository : BaseRepository, IUsersMonitorGroupRepository
{
    public UsersMonitorGroupRepository(IConfiguration configuration) : base(configuration)
    {
    }

    public async Task CreateAsync(UsersMonitorGroup usersMonitorGroup)
    {
        const string sql = "INSERT INTO [dbo].[UsersMonitorGroup] ([Id], [UserId], [GroupMonitorId]) VALUES (@Id, @UserId, @GroupMonitorId)";
        await ExecuteNonQueryAsync(sql, new { usersMonitorGroup.Id, usersMonitorGroup.UserId, usersMonitorGroup.GroupMonitorId });
    }

    public async Task DeleteAllByUserIdAsync(Guid userId)
    {
        const string sql = "delete [dbo].[UsersMonitorGroup] where UserId = @userId";
        await ExecuteNonQueryAsync(sql, new { userId });
    }

    public async Task<IEnumerable<UsersMonitorGroup>> GetAsync(Guid userId)
    {
        const string sql = "SELECT [Id], [UserId], [GroupMonitorId] FROM [dbo].[UsersMonitorGroup] where UserId = @userId";
        return await ExecuteQueryAsyncWithParameters<UsersMonitorGroup>(sql, new { userId }) ?? Array.Empty<UsersMonitorGroup>();
    }

    public async Task<bool> GroupHasMembersAsync(int groupMonitorId)
    {
        const string sql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [dbo].[UsersMonitorGroup] WHERE GroupMonitorId = @groupMonitorId) THEN 1 ELSE 0 END";
        return await ExecuteQueryFirstOrDefaultAsync<int>(sql, new { groupMonitorId }) == 1;
    }

    public async Task DeleteAllByGroupMonitorIdAsync(int groupMonitorId)
    {
        const string sql = "delete [dbo].[UsersMonitorGroup] where GroupMonitorId = @groupMonitorId";
        await ExecuteNonQueryAsync(sql, new { groupMonitorId });
    }
}