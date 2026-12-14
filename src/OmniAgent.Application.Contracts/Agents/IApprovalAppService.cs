using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IApprovalAppService : IApplicationService
{
    Task<List<ApprovalRequestDto>> GetPendingAsync();

    Task DecideAsync(ApprovalDecideDto input);

    Task<Guid> CreateForClientAsync(ApprovalCreateDto input);

    Task<ApprovalRequestStatus> GetDecisionForClientAsync(ApprovalDecisionDto input);
}