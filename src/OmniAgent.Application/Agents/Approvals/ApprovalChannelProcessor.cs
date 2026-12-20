using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Plugins;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Volo.Abp.Localization;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Approvals;

/// <summary>
/// One cycle of a channel: sends the pending requests to its approvers and applies the answers it received.
/// </summary>
public class ApprovalChannelProcessor : ITransientDependency
{
    private const int MaxMessagesPerCycle = 20;

    private static readonly string[] KnownActions = ["Call", "Delete", "Move", "Overwrite", "Run"];

    private readonly IRepository<ApprovalRequest, Guid> _approvalRequestRepository;
    private readonly IRepository<ApprovalNotification, Guid> _notificationRepository;
    private readonly IRepository<AgentApprover, Guid> _approverRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentApprovalAccessPolicy _approvalAccessPolicy;
    private readonly ApprovalDecisionManager _decisionManager;
    private readonly ApprovalChannelSettingManager _settingManager;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IAsyncQueryableExecuter _asyncExecuter;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ISettingProvider _settingProvider;
    private readonly IConfiguration _configuration;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;
    private readonly ILogger<ApprovalChannelProcessor> _logger;

    public ApprovalChannelProcessor(
        IRepository<ApprovalRequest, Guid> approvalRequestRepository,
        IRepository<ApprovalNotification, Guid> notificationRepository,
        IRepository<AgentApprover, Guid> approverRepository,
        IRepository<Agent, Guid> agentRepository,
        AgentApprovalAccessPolicy approvalAccessPolicy,
        ApprovalDecisionManager decisionManager,
        ApprovalChannelSettingManager settingManager,
        AgentPluginManager agentPluginManager,
        IAsyncQueryableExecuter asyncExecuter,
        IUnitOfWorkManager unitOfWorkManager,
        ISettingProvider settingProvider,
        IConfiguration configuration,
        IGuidGenerator guidGenerator,
        IClock clock,
        ILogger<ApprovalChannelProcessor> logger)
    {
        _approvalRequestRepository = approvalRequestRepository;
        _notificationRepository = notificationRepository;
        _approverRepository = approverRepository;
        _agentRepository = agentRepository;
        _approvalAccessPolicy = approvalAccessPolicy;
        _decisionManager = decisionManager;
        _settingManager = settingManager;
        _agentPluginManager = agentPluginManager;
        _asyncExecuter = asyncExecuter;
        _unitOfWorkManager = unitOfWorkManager;
        _settingProvider = settingProvider;
        _configuration = configuration;
        _guidGenerator = guidGenerator;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Returns false when the channel is not configured or must not be used.
    /// </summary>
    public async Task<bool> RunOnceAsync(IApprovalChannel channel, CancellationToken cancellationToken = default)
    {
        IApprovalChannelSession? session;
        string? language;

        using (var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true))
        {
            session = await channel.OpenAsync(await _settingManager.GetAsync(channel.Name), cancellationToken);
            language = await _settingProvider.GetOrNullAsync(OmniAgentSettings.Localization.DefaultLanguage);

            await unitOfWork.CompleteAsync(cancellationToken);
        }

        if (session == null)
        {
            return false;
        }

        using var culture = CultureHelper.Use(string.IsNullOrWhiteSpace(language) ? "en" : language);

        await SendPendingAsync(channel, session, cancellationToken);

        foreach (var response in await session.ReceiveAsync(cancellationToken))
        {
            var outcome = await TryDecideAsync(channel, response);

            try
            {
                await session.AnswerAsync(response, outcome, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning("Could not answer an approval on {Channel}: {Error}", channel.Name, ex.GetType().Name);
            }
        }

        return true;
    }

    private async Task SendPendingAsync(IApprovalChannel channel, IApprovalChannelSession session, CancellationToken cancellationToken)
    {
        foreach (var item in await GetOutboxAsync(channel.Name))
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

            var notification = new ApprovalNotification(_guidGenerator.Create())
            {
                ApprovalRequestId = item.RequestId,
                AgentId = item.AgentId,
                Channel = channel.Name,
                RecipientId = item.RecipientId,
                NonceHash = Hash(nonce)
            };

            await SaveAsync(() => _notificationRepository.InsertAsync(notification));

            try
            {
                notification.ExternalMessageId = await session.SendAsync(BuildMessage(item, nonce), cancellationToken);
                await SaveAsync(() => _notificationRepository.UpdateAsync(notification));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Only the type is logged: request errors can carry the channel's secrets in their details.
                _logger.LogWarning("Could not send an approval on {Channel}: {Error}", channel.Name, ex.GetType().Name);
                await SaveAsync(() => _notificationRepository.DeleteAsync(notification.Id));
            }
        }
    }

    private async Task<List<OutboxItem>> GetOutboxAsync(string channel)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var now = _clock.Now;
        var requests = await _approvalRequestRepository.GetQueryableAsync();
        var approvers = await _approverRepository.GetQueryableAsync();
        var agents = await _agentRepository.GetQueryableAsync();
        var notifications = await _notificationRepository.GetQueryableAsync();

