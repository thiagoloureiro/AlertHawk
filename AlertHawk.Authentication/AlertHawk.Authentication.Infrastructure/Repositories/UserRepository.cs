using AlertHawk.Authentication.Domain.Dto;
using AlertHawk.Authentication.Domain.Entities;
using AlertHawk.Authentication.Infrastructure.Helpers;
using AlertHawk.Authentication.Infrastructure.Interfaces;
using Dapper;
using Microsoft.Extensions.Configuration;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace AlertHawk.Authentication.Infrastructure.Repositories;

[ExcludeFromCodeCoverage]
public class UserRepository : BaseRepository, IUserRepository
{
    private readonly IUsersMonitorGroupRepository _usersMonitorGroupRepository;

    public UserRepository(IConfiguration configuration,
        IUsersMonitorGroupRepository usersMonitorGroupRepository) : base(configuration)
    {
        _usersMonitorGroupRepository = usersMonitorGroupRepository;
    }

    public async Task<UserDto?> Get(Guid id)
    {
        const string sql =
            "SELECT Id, Email, Username, IsAdmin, CreatedAt, UpdatedAt, LastLogon  FROM Users WHERE Id = @Id";
        var user = await ExecuteQueryFirstOrDefaultAsync<User>(sql, new { Id = id });
        return user == null ? null : new UserDto(user.Id, user.Username, user.Email, user.IsAdmin, user.LastLogon);
    }

    public async Task<UserDto?> GetByEmail(string email)
    {
        const string sql =
            "SELECT Id, Email, Username, IsAdmin, CreatedAt, UpdatedAt, LastLogon  FROM Users WHERE LOWER(Email) = LOWER(@Email)";
        var user = await ExecuteQueryFirstOrDefaultAsync<User>(sql,
            new { Email = email.ToLower(CultureInfo.InvariantCulture) });
        return user == null ? null : new UserDto(user.Id, user.Username, user.Email, user.IsAdmin, user.LastLogon);
    }

    public async Task<UserDto?> GetByUsername(string username)
    {
        const string sql =
            "SELECT Id, Email, Username, IsAdmin, CreatedAt, UpdatedAt, LastLogon  FROM Users WHERE LOWER(Username) = LOWER(@Username)";
        var user = await ExecuteQueryFirstOrDefaultAsync<User>(sql,
            new { Username = username.ToLower(CultureInfo.InvariantCulture) });
        return user == null ? null : new UserDto(user.Id, user.Username, user.Email, user.IsAdmin, user.LastLogon);
    }

    public async Task<IEnumerable<UserDto>?> GetAll()
    {
        const string sql = "SELECT Id, Email, Username, IsAdmin, CreatedAt, UpdatedAt, LastLogon FROM Users";
        var user = await ExecuteQueryAsync<User>(sql);
        return user?.Select(u => new UserDto(u.Id, u.Username, u.Email, u.IsAdmin, u.LastLogon)).ToList();
    }

    public async Task Delete(Guid id)
    {
        await _usersMonitorGroupRepository.DeleteAllByUserIdAsync(id);

        const string sql = "DELETE FROM Users WHERE Id = @Id";
        await ExecuteNonQueryAsync(sql, new { Id = id });
    }

    public async Task<UserDto?> GetUserByToken(string? jwtToken)
    {
        const string sql = "SELECT Id, Username, Email, IsAdmin, LastLogon FROM Users WHERE Token = @jwtToken";
        var user = await ExecuteQueryFirstOrDefaultAsync<User>(sql, new { jwtToken });
        return user == null ? null : new UserDto(user.Id, user.Username, user.Email, user.IsAdmin, user.LastLogon);
    }

    public async Task UpdateUserToken(string token, string username)
    {
        const string sql = "UPDATE Users SET Token = @token WHERE LOWER(Username) = @username";
        await ExecuteNonQueryAsync(sql, new { token, username });
    }

    public async Task UpdatePassword(string email, string password)
    {
        var salt = PasswordHasher.GenerateSalt();
        var hashedPassword = PasswordHasher.HashPassword(password, salt);

        const string sql = "UPDATE Users SET Password = @hashedPassword, Salt = @salt WHERE LOWER(email) = @email";

        await ExecuteNonQueryAsync(sql, new { email, hashedPassword, salt });
    }

