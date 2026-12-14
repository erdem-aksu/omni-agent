using System;
using System.Linq;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Docker.DotNet;
using Docker.DotNet.X509;
using OmniAgent.Nodes;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Agents.Jobs;

public static class NodeDockerClientFactory
{
    public static DockerClient CreateClient(Node node, IStringEncryptionService stringEncryptionService)
    {
        var endpoint = new Uri(node.Host!);

        if (!DockerEndpointPolicy.IsAllowed(endpoint))
        {
            throw new InvalidOperationException($"Docker host '{endpoint}' is not allowed. Use https, npipe, unix or a loopback address.");
        }

        if (endpoint.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(node.Config))
        {
            var certificates = X509CertificateLoader.LoadPkcs12Collection(
                Convert.FromBase64String(stringEncryptionService.Decrypt(node.Config)!),
                null
            );
            var authorities = new X509Certificate2Collection(certificates.Where(x => !x.HasPrivateKey).ToArray());

            return new DockerClientConfiguration(
                endpoint,
                new CertificateCredentials(certificates.First(x => x.HasPrivateKey))
                {
                    ServerCertificateValidationCallback = (_, certificate, _, errors) => IsServerCertificateValid(certificate, errors, authorities)
                }
            ).CreateClient();
        }

        return new DockerClientConfiguration(endpoint).CreateClient();
    }

    public static bool IsServerCertificateValid(X509Certificate? certificate, SslPolicyErrors errors, X509Certificate2Collection authorities)
    {
        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        if (errors != SslPolicyErrors.RemoteCertificateChainErrors || certificate is not X509Certificate2 serverCertificate || authorities.Count == 0)
        {
            return false;
        }

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.AddRange(authorities);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;

        return chain.Build(serverCertificate);
    }

    public static bool RequiresCertificate(string? host) =>
        Uri.TryCreate(host, UriKind.Absolute, out var endpoint) && endpoint.Scheme == Uri.UriSchemeHttps;
}