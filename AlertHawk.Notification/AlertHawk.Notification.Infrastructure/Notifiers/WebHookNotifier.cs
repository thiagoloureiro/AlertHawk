using System.Diagnostics.CodeAnalysis;
using AlertHawk.Notification.Domain.Entities;
using AlertHawk.Notification.Domain.Interfaces.Notifiers;
using AlertHawk.Notification.Infrastructure.Utils;
using Polly;
using System.Text;
using System.Text.Json;
using StringContent = System.Net.Http.StringContent;

namespace AlertHawk.Notification.Infrastructure.Notifiers
{
    [ExcludeFromCodeCoverage]
    public class WebHookNotifier : IWebHookNotifier
    {
        public class WebHookRequest
        {
            public int NotificationId { get; set; }
            public int MonitorId { get; set; }
            public string Service { get; set; } = string.Empty;
            public int Region { get; set; }
            public int Environment { get; set; }
            public string URL { get; set; } = string.Empty;
            public int StatusCode { get; set; }
            public string Message { get; set; } = string.Empty;
            public string ReasonPhrase { get; set; } = string.Empty;
            public string IP { get; set; } = string.Empty;
            public int Port { get; set; }
            public bool Success { get; set; }
            public string Body { get; set; } = string.Empty;
        }

        public async Task SendNotification(NotificationSend notification, NotificationWebHook webHook)
        {
            if (string.IsNullOrWhiteSpace(webHook.WebHookUrl) ||
                !Uri.TryCreate(webHook.WebHookUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new OutboundConnectionBlockedException("Webhook URL must be an absolute http(s) URL");
            }

            // Resolve before the request so blocked hosts fail closed without attempting a connection.
            await OutboundConnectionGuard.ResolveAllowedAsync(uri.DnsSafeHost, CancellationToken.None);

            Console.WriteLine($"Sending WebHook notification to {uri.Host}");

            using var handler = new SocketsHttpHandler
            {
                ConnectCallback = OutboundConnectionGuard.ConnectAsync,
                AllowAutoRedirect = false
            };
            using HttpClient httpClient = new(handler) { Timeout = TimeSpan.FromSeconds(30) };

            StringContent? content = null;

            WebHookRequest request = new()
            {
                NotificationId = webHook.NotificationId,
                MonitorId = notification.MonitorId,
                Service = notification.Service,
                Region = notification.Region,
                Message = notification.Message,
                Environment = notification.Environment,
                URL = notification.URL,
                StatusCode = notification.StatusCode,
                ReasonPhrase = notification.ReasonPhrase,
                IP = notification.IP,
                Port = notification.Port,
                Success = notification.Success,
                Body = webHook.Body!
            };

            var body = JsonSerializer.Serialize(request);
            content = new StringContent(body, Encoding.UTF8, "application/json");

            if (webHook.Headers != null)
            {
                foreach (var header in webHook.Headers)
                {
                    if (string.Equals(header.Item1, "Host", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(header.Item1, "Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    httpClient.DefaultRequestHeaders.TryAddWithoutValidation(header.Item1, header.Item2);
                }
            }

            var policy = Policy
                .Handle<HttpRequestException>()
                .OrResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

            await policy.ExecuteAsync(async () =>
            {
                var response = await httpClient.PostAsync(webHook.WebHookUrl, content);
                response.EnsureSuccessStatusCode();
                return response;
            });
        }
    }
}
