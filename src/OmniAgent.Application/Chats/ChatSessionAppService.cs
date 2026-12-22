using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Permissions;
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Chats;

public class ChatSessionAppService : OmniAgentAppService, IChatSessionAppService
{
    private const string WebChatPluginName = "WebChat";
    private const int MaxTitleLength = 60;

    private readonly IRepository<ChatSession, Guid> _chatSessionRepository;
    private readonly IRepository<ChatSessionMessage, Guid> _chatSessionMessageRepository;
    private readonly IRepository<ChatSessionParticipant, Guid> _chatSessionParticipantRepository;
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly ChatSessionAgentAccessChecker _chatSessionAgentAccessChecker;

    public ChatSessionAppService(
        IRepository<ChatSession, Guid> chatSessionRepository,
        IRepository<ChatSessionMessage, Guid> chatSessionMessageRepository,
        IRepository<ChatSessionParticipant, Guid> chatSessionParticipantRepository,
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        AgentAccessPolicy agentAccessPolicy,
        ChatSessionAgentAccessChecker chatSessionAgentAccessChecker)
    {
        _agentAccessPolicy = agentAccessPolicy;
        _chatSessionAgentAccessChecker = chatSessionAgentAccessChecker;
        _chatSessionRepository = chatSessionRepository;
        _chatSessionMessageRepository = chatSessionMessageRepository;
        _chatSessionParticipantRepository = chatSessionParticipantRepository;
        _automationRunRepository = automationRunRepository;
        _agentRepository = agentRepository;
        _agentPluginRepository = agentPluginRepository;
    }

    [Authorize]
    public async Task<PagedListDto<ChatSessionListDto>> GetPagedListAsync(ChatSessionListRequestDto input)
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();
        var agents = await _agentRepository.GetQueryableAsync();
        var search = input.Search?.Trim().ToLowerInvariant();

        var query = (await _chatSessionRepository.GetQueryableAsync())
            .Where(x => (canViewAll && !input.OwnedOnly) || x.UserId == userId)
            .WhereIf(input.AgentId.HasValue, x => x.AgentId == input.AgentId)
            .WhereIf(input.Mode.HasValue, x => x.Mode == input.Mode)
            .WhereIf(
                !string.IsNullOrEmpty(search),
                x => x.Title.ToLower().Contains(search!)
                     || agents.Any(a => a.Id == x.AgentId && a.Name.ToLower().Contains(search!))
            );

        var page = await query.ToPagedListAsync<ChatSession, ChatSession>(
            input,
            AsyncExecuter,
            query: q => q.OrderByDescending(x => x.LastMessageAt).ThenByDescending(x => x.CreationTime)
        );

        var agentNames = await GetAgentNamesAsync(page.Items.Select(x => x.AgentId));
        var participants = await GetParticipantsAsync(page.Items.Select(x => x.Id));

        var items = page.Items.Select(x => MapToListDto(x, agentNames, participants)).ToList();

