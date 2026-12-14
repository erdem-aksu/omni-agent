using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using OmniAgent.Extensions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace OmniAgent.Account;

public class SsoUserResolver : ITransientDependency
{
    private readonly IdentityUserManager _userManager;
    private readonly IGuidGenerator _guidGenerator;

    public SsoUserResolver(IdentityUserManager userManager, IGuidGenerator guidGenerator)
    {
        _userManager = userManager;
        _guidGenerator = guidGenerator;
    }

    public async Task<bool> TryLinkAsync(ClaimsPrincipal principal, UserLoginInfo login, SsoOptions options)
    {
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.FindFirstValue("email");

        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var isVerified = string.Equals(principal.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);

        if (!isVerified && !options.TrustEmail)
        {
            return false;
        }

        var user = await _userManager.FindByEmailAsync(email);

        if (user == null)
        {
            if (!options.AutoProvision)
            {
                return false;
            }

            user = new IdentityUser(_guidGenerator.Create(), email, email) { IsExternal = true };
            user.SetEmailConfirmed(true);

            (await _userManager.CreateAsync(user)).CheckErrors();
            (await _userManager.AddDefaultRolesAsync(user)).CheckErrors();
        }
        else if (!user.EmailConfirmed)
        {
            return false;
        }

        (await _userManager.AddLoginAsync(user, login)).CheckErrors();

        return true;
    }
}