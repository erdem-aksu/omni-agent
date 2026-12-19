using System;
using System.Security.Cryptography;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.EntityFrameworkCore;

public class StoredSecretProtector
{
    // Rows written before encryption was added hold plain text; the prefix tells them apart.
    private const string Prefix = "enc:";

    private readonly IStringEncryptionService _stringEncryptionService;

    public StoredSecretProtector(IStringEncryptionService stringEncryptionService)
    {
        _stringEncryptionService = stringEncryptionService;
    }

    public string? Protect(string? value) =>
        string.IsNullOrEmpty(value) || value.StartsWith(Prefix, StringComparison.Ordinal)
            ? value
            : Prefix + _stringEncryptionService.Encrypt(value);

    public string? Unprotect(string? value)
    {
        if (value == null || !value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return value;
        }

        try
        {
            return _stringEncryptionService.Decrypt(value[Prefix.Length..]);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return value;
        }
    }
}