        return new PagedListDto<ChatSessionListDto>(items, page.TotalCount, page.PageSize, page.PageIndex);
    }

    [Authorize]
    public async Task<List<ChatSessionRegistrationDto>> GetRegistrationsAsync()
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();

        var sessions = await AsyncExecuter.ToListAsync(
            (await _chatSessionRepository.GetQueryableAsync())
            .Where(x => canViewAll || x.UserId == userId)
            .Select(
                x => new
                {
                    x.Id,
                    x.AgentId,
                    ParticipantAgentIds = x.Participants.Select(p => p.AgentId).ToList()
                }
            )
        );

        return sessions
            .Select(
                x => new ChatSessionRegistrationDto
                {
                    SessionId = x.Id,
                    AgentIds = [x.AgentId, .. x.ParticipantAgentIds]
                }
            )
            .ToList();
    }

    [Authorize]
    public async Task<ChatSessionDto> GetAsync(Guid id)
    {
        var session = await GetOwnedSessionAsync(id);

        return await MapToDtoAsync(session);
    }

    [Authorize]
    public async Task<List<ChatableAgentDto>> GetChatableAgentsAsync()
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.View);

        var agents = await AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync())
            .Where(x => (access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id))
                        && x.Plugins.Any(p => p.PluginName == WebChatPluginName && p.IsEnabled))
            .OrderBy(x => x.Name)
        );

        return agents.Select(x => new ChatableAgentDto
        {
            Id = x.Id,
            Name = x.Name,
            Status = x.Status,
            IsShared = !access.CanAccessAll && x.UserId != userId
        }).ToList();
    }

    [Authorize]
    public async Task<ChatSessionDto> CreateAsync(CreateChatSessionDto input)
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.View);

        var agent = await _agentRepository.GetAsync(
            x => x.Id == input.AgentId && (access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id))
        );

        var hasWebChatEnabled = await _agentPluginRepository.AnyAsync(
            x => x.AgentId == agent.Id && x.PluginName == WebChatPluginName && x.IsEnabled
        );

        if (!hasWebChatEnabled)
        {
            throw new UserFriendlyException(L["ChatAgentWebChatNotEnabled"]);
        }

        var participantIds = (input.ParticipantAgentIds ?? [])
            .Where(x => x != agent.Id)
            .Distinct()
            .ToList();

        if (input.Mode == ChatSessionMode.Multi && participantIds.Count == 0)
        {
            throw new UserFriendlyException(L["ChatMultiAgentParticipantsRequired"]);
        }

        foreach (var participantId in participantIds)
        {
            var participant = await _agentRepository.GetAsync(
                x => x.Id == participantId && (access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id))
            );

            var participantHasWebChatEnabled = await _agentPluginRepository.AnyAsync(
                x => x.AgentId == participant.Id && x.PluginName == WebChatPluginName && x.IsEnabled
            );

            if (!participantHasWebChatEnabled)
            {
                throw new UserFriendlyException(L["ChatAgentWebChatNotEnabled"]);
            }
        }

        var entity = new ChatSession
        {
            UserId = userId,
            AgentId = agent.Id,
            Mode = input.Mode,
            SynthesizeWithCoordinator = input.Mode == ChatSessionMode.Multi && input.SynthesizeWithCoordinator,
            Title = string.Empty
        };

        await _chatSessionRepository.InsertAsync(entity);

        foreach (var participantId in participantIds)
        {
            await _chatSessionParticipantRepository.InsertAsync(new ChatSessionParticipant
            {
                ChatSessionId = entity.Id,
                AgentId = participantId
            });
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        return await MapToDtoAsync(entity, agent.Name);
    }

    [Authorize]
    public async Task<ChatSessionDto> RenameAsync(RenameChatSessionDto input)
    {
        var session = await GetOwnedSessionAsync(input.Id);

        session.Title = input.Title.Trim();

        await _chatSessionRepository.UpdateAsync(session);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return await GetAsync(input.Id);
    }

    [Authorize]
    public async Task DeleteAsync(Guid id)
    {
        var session = await GetOwnedSessionAsync(id);

        // The session is only soft deleted, so the text copied into its summary has to be cleared.
        session.Summary = null;

        await _automationRunRepository.DeleteDirectAsync(x => x.ChatSessionId == id);
        await _chatSessionMessageRepository.DeleteAsync(x => x.ChatSessionId == id);
        await _chatSessionParticipantRepository.DeleteAsync(x => x.ChatSessionId == id);
        await _chatSessionRepository.DeleteAsync(session);
        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    [Authorize]
    public async Task<ChatSessionMessageDto> AppendMessageAsync(AppendChatSessionMessageDto input) =>
        await AppendInternalAsync(input, CurrentUser.GetId(), ChatMessageRole.User);

    public async Task<ChatSessionMessageDto> AppendMessageForUserAsync(Guid userId, AppendChatSessionMessageDto input)
    {
        var ambientUserId = CurrentUser.Id;

        if (ambientUserId.HasValue && ambientUserId.Value != userId)
        {
            throw new AbpAuthorizationException();
        }

        return await AppendInternalAsync(input, userId, input.Role);
    }

    private async Task<ChatSessionMessageDto> AppendInternalAsync(
        AppendChatSessionMessageDto input,
        Guid actingUserId,
        ChatMessageRole role)
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);

        var session = await _chatSessionRepository.GetAsync(
            x => x.Id == input.ChatSessionId && (canViewAll || x.UserId == actingUserId)
        );

        if (input.AgentId.HasValue && input.AgentId.Value != session.AgentId)
        {
            var isParticipant = await _chatSessionParticipantRepository.AnyAsync(
                x => x.ChatSessionId == session.Id && x.AgentId == input.AgentId.Value
            );

            if (!isParticipant)
            {
                throw new UserFriendlyException(L["ChatSessionAgentNotParticipant"]);
            }
        }

        if (role == ChatMessageRole.User && !canViewAll)
        {
            await CheckSessionAgentsUsableAsync(session, actingUserId);
        }

        var entity = new ChatSessionMessage
        {
            ChatSessionId = session.Id,
            AgentId = input.AgentId,
            Role = role,
            ContentType = input.ContentType,
            Content = input.Content,
            FileName = input.FileName,
            DeliveredAt = role == ChatMessageRole.Assistant ? DateTime.UtcNow : null
        };

        await _chatSessionMessageRepository.InsertAsync(entity);

        session.LastMessageAt = DateTime.UtcNow;

        if (role == ChatMessageRole.User
            && input.ContentType == ChatMessageContentType.Text
            && string.IsNullOrWhiteSpace(session.Title))
        {
            session.Title = CreateTitle(input.Content);
        }

        await _chatSessionRepository.UpdateAsync(session);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return MapToDto(entity);
    }

    [Authorize]
    public async Task<List<PendingChatUserMessageDto>> GetPendingUserMessagesAsync()
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();

        var sessions = await AsyncExecuter.ToListAsync(
            (await _chatSessionRepository.GetQueryableAsync())
            .Where(x => canViewAll || x.UserId == userId)
            .Select(x => new { x.Id, x.AgentId })
        );

        if (sessions.Count == 0)
        {
            return [];
        }

        var sessionIds = sessions.Select(x => x.Id).ToList();

        // Queued messages are sent as soon as they are listed, so revoked agents must not show up here.
        if (!canViewAll)
        {
            var participants = await GetParticipantsAsync(sessionIds);
            var blockedAgentIds = await _chatSessionAgentAccessChecker.GetBlockedAgentIdsAsync(
                sessions.Select(x => x.AgentId).Concat(participants.Values.SelectMany(x => x)),
                userId
            );

            sessionIds = sessions
                .Where(x => !blockedAgentIds.Contains(x.AgentId)
                            && !participants.GetValueOrDefault(x.Id, []).Any(blockedAgentIds.Contains))
                .Select(x => x.Id)
                .ToList();
        }

        var messages = await AsyncExecuter.ToListAsync(
            (await _chatSessionMessageRepository.GetQueryableAsync())
            .Where(x => sessionIds.Contains(x.ChatSessionId)
                        && x.Role == ChatMessageRole.User
                        && x.DeliveredAt == null)
            .OrderBy(x => x.CreationTime)
        );

        return messages.Select(x => new PendingChatUserMessageDto
        {
            Id = x.Id,
            ChatSessionId = x.ChatSessionId,
            AgentId = x.AgentId,
            ContentType = x.ContentType,
            Content = x.Content,
            FileName = x.FileName,
            CreationTime = x.CreationTime
        }).ToList();
    }

    [Authorize]
    public async Task<ChatSessionMessageDto> MarkMessageDeliveredAsync(Guid messageId)
    {
        var entity = await _chatSessionMessageRepository.GetAsync(messageId);

        await GetOwnedSessionAsync(entity.ChatSessionId);

        entity.DeliveredAt ??= DateTime.UtcNow;

        await _chatSessionMessageRepository.UpdateAsync(entity);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return MapToDto(entity);
    }

    private async Task CheckSessionAgentsUsableAsync(ChatSession session, Guid userId)
    {
        var participants = await _chatSessionParticipantRepository.GetListAsync(x => x.ChatSessionId == session.Id);
        var blockedAgentIds = await _chatSessionAgentAccessChecker.GetBlockedAgentIdsAsync(
            participants.Select(x => x.AgentId).Append(session.AgentId),
            userId
        );

        if (blockedAgentIds.Count > 0)
        {
            throw new UserFriendlyException(L["ChatAgentAccessRevoked"]);
        }
    }

    private async Task<ChatSession> GetOwnedSessionAsync(Guid id)
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();

        return await _chatSessionRepository.GetAsync(x => x.Id == id && (canViewAll || x.UserId == userId));
    }

    private async Task<Dictionary<Guid, string>> GetAgentNamesAsync(IEnumerable<Guid> agentIds)
    {
        var ids = agentIds.Distinct().ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        var agents = await _agentRepository.GetListAsync(x => ids.Contains(x.Id));

        return agents.ToDictionary(x => x.Id, x => x.Name);
    }

    private async Task<Dictionary<Guid, List<Guid>>> GetParticipantsAsync(IEnumerable<Guid> sessionIds)
    {
        var ids = sessionIds.Distinct().ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        var participants = await _chatSessionParticipantRepository.GetListAsync(x => ids.Contains(x.ChatSessionId));

        return participants
            .GroupBy(x => x.ChatSessionId)
            .ToDictionary(x => x.Key, x => x.Select(p => p.AgentId).ToList());
    }

    private async Task<ChatSessionDto> MapToDtoAsync(ChatSession session, string? agentName = null)
    {
        agentName ??= (await _agentRepository.GetListAsync(x => x.Id == session.AgentId)).FirstOrDefault()?.Name;

        var messages = await AsyncExecuter.ToListAsync(
            (await _chatSessionMessageRepository.GetQueryableAsync())
            .Where(x => x.ChatSessionId == session.Id)
            .OrderBy(x => x.CreationTime)
        );

        var participants = await _chatSessionParticipantRepository.GetListAsync(
            x => x.ChatSessionId == session.Id
        );

        return new ChatSessionDto
        {
            Id = session.Id,
            AgentId = session.AgentId,
            Mode = session.Mode,
            SynthesizeWithCoordinator = session.SynthesizeWithCoordinator,
            ParticipantAgentIds = participants.Select(x => x.AgentId).ToList(),
            AgentName = agentName ?? string.Empty,
            Title = session.Title,
            LastMessageAt = session.LastMessageAt,
            CreationTime = session.CreationTime,
            Messages = messages.Select(MapToDto).ToList()
        };
    }

    private static string CreateTitle(string content)
    {
        var firstLine = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? string.Empty;

        return firstLine.Length <= MaxTitleLength ? firstLine : firstLine[..MaxTitleLength].Trim();
    }

    private static ChatSessionListDto MapToListDto(
        ChatSession session,
        IReadOnlyDictionary<Guid, string> agentNames,
        IReadOnlyDictionary<Guid, List<Guid>> participants) =>
        new()
        {
            Id = session.Id,
            AgentId = session.AgentId,
            Mode = session.Mode,
            SynthesizeWithCoordinator = session.SynthesizeWithCoordinator,
            ParticipantAgentIds = participants.GetValueOrDefault(session.Id, []),
            AgentName = agentNames.GetValueOrDefault(session.AgentId, string.Empty),
            Title = session.Title,
            LastMessageAt = session.LastMessageAt,
            CreationTime = session.CreationTime
        };

    private static ChatSessionMessageDto MapToDto(ChatSessionMessage message) =>
        new()
        {
            Id = message.Id,
            ChatSessionId = message.ChatSessionId,
            AgentId = message.AgentId,
            Role = message.Role,
            ContentType = message.ContentType,
            Content = message.Content,
            FileName = message.FileName,
            DeliveredAt = message.DeliveredAt,
            CreationTime = message.CreationTime
        };
}