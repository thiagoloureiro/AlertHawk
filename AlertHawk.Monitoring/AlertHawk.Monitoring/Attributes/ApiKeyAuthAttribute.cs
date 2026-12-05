using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace AlertHawk.Monitoring.Attributes;

[ExcludeFromCodeCoverage]
public class ApiKeyAuthAttribute : Attribute, IAsyncActionFilter
{
    private const string HeaderName = "ApiKey";
    private const string ConfigurationKey = "ApiKey";
    private const int MinimumLength = 32;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var potentialApiKey) ||
            string.IsNullOrEmpty(potentialApiKey))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var apiKey = configuration.GetValue<string>(ConfigurationKey);

        if (string.IsNullOrEmpty(apiKey) || apiKey.Length < MinimumLength ||
            string.Equals(apiKey, "apikey", StringComparison.OrdinalIgnoreCase))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var provided = Encoding.UTF8.GetBytes(potentialApiKey.ToString());
        var expected = Encoding.UTF8.GetBytes(apiKey);
        if (provided.Length != expected.Length ||
            !CryptographicOperations.FixedTimeEquals(provided, expected))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        await next();
    }
}