    public async Task<UserDto?> LoginWithEmail(string email, string password)
    {
        const string sql =
            "SELECT Id, Email, Username, IsAdmin, Password, Salt, CreatedAt, UpdatedAt, LastLogon  FROM Users WHERE LOWER(email) = LOWER(@email)";
        var user = await ExecuteQueryFirstOrDefaultAsync<User>(sql,
            new { email = email.ToLower(CultureInfo.InvariantCulture) });

        if (user is null || string.IsNullOrEmpty(user.Password) || string.IsNullOrEmpty(user.Salt))
        {
            PasswordHasher.VerifyDummyPassword(password);
            return null;
        }

        if (!PasswordHasher.VerifyPassword(password, user.Password, user.Salt))
        {
            return null;
        }

        return new UserDto(user.Id, user.Username, user.Email, user.IsAdmin, user.LastLogon);
    }

    public async Task<IEnumerable<string>?> GetUserDeviceTokenList(Guid userId)
    {
        const string sql = "SELECT DeviceToken FROM UserDeviceToken WHERE Id = @userId";
        var list = await ExecuteQueryAsyncWithParameters<string>(sql, new { userId });
        return list;
    }
    
    public async Task<IEnumerable<UserDeviceToken>?> GetUserDeviceTokenList()
    {
        const string sql = "SELECT Id, DeviceToken FROM UserDeviceToken";
        var list = await ExecuteQueryAsync<UserDeviceToken>(sql);
        return list;
    }

    public async Task<IEnumerable<UserDto>?> GetAllByGroupId(int groupId)
    {
        const string sql = "SELECT u.Id, u.Email, u.Username, u.IsAdmin, u.CreatedAt, u.UpdatedAt, u.LastLogon FROM Users u " +
                          "JOIN UsersMonitorGroup umg ON u.Id = umg.UserId " +
                          "WHERE umg.GroupMonitorId = @groupId";
        var list = await ExecuteQueryAsyncWithParameters<User>(sql, new { groupId });
        return list?.Select(u => new UserDto(u.Id, u.Username, u.Email, u.IsAdmin, u.LastLogon)).ToList();
    }

    public async Task UpdateLastLogon(Guid userId, DateTime lastLogon)
    {
        const string sql = "UPDATE Users SET LastLogon = @LastLogon WHERE Id = @Id";
        await ExecuteNonQueryAsync(sql, new { Id = userId, LastLogon = lastLogon });
    }

    public async Task UpdateUserDeviceToken(string deviceToken, Guid userId)
    {
        var userTokenList = await GetUserDeviceTokenList(userId);
        if (userTokenList != null && userTokenList.Contains(deviceToken))
        {
            return;
        }
        
        const string sql = "INSERT INTO UserDeviceToken (Id, DeviceToken) VALUES (@UserId, @deviceToken)";
        await ExecuteNonQueryAsync(sql, new { userId, deviceToken });
    }

    public async Task Create(UserCreation userCreation)
    {
        string checkExistingUserSql = "SELECT Id FROM Users WHERE LOWER(Email) = @Email";
        var existingUser = await ExecuteQueryFirstOrDefaultAsync<Guid?>(checkExistingUserSql, new
        {
            Email = userCreation.UserEmail.ToLower(CultureInfo.InvariantCulture)
        });

        if (existingUser.HasValue)
        {
            throw new InvalidOperationException("The email is already registered, please choose another.");
        }

        var salt = PasswordHasher.GenerateSalt();
        var hashedPassword = PasswordHasher.HashPassword(userCreation.Password, salt);

        const string insertUserSql = @"
            INSERT INTO Users (Id, Username, Email, Password, Salt, IsAdmin, CreatedAt)
            VALUES (NEWID(), @Username, @Email, @Password, @Salt, @IsAdmin, @CreatedAt)";

        await ExecuteNonQueryAsync(insertUserSql, new
        {
            userCreation.Username,
            Email = userCreation.UserEmail.ToLower(CultureInfo.InvariantCulture),
            Password = hashedPassword,
            Salt = salt,
            isAdmin = false,
            CreatedAt = DateTime.UtcNow
        });
    }

    public async Task CreateFromAzure(UserCreationFromAzure userCreation)
    {
        const string insertUserSql = @"
            INSERT INTO Users (Id, Username, Email, IsAdmin, CreatedAt)
            VALUES (NEWID(), @Username, @Email, @IsAdmin, @CreatedAt)";

        await ExecuteNonQueryAsync(insertUserSql, new
        {
            userCreation.Username,
            Email = userCreation.Email.ToLower(CultureInfo.InvariantCulture),
            CreatedAt = DateTime.UtcNow,
            userCreation.IsAdmin
        });
    }

