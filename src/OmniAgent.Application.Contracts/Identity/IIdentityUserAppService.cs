using System;
using System.Threading.Tasks;
using OmniAgent.Data;

namespace OmniAgent.Identity;

public interface IIdentityUserAppService : Volo.Abp.Identity.IIdentityUserAppService
{
    Task<GridPagedResultDto<IdentityUserListDto>> GetGridPagedListAsync(IdentityUserGridPagedResultRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input);

    Task SetEmailConfirmedAsync(Guid id);

    Task ResetTwoFactorAsync(Guid id);

    Task<UserTokenLimitDto> GetTokenLimitAsync(Guid id);

    Task UpdateTokenLimitAsync(Guid id, UserTokenLimitUpdateDto input);
}