using System.Net;
using System.Net.Sockets;

namespace AlertHawk.Notification.Infrastructure.Utils;

public class OutboundConnectionBlockedException(string message) : Exception(message);

/// <summary>
/// Validates the resolved IP of every outbound connection made on behalf of a user-configured target
/// (HTTP/TCP/K8s monitors). Checking at connect time, after DNS resolution, also covers redirects and
/// DNS rebinding.
///
/// Always blocked: loopback, link-local (incl. cloud metadata endpoints), unspecified, multicast, reserved.
/// Blocked when SSRF_BLOCK_PRIVATE_NETWORKS=true: RFC1918, CGNAT (100.64/10) and IPv6 ULA.
/// SSRF_ALLOWED_NETWORKS (comma-separated CIDRs) overrides both lists.
/// </summary>
public static class OutboundConnectionGuard
{
    private static readonly IPNetwork[] AlwaysBlocked =
    [
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("100.100.100.200/32"),
        IPNetwork.Parse("224.0.0.0/4"),
        IPNetwork.Parse("240.0.0.0/4"),
        IPNetwork.Parse("::/128"),
        IPNetwork.Parse("::1/128"),
        IPNetwork.Parse("fe80::/10"),
        IPNetwork.Parse("fd00:ec2::254/128"),
        IPNetwork.Parse("ff00::/8"),
    ];

    private static readonly IPNetwork[] PrivateNetworks =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("fc00::/7"),
    ];

    private static readonly IPNetwork Nat64 = IPNetwork.Parse("64:ff9b::/96");
    private static readonly IPNetwork SixToFour = IPNetwork.Parse("2002::/16");

    private static readonly Lazy<(bool BlockPrivate, IPNetwork[] Allowed)> Policy = new(LoadPolicy);

    public static bool IsAllowed(IPAddress address) =>
        IsAllowed(address, Policy.Value.BlockPrivate, Policy.Value.Allowed);

    public static bool IsAllowed(IPAddress address, bool blockPrivateNetworks, IReadOnlyCollection<IPNetwork> allowedNetworks)
    {
        var normalized = Normalize(address);

        if (allowedNetworks.Any(n => n.Contains(normalized)))
        {
            return true;
        }

        if (AlwaysBlocked.Any(n => n.Contains(normalized)) || normalized.Equals(IPAddress.Broadcast))
        {
            return false;
        }

        return !blockPrivateNetworks || !PrivateNetworks.Any(n => n.Contains(normalized));
    }

    public static async Task<IPAddress[]> ResolveAllowedAsync(string host, CancellationToken cancellationToken)
    {
        var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken);

        if (addresses.Length == 0)
        {
            throw new OutboundConnectionBlockedException($"Could not resolve host '{host}'");
        }

        // Reject the whole host if any record is blocked, so a mixed public/internal answer can't be used to pivot.
        var blocked = addresses.FirstOrDefault(a => !IsAllowed(a));
        if (blocked != null)
        {
            throw new OutboundConnectionBlockedException(
                $"Connection to '{host}' ({blocked}) is blocked by the outbound connection policy");
        }

        return addresses;
    }

    /// <summary>Plug into SocketsHttpHandler.ConnectCallback.</summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var addresses = await ResolveAllowedAsync(context.DnsEndPoint.Host, cancellationToken);

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static IPAddress Normalize(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();
            if (Nat64.Contains(address))
            {
                return new IPAddress(bytes[12..16]);
            }

            if (SixToFour.Contains(address))
            {
                return new IPAddress(bytes[2..6]);
            }
        }

        return address;
    }

    private static (bool, IPNetwork[]) LoadPolicy()
    {
        var blockPrivate = string.Equals(Environment.GetEnvironmentVariable("SSRF_BLOCK_PRIVATE_NETWORKS"), "true",
            StringComparison.OrdinalIgnoreCase);

        var allowed = (Environment.GetEnvironmentVariable("SSRF_ALLOWED_NETWORKS") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(IPNetwork.Parse)
            .ToArray();

        return (blockPrivate, allowed);
    }
}
