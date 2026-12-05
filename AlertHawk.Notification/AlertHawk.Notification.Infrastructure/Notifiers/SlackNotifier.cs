using AlertHawk.Notification.Domain.Interfaces.Notifiers;
using AlertHawk.Notification.Infrastructure.Utils;
using System.Text;
using System.Text.Json;

namespace AlertHawk.Notification.Infrastructure.Notifiers
{
    public class SlackNotifier : ISlackNotifier
    {
        private readonly HttpClient? _httpClient;

        public SlackNotifier()
        {
        }

        public SlackNotifier(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task SendNotification(string channel, string message, string webHookUrl)
        {
            // Injected clients (unit tests) skip the connect-time DNS check; production path builds a guarded client.
            if (_httpClient is null)
            {
                await EnsureUrlAllowed(webHookUrl);
            }
            else
            {
                EnsureAbsoluteHttpUrl(webHookUrl);
            }

            var ownsClient = _httpClient is null;
            var httpClient = _httpClient ?? CreateGuardedClient();

            try
            {
                var isHealthy = message.Contains("healthy", StringComparison.OrdinalIgnoreCase) ||
                               message.Contains("Success", StringComparison.OrdinalIgnoreCase);
                var hasIssues = message.Contains("has issues", StringComparison.OrdinalIgnoreCase) ||
                               message.Contains("Error", StringComparison.OrdinalIgnoreCase);

                message = isHealthy
                    ? ":white_check_mark: " + message
                    : (hasIssues ? ":x: " + message : message);

                var payload = new
                {
                    channel = channel,
                    text = message
                };

                string jsonPayload = JsonSerializer.Serialize(payload);

                using StringContent content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                using HttpResponseMessage response = await httpClient.PostAsync(webHookUrl, content);

                response.EnsureSuccessStatusCode();
            }
            finally
            {
                if (ownsClient)
                {
                    httpClient.Dispose();
                }
            }
        }

        private static void EnsureAbsoluteHttpUrl(string webHookUrl)
        {
            if (string.IsNullOrWhiteSpace(webHookUrl) ||
                !Uri.TryCreate(webHookUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new OutboundConnectionBlockedException("Webhook URL must be an absolute http(s) URL");
            }
        }

        private static async Task EnsureUrlAllowed(string webHookUrl)
        {
            EnsureAbsoluteHttpUrl(webHookUrl);
            var uri = new Uri(webHookUrl, UriKind.Absolute);
            await OutboundConnectionGuard.ResolveAllowedAsync(uri.DnsSafeHost, CancellationToken.None);
        }

        private static HttpClient CreateGuardedClient() =>
            new(new SocketsHttpHandler
            {
                ConnectCallback = OutboundConnectionGuard.ConnectAsync,
                AllowAutoRedirect = false
            })
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
    }
}
