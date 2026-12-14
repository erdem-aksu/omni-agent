using System;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using OmniAgent.Agents.Jobs;
using OmniAgent.Nodes;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class DockerConnectionSecurityTests
{
    [Theory]
    [InlineData("npipe://./pipe/docker_engine", true)]
    [InlineData("unix:///var/run/docker.sock", true)]
    [InlineData("http://127.0.0.1:2375", true)]
    [InlineData("tcp://localhost:2375", true)]
    [InlineData("https://docker-host:2376", true)]
    [InlineData("http://192.168.1.10:2375", false)]
    [InlineData("tcp://docker-host:2375", false)]
    public void Should_Allow_Plain_Text_Only_For_Loopback(string host, bool allowed) =>
        DockerEndpointPolicy.IsAllowed(host).ShouldBe(allowed);

    [Fact]
    public void Should_Trust_Only_Server_Certificates_Of_The_Node_Authority()
    {
        using var authority = CreateAuthority();
        using var otherAuthority = CreateAuthority();
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=docker-host", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var server = request.Create(authority, authority.NotBefore, authority.NotAfter, [1]);

        IsValid(server, authority, SslPolicyErrors.RemoteCertificateChainErrors).ShouldBeTrue();
        IsValid(server, otherAuthority, SslPolicyErrors.RemoteCertificateChainErrors).ShouldBeFalse();
        IsValid(server, authority, SslPolicyErrors.RemoteCertificateNameMismatch).ShouldBeFalse();
    }

    private static bool IsValid(X509Certificate2 server, X509Certificate2 authority, SslPolicyErrors errors) =>
        NodeDockerClientFactory.IsServerCertificateValid(server, errors, [authority]);

    private static X509Certificate2 CreateAuthority()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=test-ca", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));

        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}