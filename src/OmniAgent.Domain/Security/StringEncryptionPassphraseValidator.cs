using System;
using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace OmniAgent.Security;

public static class StringEncryptionPassphraseValidator
{
    public const string ConfigurationKey = "StringEncryption:DefaultPassPhrase";

    public const string Placeholder = "REPLACE_WITH_SHARED_ENCRYPTION_PASSPHRASE";

    public static void Validate(IConfiguration configuration)
    {
        if (IsDesignTimeTool())
        {
            return;
        }

        var passphrase = configuration[ConfigurationKey];

        if (string.IsNullOrWhiteSpace(passphrase) || string.Equals(passphrase, Placeholder, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{ConfigurationKey} is not configured. Set a private value in appsettings.secrets.json or the StringEncryption__DefaultPassPhrase environment variable (scripts/setup-local.ps1 generates it)."
            );
        }
    }

    private static bool IsDesignTimeTool() => Assembly.GetEntryAssembly()?.GetName().Name is "ef" or "dotnet-ef";
}