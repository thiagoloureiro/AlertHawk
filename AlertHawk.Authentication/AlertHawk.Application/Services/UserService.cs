using AlertHawk.Application.Interfaces;
using AlertHawk.Authentication.Domain.Dto;
using AlertHawk.Authentication.Domain.Entities;
using AlertHawk.Authentication.Infrastructure.EmailSender;
using AlertHawk.Authentication.Infrastructure.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace AlertHawk.Application.Services;

public class UserService : IUserService
{
    private static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromMinutes(30);

    private readonly IUserRepository _userRepository;

    public UserService(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task Create(UserCreation userCreation)
    {
        await _userRepository.Create(userCreation);
        EmailSender.SendEmail(userCreation.UserEmail, "AlertHawk - Account Creation",
            $"Welcome to AlertHawk, please use your credentials to access the application.");
    }

    public async Task CreateFromAzure(UserCreationFromAzure userCreation)
    {
        var userList = await _userRepository.GetAll();
        if (userList != null && !userList.Any())
        {
            userCreation.IsAdmin = true;
        }

        await _userRepository.CreateFromAzure(userCreation);
    }

    public async Task Update(UserDto userUpdate)
    {
        await _userRepository.Update(userUpdate);
    }

    public async Task Delete(Guid id)
    {
        await _userRepository.Delete(id);
    }

    public async Task RequestPasswordReset(string email)
    {
        var user = await GetByEmail(email);
        if (user == null)
        {
            return;
        }

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var tokenHash = HashResetToken(rawToken);
        var expiresAt = DateTime.UtcNow.Add(PasswordResetLifetime);

        await _userRepository.StorePasswordResetToken(email, tokenHash, expiresAt);

        var frontendBase = (Environment.GetEnvironmentVariable("FRONTEND_URL")
                            ?? Environment.GetEnvironmentVariable("PASSWORD_RESET_URL_BASE")
                            ?? string.Empty).TrimEnd('/');
        var resetLink = string.IsNullOrEmpty(frontendBase)
            ? rawToken
            : $"{frontendBase}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        var body = string.IsNullOrEmpty(frontendBase)
            ? $"A password reset was requested for your AlertHawk account. Use this one-time token within 30 minutes:<br/><br/><code>{rawToken}</code>"
            : $"A password reset was requested for your AlertHawk account. <a href=\"{resetLink}\">Click here to choose a new password</a>. This link expires in 30 minutes.";

        EmailSender.SendEmail(email, "AlertHawk - Password Reset", body);
    }

    public async Task<bool> RedeemPasswordReset(string token, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
        {
            return false;
        }

        var user = await _userRepository.GetByPasswordResetTokenHash(HashResetToken(token));
        if (user == null)
        {
            return false;
        }

        await _userRepository.UpdatePassword(user.Email, newPassword);
        await _userRepository.ClearPasswordResetToken(user.Id);
        // Invalidate any active JWT stored against the account.
        await _userRepository.UpdateUserToken(string.Empty, user.Username.ToLowerInvariant());
        return true;
    }

    public async Task<UserDto?> Login(string email, string password)
    {
        var user = await _userRepository.LoginWithEmail(email, password);

        return user;
    }

    public async Task<UserDto?> Get(Guid id)
    {
        return await _userRepository.Get(id);
    }

    public async Task<UserDto?> GetByEmail(string email)
    {
        return await _userRepository.GetByEmail(email);
    }

    public async Task<UserDto?> GetByUsername(string username)
    {
        return await _userRepository.GetByUsername(username);
    }

    public Task<IEnumerable<UserDto>?> GetAll()
    {
        return _userRepository.GetAll();
    }

    public async Task<UserDto?> GetUserByToken(string? jwtToken)
    {
        return await _userRepository.GetUserByToken(jwtToken);
    }

    public async Task UpdateUserToken(string token, string username)
    {
        await _userRepository.UpdateUserToken(token, username);
    }

    public async Task UpdatePassword(string email, string password)
    {
        await _userRepository.UpdatePassword(email, password);
    }

    public async Task<UserDto?> LoginWithEmail(string email, string userPasswordCurrentPassword)
    {
        var user = await GetByEmail(email);
        if (user != null)
        {
            return await _userRepository.LoginWithEmail(email, userPasswordCurrentPassword);
        }

        return null;
    }

    public async Task UpdateUserDeviceToken(string deviceToken, Guid userId)
    {
        await _userRepository.UpdateUserDeviceToken(deviceToken, userId);
    }

    public async Task UpdateLastLogon(Guid userId, DateTime lastLogon)
    {
        await _userRepository.UpdateLastLogon(userId, lastLogon);
    }

    public async Task<IEnumerable<string>?> GetUserDeviceTokenList(Guid userId)
    {
        return await _userRepository.GetUserDeviceTokenList(userId);
    }

    public async Task<IEnumerable<UserDto>?> GetAllByGroupId(int groupId)
    {
        return await _userRepository.GetAllByGroupId(groupId);
    }

    public async Task<IEnumerable<string>> GetUserDeviceTokenListByGroupId(int groupId)
    {
        var users = await _userRepository.GetAllByGroupId(groupId);
        var lstDeviceTokens = new List<string>();
        
        var userDeviceTokenList = await _userRepository.GetUserDeviceTokenList();

        if (users != null)
        {
            foreach (var user in users)
            {
                var tokenList = userDeviceTokenList.Where(x=> x.Id == user.Id).Select(x=> x.DeviceToken);
                lstDeviceTokens.AddRange(tokenList);
            }
        }

        return lstDeviceTokens;
    }

    private static string HashResetToken(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash);
    }
}
