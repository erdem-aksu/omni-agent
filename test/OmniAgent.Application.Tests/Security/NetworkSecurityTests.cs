using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Shouldly;
using Xunit;

namespace OmniAgent.Security;

public class NetworkSecurityTests
{
    [Fact]
    public void Should_Create_Rfc7636_Pkce_Challenge()
    {
        OAuthPkce.CreateChallenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")
            .ShouldBe("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM");
    }

    [Fact]
    public void Should_Create_Unique_Url_Safe_Pkce_Verifiers()
    {
        var first = OAuthPkce.CreateVerifier();

        first.Length.ShouldBeInRange(43, 128);
        first.ShouldNotContain("=");
        first.ShouldNotBe(OAuthPkce.CreateVerifier());
    }

    [Fact]
    public async Task Should_Reject_Proxied_Request_To_Internal_Target()
    {
        using var client = CreateProxiedClient("127.0.0.1:1");

        var exception = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://169.254.169.254/latest/meta-data"));

        exception.InnerException.ShouldBeOfType<ArgumentException>();
    }

    [Fact]
    public async Task Should_Reject_Proxy_On_Private_Network_Unless_Allowed()
    {
        using var client = CreateProxiedClient(null);

        var exception = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://93.184.215.14/"));

        exception.InnerException.ShouldBeOfType<ArgumentException>();
    }

    [Fact]
    public async Task Should_Connect_To_Allowed_Proxy_For_Public_Target()
    {
        using var client = CreateProxiedClient("127.0.0.1:1");

        var exception = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://93.184.215.14/"));

        exception.InnerException.ShouldBeOfType<SocketException>();
    }

    private static HttpClient CreateProxiedClient(string? allowedPrivateHosts)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Security:AllowPrivateNetworkHosts"] = allowedPrivateHosts })
            .Build();

        var handler = SecurityValidatingSocketsHandler.Create(configuration);
        handler.Proxy = new WebProxy("http://127.0.0.1:1");

        return new HttpClient(handler);
    }
}