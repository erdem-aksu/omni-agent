using System;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using MudBlazor;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Pages.Automations;
using OmniAgent.Blazor.Helpers;
using OmniAgent.Blazor.Services;
using OmniAgent.Chats;
using OmniAgent.Data;
using OmniAgent.Localization;
using OmniAgent.Sharing;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Volo.Abp.Users;
using Xunit;

namespace OmniAgent.Blazor.Components.Pages.Chats;

public class ChatSynthesisTests : AutomationComponentTestBase
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _sessionId = Guid.NewGuid();
    private readonly Guid _coordinatorId = Guid.NewGuid();
    private readonly Guid _participantId = Guid.NewGuid();
    private readonly IChatSessionAppService _sessions = Substitute.For<IChatSessionAppService>();
    private readonly IAgentPresenceStore _presenceStore = Substitute.For<IAgentPresenceStore>();

    [Fact]
    public async Task An_unreachable_coordinator_should_be_reported_in_the_chat()
    {
        var chatService = CreateChatService();
        RegisterServices(chatService);
        _presenceStore.GetStatusAsync(_participantId).Returns(AgentPresenceStatus.Online);
        _presenceStore.GetStatusAsync(_coordinatorId).Returns(AgentPresenceStatus.Offline);

        var cut = Render<Chat>(parameters => parameters.Add(x => x.CurrentSessionId, _sessionId));

        cut.WaitForElement("textarea").Input("question");
        cut.FindComponents<MudIconButton>()[^1].Find("button").Click();
        cut.WaitForAssertion(() => _sessions.Received(1).MarkMessageDeliveredAsync(Arg.Any<Guid>()));

        await chatService.SendChatResponseToUser(_participantId.ToString(), "answer", _sessionId.ToString());

        await _sessions.Received(1).AppendMessageForUserAsync(
            _userId,
            Arg.Is<AppendChatSessionMessageDto>(
                x => x.Role == ChatMessageRole.System && x.Content == "ChatSynthesisNotDelivered"
            )
        );
    }

    private ChatService CreateChatService()
    {
        var sessionRepository = Substitute.For<IRepository<ChatSession, Guid>>();
        sessionRepository.FindAsync(_sessionId).ReturnsForAnyArgs(
            Task.FromResult<ChatSession?>(new ChatSession(_sessionId) { UserId = _userId, AgentId = _coordinatorId })
        );
        var agentRepository = Substitute.For<IRepository<Agent, Guid>>();
        agentRepository.GetListAsync(Arg.Any<Expression<Func<Agent, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns([]);
        var resourceAccessPolicy = new ResourceAccessPolicy(
            [],
            Substitute.For<IRepository<ResourceShare, Guid>>(),
            Substitute.For<IRepository<IdentityUser, Guid>>(),
            Substitute.For<IPermissionChecker>(),
            Substitute.For<IClock>(),
            Substitute.For<IStringLocalizer<OmniAgentResource>>()
        );
        var accessPolicy = new AgentAccessPolicy(
            resourceAccessPolicy,
            Substitute.For<IRepository<AgentPlugin, Guid>>(),
            Substitute.For<IRepository<AgentMcpServer, Guid>>(),
            null!,
            null!,
            Substitute.For<IAuthorizationService>()
        );
        var services = new ServiceCollection();
        services.AddSingleton(
            new ChatSessionAgentAccessChecker(
                agentRepository,
                sessionRepository,
                accessPolicy,
                Substitute.For<IUnitOfWorkManager>()
            )
        );

        return new ChatService(
            Substitute.For<IDistributedEventBus>(),
            new AbpAsyncTimer(),
            new AgentActivityRegistry(),
            _presenceStore,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<ChatService>>()
        );
    }

    private void RegisterServices(ChatService chatService)
    {
        SettingProvider.GetOrNullAsync(Arg.Any<string>()).Returns("0");
        _sessions.GetChatableAgentsAsync().Returns([]);
        _sessions.GetRegistrationsAsync().Returns([]);
        _sessions.GetPendingUserMessagesAsync().Returns([]);
        _sessions.GetPagedListAsync(Arg.Any<ChatSessionListRequestDto>())
            .Returns(new PagedListDto<ChatSessionListDto>([], 0, 10, 0));
        _sessions.GetAsync(_sessionId).Returns(
            new ChatSessionDto
            {
                Id = _sessionId,
                AgentId = _coordinatorId,
                AgentName = "Coordinator",
                Mode = ChatSessionMode.Multi,
                SynthesizeWithCoordinator = true,
                ParticipantAgentIds = [_participantId]
            }
        );
        _sessions.AppendMessageAsync(Arg.Any<AppendChatSessionMessageDto>())
            .Returns(call => ToMessage(call.Arg<AppendChatSessionMessageDto>()));
        _sessions.AppendMessageForUserAsync(Arg.Any<Guid>(), Arg.Any<AppendChatSessionMessageDto>())
            .Returns(call => ToMessage(call.Arg<AppendChatSessionMessageDto>()));

        var pendingActions = Substitute.For<IChatPendingActionAppService>();
        pendingActions.GetBySessionAsync(Arg.Any<Guid>(), Arg.Any<Guid>()).Returns([]);
        var approvals = Substitute.For<IApprovalAppService>();
        approvals.GetPendingByChatSessionAsync(Arg.Any<Guid>()).Returns([]);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(_userId);
        var principalAccessor = Substitute.For<ICurrentPrincipalAccessor>();
        principalAccessor.Principal.Returns(new ClaimsPrincipal());

        var services = (IServiceCollection) Services;
        services.AddSingleton(chatService);
        services.AddSingleton(new ChatRateLimitService(SettingProvider));
        services.AddSingleton(new MarkdownHelper());
        services.AddSingleton(Substitute.For<IHttpContextAccessor>());
        services.AddSingleton(_sessions);
        services.AddSingleton(pendingActions);
        services.AddSingleton(approvals);
        services.AddSingleton(currentUser);
        services.AddSingleton(principalAccessor);
        services.AddSingleton(new AgentActivityRegistry());
    }

    private static ChatSessionMessageDto ToMessage(AppendChatSessionMessageDto input) =>
        new()
        {
            Id = Guid.NewGuid(),
            ChatSessionId = input.ChatSessionId,
            AgentId = input.AgentId,
            Role = input.Role,
            ContentType = input.ContentType,
            Content = input.Content
        };
}