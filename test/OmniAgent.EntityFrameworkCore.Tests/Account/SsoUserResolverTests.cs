using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace OmniAgent.Account;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class SsoUserResolverTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Theory]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, true)]
    public async Task Should_Link_Existing_User_Only_When_Both_Emails_Are_Verified(
        bool providerVerified,
        bool localConfirmed,
        bool trustEmail,
        bool expected)
    {
        var email = $"{Guid.NewGuid():N}@test.com";

        await WithUnitOfWorkAsync(
            async () =>
            {
                var user = new IdentityUser(Guid.NewGuid(), email, email);
                user.SetEmailConfirmed(localConfirmed);
                (await GetRequiredService<IdentityUserManager>().CreateAsync(user)).Succeeded.ShouldBeTrue();
            }
        );

        var linked = await LinkAsync(email, providerVerified, new SsoOptions { TrustEmail = trustEmail });

        linked.ShouldBe(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_Provision_Unknown_User_Only_When_Enabled(bool autoProvision)
    {
        var email = $"{Guid.NewGuid():N}@test.com";

        var linked = await LinkAsync(email, true, new SsoOptions { AutoProvision = autoProvision });

        linked.ShouldBe(autoProvision);
    }

    private async Task<bool> LinkAsync(string email, bool verified, SsoOptions options)
    {
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Email, email), new Claim("email_verified", verified.ToString())])
        );
        var linked = false;

        await WithUnitOfWorkAsync(
            async () => linked = await GetRequiredService<SsoUserResolver>()
                .TryLinkAsync(principal, new UserLoginInfo(SsoOptions.Scheme, email, "SSO"), options)
        );

        return linked;
    }
}