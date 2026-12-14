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

        var token = _configuration["Agent:NodeToken"];

        if (string.IsNullOrWhiteSpace(token))
        {
            await FileAgentApprovalGate.Instance.EnsureApprovedAsync(configuration, action, pluginName);
            return;
        }

        var timeoutSeconds = Math.Clamp(
            configuration.GetValueOrDefaultAs<int?>("ApprovalTimeoutSeconds") ?? 300,
            1,
            1800
        );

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
                PluginName = pluginName,
                Action = action,
                ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds)
            }
        );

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

            if (status == ApprovalRequestStatus.Approved)
            {
                return;
            }

            if (status == ApprovalRequestStatus.Rejected)
            {
                throw new ArgumentException($"Action was rejected by the approver: {action}");
            }

            if (status == ApprovalRequestStatus.Expired)
            {
                throw new ArgumentException($"Approval timed out after {timeoutSeconds}s: {action}");
            }

            await Task.Delay(2000);
        }

        throw new ArgumentException($"Approval timed out after {timeoutSeconds}s: {action}");
    }
}