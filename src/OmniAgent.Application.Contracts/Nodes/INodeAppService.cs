using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Nodes;

public interface INodeAppService : IApplicationService
{
    Task<NodePagedListDto> GetPagedListAsync(NodeListRequestDto input);

    Task<GridPagedResultDto<NameValueDto>> GetTagSelectListAsync(GridPagedResultRequestDto input);

    Task<NodeDto> GetAsync(Guid id);

    Task<NodeStatusDto> GetStatusAsync(Guid id, NodeStatusRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input);

    Task<NodeDto> UpsertAsync(NodeUpsertDto input);

    Task DeleteAsync(Guid id);

    Task<string> RegenerateTokenAsync(Guid id);

    Task<NodeRegistrationTokenDto> CreateRegistrationTokenAsync(int lifetimeHours = NodeConsts.DefaultRegistrationTokenLifetimeHours);

    Task SetDisabledAsync(Guid id, bool isDisabled);

    Task<NodeEnrollResultDto> EnrollAsync(NodeEnrollDto input);

    Task<NodeInfoDto> RegisterNodeAsync(NodeRegisterDto input);

    Task<NodeInfoDto> HeartbeatAsync(NodeHeartbeatDto input);
}