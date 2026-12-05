using System.Security.Cryptography;
using System.Text;

namespace AlertHawk.Authentication.Helpers;

/// <summary>
/// Shared secret that other AlertHawk services send to prove a call originates from them
/// (configured as INTERNAL_SERVICE_API_KEY on every service).
/// </summary>
public static class InternalServiceKey
{
    public const string HeaderName = "X-AlertHawk-Service-Key";
    public const string ConfigurationKey = "INTERNAL_SERVICE_API_KEY";
    public const int MinimumLength = 32;

    public static bool IsConfigured(string? configuredKey) =>
        !string.IsNullOrEmpty(configuredKey) && configuredKey.Length >= MinimumLength;

    public static bool IsValid(HttpRequest request, string? configuredKey)
    {
        if (!IsConfigured(configuredKey))
        {
            return false;
        }

        var provided = request.Headers[HeaderName].ToString();
        if (string.IsNullOrEmpty(provided))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)),
            SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey!)));
    }
}