        var query =
            from request in requests
            join approver in approvers on request.AgentId equals approver.AgentId
            join agent in agents on approver.AgentId equals agent.Id
            where request.Status == ApprovalRequestStatus.Pending
                  && request.ExpiresAtUtc > now
                  && approver.Channel == channel
                  && !notifications.Any(
                      x => x.ApprovalRequestId == request.Id && x.Channel == channel && x.RecipientId == approver.RecipientId
                  )
            select new OutboxItem
            {
                RequestId = request.Id,
                AgentId = agent.Id,
                AgentName = agent.Name,
                PluginName = request.PluginName,
                Action = request.Action,
                RequestedAtUtc = request.RequestedAtUtc,
                ExpiresAtUtc = request.ExpiresAtUtc,
                RecipientId = approver.RecipientId
            };

        var outbox = await _asyncExecuter.ToListAsync(
            query.Distinct().OrderBy(x => x.RequestedAtUtc).Take(MaxMessagesPerCycle)
        );

        await unitOfWork.CompleteAsync();

        return outbox;
    }

    // Never includes the action's arguments. The verb and plugin name come from the agent, so only known values pass.
    private ApprovalChannelMessage BuildMessage(OutboxItem item, string nonce)
    {
        var verb = item.Action.Split(' ', 2)[0];
        var selfUrl = _configuration["App:SelfUrl"];

        return new ApprovalChannelMessage
        {
            RecipientId = item.RecipientId,
            Nonce = nonce,
            AgentName = item.AgentName,
            PluginName = item.PluginName == null ? null : _agentPluginManager.GetPluginDefinition(item.PluginName)?.Name,
            ActionKind = KnownActions.Contains(verb) ? verb : null,
            ExpiresAtUtc = item.ExpiresAtUtc,
            DetailsUrl = string.IsNullOrWhiteSpace(selfUrl) ? null : $"{selfUrl.TrimEnd('/')}/approvals"
        };
    }

    // Returns the saved decision. Refused covers every refusal, and AnswerRequired asks the approver for an answer.
    private async Task<ApprovalChannelOutcome> TryDecideAsync(IApprovalChannel channel, ApprovalChannelResponse response)
    {
        if (response.Nonce == null || response.UserId == null || response.RecipientId == null)
        {
            return ApprovalChannelOutcome.Refused;
        }

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var nonceHash = Hash(response.Nonce);
        var notification = await _notificationRepository.FindAsync(x => x.NonceHash == nonceHash && x.Channel == channel.Name);

        if (notification == null
            || notification.RecipientId != response.RecipientId
            || notification.ExternalMessageId != response.ExternalMessageId)
        {
            return ApprovalChannelOutcome.Refused;
        }

        var request = await _decisionManager.FindAsync(x => x.Id == notification.ApprovalRequestId);

        if (request == null
            || !await _approvalAccessPolicy.CanDecideOnChannelAsync(
                notification.AgentId,
                channel.Name,
                response.UserId,
                response.RecipientId
            ))
        {
            _logger.LogWarning("Refused an approval on {Channel} from user {UserId}", channel.Name, response.UserId);
            return ApprovalChannelOutcome.Refused;
        }

        if (response.Answer != null)
        {
            if (!request.AnswerRequired)
            {
                return ApprovalChannelOutcome.Refused;
            }

            if (string.IsNullOrWhiteSpace(response.Answer))
            {
                return ApprovalChannelOutcome.AnswerRequired;
            }
        }
        else if (response.Approved
                 && request.AnswerRequired
                 && request.Status == ApprovalRequestStatus.Pending
                 && request.ExpiresAtUtc > _clock.Now)
        {
            return ApprovalChannelOutcome.AnswerRequired;
        }

        var approved = response.Answer != null || response.Approved;

        var decided = await _decisionManager.TryDecideAsync(
            request,
            approved,
            null,
            $"{channel.Name.ToLowerInvariant()}:{response.UserId}",
            response.Answer
        );

        await unitOfWork.CompleteAsync();

        return decided
            ? approved ? ApprovalChannelOutcome.Approved : ApprovalChannelOutcome.Rejected
            : ApprovalChannelOutcome.Refused;
    }

    private async Task SaveAsync(Func<Task> change)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);
        await change();
        await unitOfWork.CompleteAsync();
    }

    private static string Hash(string nonce) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(nonce)));

    private sealed class OutboxItem
    {
        public Guid RequestId { get; init; }

        public Guid AgentId { get; init; }

        public string AgentName { get; init; } = null!;

        public string? PluginName { get; init; }

        public string Action { get; init; } = null!;

        public DateTime RequestedAtUtc { get; init; }

        public DateTime ExpiresAtUtc { get; init; }

        public string RecipientId { get; init; } = null!;
    }
}