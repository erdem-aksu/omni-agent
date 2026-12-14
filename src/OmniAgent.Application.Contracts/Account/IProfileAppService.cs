using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Account;

public interface IProfileAppService : IApplicationService
{
    Task<ProfileDto> GetAsync();

    Task<ProfileDto> UpdateAsync(UpdateProfileDto input);

    Task ChangePasswordAsync(ChangePasswordDto input);

    Task ChangeEmailAsync(ChangeEmailDto input);

    Task DeleteCloseAccountAsync();

    Task<TwoFactorStatusDto> GetTwoFactorStatusAsync();

    Task<TwoFactorSetupDto> BeginTwoFactorSetupAsync();

    Task<List<string>> EnableTwoFactorAsync(TwoFactorCodeDto input);

    Task DisableTwoFactorAsync(TwoFactorCodeDto input);
}