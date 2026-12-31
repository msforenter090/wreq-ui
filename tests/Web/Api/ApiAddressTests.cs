using Microsoft.Extensions.Configuration;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Api;

public sealed class ApiAddressTests
{
    [Theory]
    [InlineData("http://localhost:5080", "http://localhost:5080/", "http://localhost:5080/mcp")]
    [InlineData("https://example.org/wreq/", "https://example.org/wreq/", "https://example.org/wreq/mcp")]
    [InlineData("https://example.org/wreq", "https://example.org/wreq/", "https://example.org/wreq/mcp")]
    public void The_address_can_have_a_path(string setting, string baseUrl, string mcp)
    {
        var address = Read(setting);

        Assert.Equal((baseUrl, mcp), (address.BaseUrl.AbsoluteUri, address.Mcp.AbsoluteUri));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("localhost:5080")]
    [InlineData("/v1")]
    [InlineData("ftp://localhost")]
    public void Something_else_is_noticed_at_the_start(string? setting) =>
        Assert.Contains("WreqApi:BaseUrl", Assert.Throws<InvalidOperationException>(() => Read(setting)).Message);

    private static ApiAddress Read(string? setting) =>
        ApiAddress.Read(new ConfigurationBuilder().AddInMemoryCollection([new("WreqApi:BaseUrl", setting)]).Build());
}
