using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IApprovalAppService : IApplicationService
{
    Task<GridPagedResultDto<ApprovalRequestDto>> GetPendingGridPagedListAsync(GridPagedResultRequestDto input);

    Task<List<ApprovalRequestDto>> GetPendingByChatSessionAsync(Guid chatSessionId);

    Task<List<FileApprovalRequestDto>> GetPendingFileListAsync();

    Task DecideAsync(ApprovalDecideDto input);

    Task DecideFileAsync(FileApprovalDecideDto input);

    Task<Guid> CreateForClientAsync(ApprovalCreateDto input);

    Task<ApprovalClientDecisionDto> GetDecisionForClientAsync(ApprovalDecisionDto input);
}