    public async Task Update(UserDto userUpdate)
    {
        bool updateUsername = !string.IsNullOrWhiteSpace(userUpdate.Username);
        bool updateEmail = !string.IsNullOrWhiteSpace(userUpdate.Email);

        var parameters = new DynamicParameters();
        parameters.Add("Id", userUpdate.Id);

        // Check if the new username or email is already taken by another user
        if (updateUsername || updateEmail)
        {
            var conditions = new List<string>();

            if (updateUsername)
            {
                conditions.Add("LOWER(Username) = LOWER(@Username)");
                parameters.Add("Username", userUpdate.Username);
            }

            var checkUserSql = $@"
                SELECT Id
                FROM Users
                WHERE ({string.Join(" OR ", conditions)})
                AND Id != @Id";

            var existingUser = await ExecuteQueryFirstOrDefaultAsync<Guid?>(checkUserSql, parameters);
            if (existingUser.HasValue)
            {
                throw new InvalidOperationException("Email already exists.");
            }

            if (updateEmail)
            {
                conditions.Add("LOWER(Email) = LOWER(@Email)");
                parameters.Add("Email", userUpdate.Email.ToLower(CultureInfo.InvariantCulture));
            }

            existingUser = await ExecuteQueryFirstOrDefaultAsync<Guid?>(checkUserSql, parameters);
            if (existingUser.HasValue)
            {
                throw new InvalidOperationException("Email already exists.");
            }
        }

        var updateFields = new List<string>();
        if (updateUsername)
        {
            updateFields.Add("Username = @Username");
            parameters.Add("Username", userUpdate.Username);
        }

        if (updateEmail)
        {
            updateFields.Add("Email = @Email");
            parameters.Add("Email", userUpdate.Email?.ToLower(CultureInfo.InvariantCulture));
        }

        if (updateFields.Count != 0)
        {
            updateFields.Add("UpdatedAt = @UpdatedAt");
            updateFields.Add("IsAdmin = @IsAdmin");
            parameters.Add("UpdatedAt", DateTime.UtcNow);
            parameters.Add("IsAdmin", userUpdate.IsAdmin);

            var updateSql = $"UPDATE Users SET {string.Join(", ", updateFields)} WHERE Id = @Id";
            await ExecuteNonQueryAsync(updateSql, parameters);
        }
    }

    public async Task EnsurePasswordResetColumnsExistAsync()
    {
        const string sql = @"
IF COL_LENGTH('dbo.Users', 'PasswordResetTokenHash') IS NULL
BEGIN
    ALTER TABLE [dbo].[Users] ADD [PasswordResetTokenHash] NVARCHAR(128) NULL;
END
IF COL_LENGTH('dbo.Users', 'PasswordResetTokenExpiry') IS NULL
BEGIN
    ALTER TABLE [dbo].[Users] ADD [PasswordResetTokenExpiry] DATETIME2 NULL;
END";
        await ExecuteNonQueryAsync(sql, new { });
    }

    public async Task StorePasswordResetToken(string email, string tokenHash, DateTime expiresAt)
    {
        const string sql = @"
UPDATE [Users]
SET PasswordResetTokenHash = @tokenHash,
    PasswordResetTokenExpiry = @expiresAt,
    UpdatedAt = @updatedAt
WHERE LOWER(Email) = LOWER(@email) AND Password IS NOT NULL";

        await ExecuteNonQueryAsync(sql, new
        {
            email = email.ToLower(CultureInfo.InvariantCulture),
            tokenHash,
            expiresAt,
            updatedAt = DateTime.UtcNow
        });
    }

    public async Task<UserDto?> GetByPasswordResetTokenHash(string tokenHash)
    {
        const string sql = @"
SELECT Id, Email, Username, IsAdmin, LastLogon
FROM Users
WHERE PasswordResetTokenHash = @tokenHash
  AND PasswordResetTokenExpiry IS NOT NULL
  AND PasswordResetTokenExpiry > @now
  AND Password IS NOT NULL";

        var user = await ExecuteQueryFirstOrDefaultAsync<User>(sql, new
        {
            tokenHash,
            now = DateTime.UtcNow
        });

        return user == null ? null : new UserDto(user.Id, user.Username, user.Email, user.IsAdmin, user.LastLogon);
    }

    public async Task ClearPasswordResetToken(Guid userId)
    {
        const string sql = @"
UPDATE [Users]
SET PasswordResetTokenHash = NULL,
    PasswordResetTokenExpiry = NULL,
    UpdatedAt = @updatedAt
WHERE Id = @userId";

        await ExecuteNonQueryAsync(sql, new { userId, updatedAt = DateTime.UtcNow });
    }
}