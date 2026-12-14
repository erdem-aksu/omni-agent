using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace OmniAgent.Identity;

[Authorize(IdentityPermissions.Roles.Default)]
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(Volo.Abp.Identity.IdentityRoleAppService), typeof(Volo.Abp.Identity.IIdentityRoleAppService), typeof(IdentityRoleAppService), typeof(IIdentityRoleAppService))]
public class IdentityRoleAppService : Volo.Abp.Identity.IdentityRoleAppService, IIdentityRoleAppService
{
    private new IIdentityRoleRepository RoleRepository { get; }

    public IdentityRoleAppService(IdentityRoleManager roleManager, IIdentityRoleRepository roleRepository) : base(roleManager, roleRepository)
    {
        RoleRepository = roleRepository;
    }

    public async Task<GridPagedResultDto<IdentityRoleDto>> GetGridPagedListAsync(GridPagedResultRequestDto input)
    {
        return await (await RoleRepository.GetQueryableAsync())
            .ToPagedResultAsync<IdentityRole, IdentityRoleDto>(
                input,
                AsyncExecuter,
                (IQueryable<IdentityRole> q) => System.Linq.Queryable.Select(q, x => new IdentityRoleDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    IsDefault = x.IsDefault,
                    IsStatic = x.IsStatic,
                    IsPublic = x.IsPublic,
                    ConcurrencyStamp = x.ConcurrencyStamp,
                    CreationTime = x.CreationTime
                }));
    }
}