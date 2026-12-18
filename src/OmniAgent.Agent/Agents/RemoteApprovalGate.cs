using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents;

public class RemoteApprovalGate : IAgentApprovalGate
{
    private readonly IApprovalAppService _approvalAppService;
    private readonly IConfiguration _configuration;

    public RemoteApprovalGate(IApprovalAppService approvalAppService, IConfiguration configuration)
    {
        _approvalAppService = approvalAppService;
        _configuration = configuration;
    }

    public async Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName)
    {
        if (!LocalAccessGuard.IsApprovalRequired(configuration))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_configuration["Agent:NodeToken"]))
        {
            await FileAgentApprovalGate.Instance.EnsureApprovedAsync(configuration, action, pluginName);
            return;
        }

        await EnsureApprovedAsync(action, pluginName, configuration.GetValueOrDefaultAs<int?>("ApprovalTimeoutSeconds") ?? 300);
    }

    public async Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds)
    {
        var token = _configuration["Agent:NodeToken"];

        if (string.IsNullOrWhiteSpace(token))
        {
            await FileAgentApprovalGate.Instance.EnsureApprovedAsync(action, pluginName, timeoutSeconds);
            return;
        }

        timeoutSeconds = Math.Clamp(timeoutSeconds, 1, 1800);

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
                ChatSessionId = Guid.TryParse(ChatExecutionContext.Current?.SessionId, out var sessionId) ? sessionId : null,
                PluginName = pluginName,
                Action = action,
                ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds)
            }
        );

        await ChatApprovalNotifier.NotifyRequestedAsync();

        var status = ApprovalRequestStatus.Pending;

        try
        {
            status = await WaitForDecisionAsync(token, externalId, timeoutSeconds);
        }
        finally
        {
            await ChatApprovalNotifier.NotifyDecidedAsync(status == ApprovalRequestStatus.Approved);
        }

        if (status == ApprovalRequestStatus.Rejected)
        {
            throw new ArgumentException($"Action was rejected by the approver: {action}");
        }

        if (status != ApprovalRequestStatus.Approved)
        {
            throw new ArgumentException($"Approval timed out after {timeoutSeconds}s: {action}");
        }
    }

    private async Task<ApprovalRequestStatus> WaitForDecisionAsync(string token, string externalId, int timeoutSeconds)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var status = await _approvalAppService.GetDecisionForClientAsync(
                new ApprovalDecisionDto
                {
                    Token = token,
                    ExternalId = externalId
                }
            );

            if (status != ApprovalRequestStatus.Pending)
            {
                return status;
            }

            await Task.Delay(2000);
        }

        return ApprovalRequestStatus.Expired;
    }
}