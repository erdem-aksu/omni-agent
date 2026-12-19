using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

/// <summary>
/// The only place a database approval leaves the pending state.
/// The concurrency stamp makes the transition atomic: of several concurrent decisions exactly one is saved and logged.
/// </summary>
public class ApprovalDecisionManager : DomainService
{
    public const int MaxLifetimeSeconds = 1800;

    public const int MaxAnswerLength = 4000;

    private readonly IRepository<ApprovalRequest, Guid> _approvalRequestRepository;
    private readonly IRepository<AgentLog, Guid> _agentLogRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public ApprovalDecisionManager(
        IRepository<ApprovalRequest, Guid> approvalRequestRepository,
        IRepository<AgentLog, Guid> agentLogRepository,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _approvalRequestRepository = approvalRequestRepository;
        _agentLogRepository = agentLogRepository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public static string FormatAuditMessage(string? decidedBy, bool approved, string action) =>
        $"{AgentLogAuditPrefix.Value} {decidedBy} {(approved ? "approved" : "rejected")}: {action}";

    // Untracked, so that the surrounding unit of work never writes a stale copy back.
    public async Task<ApprovalRequest?> FindAsync(Expression<Func<ApprovalRequest, bool>> predicate) =>
        await AsyncExecuter.FirstOrDefaultAsync(
            (await _approvalRequestRepository.GetQueryableAsync())
            .AsNoTracking()
            .Where(predicate)
        );

    public async Task ExpirePendingForAgentAsync(Guid agentId)
    {
        var pending = await AsyncExecuter.ToListAsync(
            (await _approvalRequestRepository.GetQueryableAsync())
            .Where(x => x.AgentId == agentId && x.Status == ApprovalRequestStatus.Pending)
        );

        foreach (var request in pending)
        {
            request.Status = ApprovalRequestStatus.Expired;
        }

        if (pending.Count > 0)
        {
            await _approvalRequestRepository.UpdateManyAsync(pending, autoSave: true);
        }
    }

    /// <summary>
    /// Returns true only for the caller whose decision was saved. An expired request is closed and returns false.
    /// </summary>
    public async Task<bool> TryDecideAsync(ApprovalRequest request, bool approved, Guid? userId, string? decidedBy, string? answer = null)
    {
        if (request.Status != ApprovalRequestStatus.Pending)
        {
            return false;
        }

        var now = Clock.Now;
        var expired = request.ExpiresAtUtc <= now;

        if (expired)
        {
            request.Status = ApprovalRequestStatus.Expired;
        }
        else
        {
            request.Status = approved ? ApprovalRequestStatus.Approved : ApprovalRequestStatus.Rejected;
            request.DecidedAtUtc = now;
            request.DecidedById = userId;

            if (approved && !string.IsNullOrWhiteSpace(answer))
            {
                request.Answer = answer.Trim().Truncate(MaxAnswerLength);
            }
        }

        try
        {
            using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

            // Saved before the log is added, so a lost race writes nothing even without a transaction.
            await _approvalRequestRepository.UpdateAsync(request, autoSave: true);

            if (!expired && request.AgentId.HasValue)
            {
                await _agentLogRepository.InsertAsync(
                    new AgentLog(GuidGenerator.Create())
                    {
                        AgentId = request.AgentId.Value,
                        Message = FormatAuditMessage(decidedBy, approved, request.Action)
                    }
                );
            }

            await unitOfWork.CompleteAsync();
        }
        catch (AbpDbConcurrencyException)
        {
            return false;
        }

        return !expired;
    }
}