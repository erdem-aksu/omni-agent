using System;
using System.Buffers.Binary;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Account;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Account;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class TwoFactorTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Fact]
    public async Task Should_Enable_And_Disable_With_Authenticator_Code()
    {
        var userManager = GetRequiredService<IdentityUserManager>();
        var profileAppService = GetRequiredService<IProfileAppService>();
        var user = new IdentityUser(Guid.NewGuid(), "totp-user", "totp-user@test.com");

        await WithUnitOfWorkAsync(async () => (await userManager.CreateAsync(user)).Succeeded.ShouldBeTrue());

        using var principal = GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity([new Claim(AbpClaimTypes.UserId, user.Id.ToString())], "test")));

        var setup = await profileAppService.BeginTwoFactorSetupAsync();

        await Should.ThrowAsync<UserFriendlyException>(
            () => profileAppService.EnableTwoFactorAsync(new TwoFactorCodeDto { Code = "abc" })
        );

        var codes = await profileAppService.EnableTwoFactorAsync(new TwoFactorCodeDto { Code = Totp(setup.SharedKey) });

        codes.Count.ShouldBe(10);
        var status = await profileAppService.GetTwoFactorStatusAsync();
        status.IsEnabled.ShouldBeTrue();
        status.RecoveryCodesLeft.ShouldBe(10);

        await profileAppService.DisableTwoFactorAsync(new TwoFactorCodeDto { Code = Totp(setup.SharedKey) });

        (await profileAppService.GetTwoFactorStatusAsync()).IsEnabled.ShouldBeFalse();
    }

    private static string Totp(string base32Key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var key = new byte[base32Key.Length * 5 / 8];
        var buffer = 0;
        var bits = 0;
        var index = 0;

        foreach (var character in base32Key)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;

            if (bits >= 8)
            {
                bits -= 8;
                key[index++] = (byte)(buffer >> bits);
            }
        }

        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        var hash = HMACSHA1.HashData(key, counter);
        var offset = hash[^1] & 0x0F;
        var value = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7FFFFFFF;

        return (value % 1_000_000).ToString("D6");
    }
}