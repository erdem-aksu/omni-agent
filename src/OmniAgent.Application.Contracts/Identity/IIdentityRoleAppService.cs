using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Identity;

namespace OmniAgent.Identity;

public interface IIdentityRoleAppService : Volo.Abp.Identity.IIdentityRoleAppService
{
    Task<GridPagedResultDto<IdentityRoleDto>> GetGridPagedListAsync(GridPagedResultRequestDto input);
}