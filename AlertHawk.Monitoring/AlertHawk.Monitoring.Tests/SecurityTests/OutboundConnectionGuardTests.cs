using System.Net;
using AlertHawk.Monitoring.Infrastructure.Utils;

namespace AlertHawk.Monitoring.Tests.SecurityTests;

public class OutboundConnectionGuardTests
{
    private static readonly IPNetwork[] NoAllowList = [];

    [Theory]
    [InlineData("169.254.169.254")]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("64:ff9b::a9fe:a9fe")]
    [InlineData("fd00:ec2::254")]
    [InlineData("100.100.100.200")]
    [InlineData("224.0.0.1")]
    public void MetadataLoopbackAndLinkLocal_AreAlwaysBlocked(string ip)
    {
        Assert.False(OutboundConnectionGuard.IsAllowed(IPAddress.Parse(ip), blockPrivateNetworks: false, NoAllowList));
    }

    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("172.16.3.4")]
    [InlineData("192.168.1.1")]
    [InlineData("fd12::1")]
    public void PrivateNetworks_AreAllowedByDefault_AndBlockedWhenConfigured(string ip)
    {
        var address = IPAddress.Parse(ip);

        Assert.True(OutboundConnectionGuard.IsAllowed(address, blockPrivateNetworks: false, NoAllowList));
        Assert.False(OutboundConnectionGuard.IsAllowed(address, blockPrivateNetworks: true, NoAllowList));
    }

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("2606:4700:4700::1111")]
    public void PublicAddresses_AreAllowed(string ip)
    {
        Assert.True(OutboundConnectionGuard.IsAllowed(IPAddress.Parse(ip), blockPrivateNetworks: true, NoAllowList));
    }

    [Fact]
    public void AllowList_OverridesBlockedRanges()
    {
        var allow = new[] { IPNetwork.Parse("10.20.0.0/16") };

        Assert.True(OutboundConnectionGuard.IsAllowed(IPAddress.Parse("10.20.1.1"), blockPrivateNetworks: true, allow));
        Assert.False(OutboundConnectionGuard.IsAllowed(IPAddress.Parse("10.30.1.1"), blockPrivateNetworks: true, allow));
    }

    [Fact]
    public async Task ResolveAllowedAsync_RejectsLiteralMetadataAddress()
    {
        await Assert.ThrowsAsync<OutboundConnectionBlockedException>(() =>
            OutboundConnectionGuard.ResolveAllowedAsync("169.254.169.254", CancellationToken.None));
    }

    [Fact]
    public async Task ResolveAllowedAsync_RejectsLocalhostName()
    {
        await Assert.ThrowsAsync<OutboundConnectionBlockedException>(() =>
            OutboundConnectionGuard.ResolveAllowedAsync("localhost", CancellationToken.None));
    }
}
