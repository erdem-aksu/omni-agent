using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace OmniAgent.Identity;

[Authorize(IdentityPermissions.Users.Default)]
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(Volo.Abp.Identity.IdentityUserAppService), typeof(Volo.Abp.Identity.IIdentityUserAppService), typeof(IdentityUserAppService), typeof(IIdentityUserAppService))]
public class IdentityUserAppService : Volo.Abp.Identity.IdentityUserAppService, IIdentityUserAppService
{
    private new IIdentityUserRepository UserRepository { get; }
    private new IIdentityRoleRepository RoleRepository { get; }

    private IAppObjectMapper AppObjectMapper
    {
        get
        {
            return LazyServiceProvider.LazyGetService<IAppObjectMapper>(provider => provider.GetRequiredService<IAppObjectMapper>());
        }
    }

    private TokenBudgetManager TokenBudgetManager => LazyServiceProvider.LazyGetRequiredService<TokenBudgetManager>();

    public IdentityUserAppService(
        IdentityUserManager userManager,
        IIdentityUserRepository userRepository,
        IIdentityRoleRepository roleRepository,
        IOptions<IdentityOptions> identityOptions,
        IPermissionChecker permissionChecker)
        : base(userManager, userRepository, roleRepository, identityOptions, permissionChecker)
    {
        UserRepository = userRepository;
        RoleRepository = roleRepository;
    }

    public async Task<GridPagedResultDto<IdentityUserListDto>> GetGridPagedListAsync(IdentityUserGridPagedResultRequestDto input)
    {
        var result = await UserRepository.ToPagedResultAsync<IdentityUser, IdentityUserListDto>(
            input,
            AppObjectMapper,
            query: q => q.WhereIf(!input.Roles.IsNullOrEmpty(), u => (input.Roles!.Contains(Guid.Empty) && !u.Roles.Any()) || u.Roles.Any(r => input.Roles!.Contains(r.RoleId)))
                .WhereIf(input.EmailConfirmed.HasValue, u => u.EmailConfirmed == input.EmailConfirmed)
        );

        var allRoles = await RoleRepository.GetListAsync();

        foreach (var user in result.Data)
        {
            user.RoleNames = string.Join(", ", allRoles.Where(r => user.Roles.Contains(r.Id)).Select(r => r.Name));
        }

        return result;
    }

    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input)
    {
        return await UserRepository.ToPagedResultAsync<IdentityUser, NameValueDto<Guid>>(input, AppObjectMapper);
    }

    public async Task ResetTwoFactorAsync(Guid id)
    {
        await CheckPolicyAsync(OmniAgentPermissions.Identity.Users.Update);

        var user = await UserManager.GetByIdAsync(id);

        (await UserManager.SetTwoFactorEnabledAsync(user, false)).CheckErrors();
        (await UserManager.ResetAuthenticatorKeyAsync(user)).CheckErrors();
    }

    [Authorize(OmniAgentPermissions.Identity.Users.Update)]
    public async Task<UserTokenLimitDto> GetTokenLimitAsync(Guid id)
    {
        return new UserTokenLimitDto
        {
            Limit = await TokenBudgetManager.GetUserLimitAsync(id),
            DefaultLimit = await TokenBudgetManager.GetDefaultLimitAsync(),
            Used = await TokenBudgetManager.GetUsedAsync(id)
        };
    }

    [Authorize(OmniAgentPermissions.Identity.Users.Update)]
    public async Task UpdateTokenLimitAsync(Guid id, UserTokenLimitUpdateDto input)
    {
        var user = await UserManager.GetByIdAsync(id);

        await TokenBudgetManager.SetUserLimitAsync(user.Id, input.Limit);
    }

    public async Task SetEmailConfirmedAsync(Guid id)
    {
        var user = await UserRepository.GetAsync(id);

        if (user.EmailConfirmed)
        {
            return;
        }

        user.SetEmailConfirmed(true);

        await UserManager.UpdateSecurityStampAsync(user);
    }
}