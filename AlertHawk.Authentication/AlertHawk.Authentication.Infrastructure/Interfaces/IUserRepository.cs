using AlertHawk.Authentication.Domain.Dto;
using AlertHawk.Authentication.Domain.Entities;

namespace AlertHawk.Authentication.Infrastructure.Interfaces;

public interface IUserRepository
{
    Task Create(UserCreation userCreation);

    Task CreateFromAzure(UserCreationFromAzure userCreation);

    Task Update(UserDto userUpdate);

    Task EnsurePasswordResetColumnsExistAsync();

    Task StorePasswordResetToken(string email, string tokenHash, DateTime expiresAt);

    Task<UserDto?> GetByPasswordResetTokenHash(string tokenHash);

    Task ClearPasswordResetToken(Guid userId);

    Task<UserDto?> Get(Guid id);

    Task<UserDto?> GetByEmail(string email);

    Task<UserDto?> GetByUsername(string username);

    Task<IEnumerable<UserDto>?> GetAll();

    Task Delete(Guid id);

    Task<UserDto?> GetUserByToken(string? jwtToken);

    Task UpdateUserToken(string token, string username);

    Task UpdatePassword(string email, string password);

    Task<UserDto?> LoginWithEmail(string email, string userPasswordCurrentPassword);
    Task UpdateUserDeviceToken(string deviceToken, Guid userId);
    Task UpdateLastLogon(Guid userId, DateTime lastLogon);
    Task<IEnumerable<string>?> GetUserDeviceTokenList(Guid userId);
    Task<IEnumerable<UserDto>?> GetAllByGroupId(int groupId);
    Task<IEnumerable<UserDeviceToken>?> GetUserDeviceTokenList();
}