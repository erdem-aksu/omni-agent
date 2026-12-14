using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;

namespace OmniAgent.OpenIddict;

public static class OpenIddictCertificateLoader
{
    public const string DirectoryKey = "OpenIddict:CertificateDirectory";
    public const string EncryptionCertificateFileName = "encryption-certificate.pfx";
    public const string SigningCertificateFileName = "signing-certificate.pfx";

    private const string DefaultDirectoryName = "certificates";

    public static X509Certificate2 Load(IConfiguration configuration, string contentRootPath, string fileName, X509KeyStorageFlags keyStorage)
    {
        var path = FindPath(configuration[DirectoryKey], contentRootPath, fileName)
                   ?? throw new InvalidOperationException(
                       $"Certificate '{fileName}' was not found. Run scripts/setup-local.ps1 (or dotnet/MakeCert) or set {DirectoryKey} to the folder that contains it."
                   );

        return X509CertificateLoader.LoadPkcs12FromFile(path, null, keyStorage);
    }

    private static string? FindPath(string? configuredDirectory, string contentRootPath, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(configuredDirectory))
        {
            var configuredPath = Path.Combine(Path.GetFullPath(configuredDirectory, contentRootPath), fileName);
            return File.Exists(configuredPath) ? configuredPath : null;
        }

        for (var directory = new DirectoryInfo(contentRootPath); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, DefaultDirectoryName, fileName);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }
}