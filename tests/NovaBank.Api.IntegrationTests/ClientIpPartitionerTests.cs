using System.Net;
using NovaBank.Api.Auth;

namespace NovaBank.Api.IntegrationTests;

public sealed class ClientIpPartitionerTests
{
    [Fact]
    public void NullAddress_ReturnsUnknown()
    {
        Assert.Equal("unknown", ClientIpPartitioner.GetPartitionKey(null));
    }

    [Fact]
    public void IPv4_ReturnsExactAddress()
    {
        Assert.Equal("203.0.113.42", ClientIpPartitioner.GetPartitionKey(IPAddress.Parse("203.0.113.42")));
    }

    [Fact]
    public void IPv4MappedToIPv6_NormalizesToIPv4()
    {
        var mapped = IPAddress.Parse("::ffff:203.0.113.42");

        Assert.Equal("203.0.113.42", ClientIpPartitioner.GetPartitionKey(mapped));
    }

    [Fact]
    public void IPv6_GroupsBySlash64Prefix()
    {
        var first = IPAddress.Parse("2001:db8:abcd:0012:1111:2222:3333:4444");
        var second = IPAddress.Parse("2001:db8:abcd:0012:ffff:eeee:dddd:cccc");
        var otherSubnet = IPAddress.Parse("2001:db8:abcd:0013::1");

        var key1 = ClientIpPartitioner.GetPartitionKey(first);
        var key2 = ClientIpPartitioner.GetPartitionKey(second);
        var key3 = ClientIpPartitioner.GetPartitionKey(otherSubnet);

        Assert.Equal("2001:db8:abcd:12::/64", key1);
        Assert.Equal(key1, key2);
        Assert.NotEqual(key1, key3);
    }

    [Fact]
    public void IPv6Loopback_ReturnsLoopback()
    {
        Assert.Equal("::1", ClientIpPartitioner.GetPartitionKey(IPAddress.IPv6Loopback));
    }
}
