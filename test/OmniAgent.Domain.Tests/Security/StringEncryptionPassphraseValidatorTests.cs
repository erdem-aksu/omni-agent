using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Shouldly;
using Xunit;

namespace OmniAgent.Security;

public class StringEncryptionPassphraseValidatorTests
{
    private static IConfiguration CreateConfiguration(string? passphrase) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { [StringEncryptionPassphraseValidator.ConfigurationKey] = passphrase }
            )
            .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(StringEncryptionPassphraseValidator.Placeholder)]
    public void Validate_Should_Reject_Missing_Or_Placeholder_Passphrase(string? passphrase)
    {
        var exception = Should.Throw<InvalidOperationException>(
            () => StringEncryptionPassphraseValidator.Validate(CreateConfiguration(passphrase))
        );

        exception.Message.ShouldContain(StringEncryptionPassphraseValidator.ConfigurationKey);
    }

    [Fact]
    public void Validate_Should_Reject_A_Configuration_Without_The_Key()
    {
        Should.Throw<InvalidOperationException>(
            () => StringEncryptionPassphraseValidator.Validate(new ConfigurationBuilder().Build())
        );
    }

    [Fact]
    public void Validate_Should_Not_Echo_The_Rejected_Value()
    {
        var exception = Should.Throw<InvalidOperationException>(
            () => StringEncryptionPassphraseValidator.Validate(CreateConfiguration(StringEncryptionPassphraseValidator.Placeholder))
        );

        exception.Message.ShouldNotContain(StringEncryptionPassphraseValidator.Placeholder);
    }

    [Fact]
    public void Validate_Should_Accept_A_Configured_Passphrase()
    {
        Should.NotThrow(() => StringEncryptionPassphraseValidator.Validate(CreateConfiguration("a-real-private-passphrase")));
    }
}