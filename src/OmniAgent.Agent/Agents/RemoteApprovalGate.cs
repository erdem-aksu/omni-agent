using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using OmniAgent.Agents.Plugins;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

// The class name does not end with the interface name, so ABP would not register it for the interface by itself.
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IAgentApprovalGate))]
public class RemoteApprovalGate : IAgentApprovalGate, ITransientDependency
{
    private readonly IApprovalAppService _approvalAppService;
    private readonly IConfiguration _configuration;
    private readonly LocalAgentApprovalGate _localApprovalGate;

    public RemoteApprovalGate(
        IApprovalAppService approvalAppService,
        IConfiguration configuration,
        LocalAgentApprovalGate localApprovalGate)
    {
        _approvalAppService = approvalAppService;
        _configuration = configuration;
        _localApprovalGate = localApprovalGate;
    }

    public async Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName)
    {
        if (string.IsNullOrWhiteSpace(_configuration["Agent:NodeToken"]))
        {
            await _localApprovalGate.EnsureApprovedAsync(configuration, action, pluginName);
            return;
        }

        await EnsureApprovedAsync(action, pluginName, configuration.GetValueOrDefaultAs<int?>("ApprovalTimeoutSeconds") ?? 300);
    }

    public async Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds)
    {
        var token = _configuration["Agent:NodeToken"];

        if (string.IsNullOrWhiteSpace(token))
        {
            await _localApprovalGate.EnsureApprovedAsync(action, pluginName, timeoutSeconds);
            return;
        }

        timeoutSeconds = Math.Clamp(timeoutSeconds, 1, 1800);

        var decision = await RequestDecisionAsync(token, action, pluginName, timeoutSeconds, answerRequired: false);

        if (decision.Status == ApprovalRequestStatus.Rejected)
        {
            throw new ArgumentException($"Action was rejected by the approver: {action}");
        }

        if (decision.Status != ApprovalRequestStatus.Approved)
        {
            throw new ArgumentException($"Approval timed out after {timeoutSeconds}s: {action}");
        }
    }

    public async Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds)
    {
        var token = _configuration["Agent:NodeToken"];

        if (string.IsNullOrWhiteSpace(token))
        {
            return await _localApprovalGate.EnsureAnsweredAsync(action, pluginName, timeoutSeconds);
        }

        timeoutSeconds = Math.Clamp(timeoutSeconds, 1, 1800);

        var decision = await RequestDecisionAsync(token, action, pluginName, timeoutSeconds, answerRequired: true);

        if (decision.Status == ApprovalRequestStatus.Rejected)
        {
            throw new ArgumentException($"The request was rejected by the approver: {action}");
        }

        if (decision.Status != ApprovalRequestStatus.Approved)
        {
            throw new ArgumentException($"Approval timed out after {timeoutSeconds}s: {action}");
        }

        return decision.Answer;
    }

    private async Task<ApprovalClientDecisionDto> RequestDecisionAsync(
        string token,
        string action,
        string? pluginName,
        int timeoutSeconds,
        bool answerRequired)
    {
        // A retried step or a repeated tool call must not ask again for what was already rejected in this run.
        if (AgentRunContext.Tracker?.IsRejected(action) == true)
        {
            return new ApprovalClientDecisionDto { Status = ApprovalRequestStatus.Rejected };
        }

        var agentId = Guid.TryParse(_configuration["Agent:Id"], out var parsedAgentId)
            ? parsedAgentId
            : Guid.Empty;

        var externalId = Guid.NewGuid().ToString("N");

        await _approvalAppService.CreateForClientAsync(
            new ApprovalCreateDto
            {
                Token = token,
                ExternalId = externalId,
                AgentId = agentId,
                OwnerUserId = AgentRunContext.OwnerUserId,
                ChatSessionId = Guid.TryParse(ChatExecutionContext.Current?.SessionId, out var sessionId) ? sessionId : null,
                PluginName = pluginName,
                Action = action,
                AnswerRequired = answerRequired,
                ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds)
            }
        );

        await ChatApprovalNotifier.NotifyRequestedAsync();

        var decision = new ApprovalClientDecisionDto { Status = ApprovalRequestStatus.Pending };

        try
        {
            decision = await WaitForDecisionAsync(token, externalId, timeoutSeconds);
        }
        finally
        {
            await ChatApprovalNotifier.NotifyDecidedAsync(decision.Status == ApprovalRequestStatus.Approved);
        }

        if (decision.Status == ApprovalRequestStatus.Rejected)
        {
            AgentRunContext.Tracker?.RememberRejection(action);
        }

        return decision;
    }

    private async Task<ApprovalClientDecisionDto> WaitForDecisionAsync(string token, string externalId, int timeoutSeconds)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var decision = await _approvalAppService.GetDecisionForClientAsync(
                new ApprovalDecisionDto
                {
                    Token = token,
                    ExternalId = externalId
                }
            );

            if (decision.Status != ApprovalRequestStatus.Pending)
            {
                return decision;
            }

            await Task.Delay(2000);
        }

        return new ApprovalClientDecisionDto { Status = ApprovalRequestStatus.Expired };
    }
}