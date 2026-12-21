using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Sharing;

public interface IResourceShareAppService : IApplicationService
{
    Task<List<ResourceShareDto>> GetListAsync(ResourceShareListRequestDto input);

    Task<ResourceShareOptionsDto> GetOptionsAsync(ResourceShareListRequestDto input);

    Task<ResourceShareDto> GrantAsync(ResourceShareGrantDto input);

    Task RevokeAsync(Guid id);
}