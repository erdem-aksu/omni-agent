using System;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Identity;
using OmniAgent.Permissions;
using OmniAgent.Reports;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.SettingManagement;
using Volo.Abp.Validation;
using Xunit;
using IIdentityUserAppService = OmniAgent.Identity.IIdentityUserAppService;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class UserTokenLimitTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IIdentityUserAppService UserAppService => GetRequiredService<IIdentityUserAppService>();

    private TokenBudgetManager TokenBudgetManager => GetRequiredService<TokenBudgetManager>();

    private async Task<Guid> CreateUserAsync()
    {
        var userId = Guid.NewGuid();
        var user = new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local");

        await WithUnitOfWorkAsync(async () => (await GetRequiredService<IdentityUserManager>().CreateAsync(user)).Succeeded.ShouldBeTrue());

        return userId;
    }

    private Task SpendAsync(Guid userId, long tokens) =>
        GetRequiredService<IRepository<TokenUsage, Guid>>().InsertAsync(
            new TokenUsage(Guid.NewGuid()) { UserId = userId, Period = DateTime.UtcNow.Year * 100 + DateTime.UtcNow.Month, Tokens = tokens },
            autoSave: true
        );

    private Task SetDefaultLimitAsync(string? value) =>
        GetRequiredService<ISettingManager>().SetGlobalAsync(OmniAgentSettings.Agent.MonthlyTokenLimit, value);

    private IDisposable UseUser(Guid userId) =>
        GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity([new Claim(AbpClaimTypes.UserId, userId.ToString())], "test")));

    [Fact]
    public async Task User_Limit_Should_Override_The_Default_Limit()
    {
        var userId = await CreateUserAsync();
        var otherUserId = await CreateUserAsync();
        await SetDefaultLimitAsync("100");

        try
        {
            await SpendAsync(userId, 150);
            await SpendAsync(otherUserId, 150);
            (await TokenBudgetManager.IsAvailableAsync(userId)).ShouldBeFalse();

            await UserAppService.UpdateTokenLimitAsync(userId, new UserTokenLimitUpdateDto { Limit = 200 });
            (await TokenBudgetManager.IsAvailableAsync(userId)).ShouldBeTrue();
            (await TokenBudgetManager.IsAvailableAsync(otherUserId)).ShouldBeFalse();

            await UserAppService.UpdateTokenLimitAsync(userId, new UserTokenLimitUpdateDto { Limit = 0 });
            (await TokenBudgetManager.IsAvailableAsync(userId)).ShouldBeTrue();

            var dto = await UserAppService.GetTokenLimitAsync(userId);
            dto.Limit.ShouldBe(0);
            dto.DefaultLimit.ShouldBe(100);
            dto.Used.ShouldBe(150);

            // The current user's override must not leak into the default limit.
            using (UseUser(userId))
            {
                (await TokenBudgetManager.GetDefaultLimitAsync()).ShouldBe(100);
                (await GetRequiredService<IReportAppService>().GetMyTokenUsageAsync()).Limit.ShouldBe(0);
            }

            await UserAppService.UpdateTokenLimitAsync(userId, new UserTokenLimitUpdateDto());
            (await UserAppService.GetTokenLimitAsync(userId)).Limit.ShouldBeNull();
            (await TokenBudgetManager.GetLimitAsync(userId)).ShouldBe(100);
        }
        finally
        {
            await SetDefaultLimitAsync(null);
        }
    }

    [Fact]
    public async Task User_Limit_Equal_To_The_Default_Should_Be_Kept()
    {
        var userId = await CreateUserAsync();
        await SetDefaultLimitAsync("100");

        try
        {
            await UserAppService.UpdateTokenLimitAsync(userId, new UserTokenLimitUpdateDto { Limit = 100 });
            await SetDefaultLimitAsync("50");

            (await TokenBudgetManager.GetLimitAsync(userId)).ShouldBe(100);
        }
        finally
        {
            await SetDefaultLimitAsync(null);
        }
    }

    [Fact]
    public async Task Negative_Limit_Should_Be_Rejected()
    {
        var userId = await CreateUserAsync();

        await Should.ThrowAsync<AbpValidationException>(
            () => UserAppService.UpdateTokenLimitAsync(userId, new UserTokenLimitUpdateDto { Limit = -1 })
        );
    }

    [Fact]
    public async Task User_Should_Not_Write_Own_Limit_Through_User_Settings()
    {
        var userId = await CreateUserAsync();

        using (UseUser(userId))
        {
            var settingAppService = GetRequiredService<ISettingAppService>();
            var input = await settingAppService.GetForUserAsync();
            input.SetValue(OmniAgentSettings.Agent.MonthlyTokenLimit, "5", typeof(string));

            await settingAppService.UpdateForUserAsync(input);

            (await settingAppService.GetForUserAsync()).ContainsKey(OmniAgentSettings.Agent.MonthlyTokenLimit).ShouldBeFalse();
        }

        (await TokenBudgetManager.GetUserLimitAsync(userId)).ShouldBeNull();
    }

    [Theory]
    [InlineData(nameof(Identity.IdentityUserAppService.GetTokenLimitAsync))]
    [InlineData(nameof(Identity.IdentityUserAppService.UpdateTokenLimitAsync))]
    public void Token_Limit_Methods_Should_Require_User_Update_Permission(string methodName)
    {
        var attribute = typeof(Identity.IdentityUserAppService).GetMethod(methodName)!.GetCustomAttribute<AuthorizeAttribute>();

        attribute!.Policy.ShouldBe(OmniAgentPermissions.Identity.Users.Update);
    }
}