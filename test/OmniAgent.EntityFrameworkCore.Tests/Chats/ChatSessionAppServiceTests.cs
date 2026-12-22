using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Chats;

public class ChatSessionAppServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IChatSessionAppService ChatSessionAppService =>
        ServiceProvider.GetRequiredService<IChatSessionAppService>();

    private async Task EnsureUserAsync(Guid userId)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == userId))
        {
            await userRepository.InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);
        }
    }

    private async Task<Agent> CreateAgentAsync(string name, bool webChatEnabled)
    {
        await EnsureUserAsync(CurrentUserId);

        var serverRepository = ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();
        var agentRepository = ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();
        var agentPluginRepository = ServiceProvider.GetRequiredService<IRepository<AgentPlugin, Guid>>();

        var server = new Node
        {
            Name = $"server-{Guid.NewGuid():N}",
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10
        };

        await serverRepository.InsertAsync(server, autoSave: true);

        var agent = new Agent
        {
            Name = name,
            Version = "latest",
            Status = AgentStatus.Running,
            UserId = CurrentUserId,
            NodeId = server.Id
        };

        await agentRepository.InsertAsync(agent, autoSave: true);

        await agentPluginRepository.InsertAsync(new AgentPlugin
        {
            AgentId = agent.Id,
            PluginName = "WebChat",
            IsEnabled = webChatEnabled,
            Configuration = new AgentPluginConfigurationDictionary()
        }, autoSave: true);

        return agent;
    }

    [Fact]
    public async Task AgentMessageWriter_Should_Save_Replies_Of_Session_Agents_Only()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"chat-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var other = await CreateAgentAsync($"other-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });
            var writer = ServiceProvider.GetRequiredService<ChatAgentMessageWriter>();

            (await writer.AppendAsync(session.Id, agent.Id, ChatMessageContentType.Text, "Done")).ShouldBeTrue();
            (await writer.AppendAsync(session.Id, other.Id, ChatMessageContentType.Text, "Intruder")).ShouldBeFalse();
            (await writer.AppendAsync(Guid.NewGuid(), agent.Id, ChatMessageContentType.Text, "Nowhere")).ShouldBeFalse();

            var message = (await ChatSessionAppService.GetAsync(session.Id)).Messages.ShouldHaveSingleItem();

            message.Role.ShouldBe(ChatMessageRole.Assistant);
            message.AgentId.ShouldBe(agent.Id);
            message.Content.ShouldBe("Done");
        });
    }

    [Fact]
    public async Task Create_And_Append_Messages_Should_Persist_And_Set_Title()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"chat-agent-{Guid.NewGuid():N}", webChatEnabled: true);

            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            session.Title.ShouldBeEmpty();
            session.AgentName.ShouldBe(agent.Name);
            session.Messages.ShouldBeEmpty();

            await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                Role = ChatMessageRole.User,
                Content = "Hello world\nsecond line"
            });

            await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                Role = ChatMessageRole.Assistant,
                Content = "Hi there"
            });

            var loaded = await ChatSessionAppService.GetAsync(session.Id);

            loaded.Title.ShouldBe("Hello world");
            loaded.LastMessageAt.ShouldNotBeNull();
            loaded.Messages.Count.ShouldBe(2);
            loaded.Messages.First().Role.ShouldBe(ChatMessageRole.User);
            loaded.Messages.Last().Content.ShouldBe("Hi there");

            var list = (await ChatSessionAppService.GetPagedListAsync(new ChatSessionListRequestDto())).Items;
            list.ShouldContain(x => x.Id == session.Id && x.AgentName == agent.Name);
        });
    }

    [Fact]
    public async Task Create_Without_WebChat_Enabled_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"no-webchat-agent-{Guid.NewGuid():N}", webChatEnabled: false);

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id })
            );
        });
    }

    [Fact]
    public async Task GetChatableAgents_Should_Only_Return_WebChat_Agents()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var enabledAgent = await CreateAgentAsync($"chatable-{Guid.NewGuid():N}", webChatEnabled: true);
            var disabledAgent = await CreateAgentAsync($"not-chatable-{Guid.NewGuid():N}", webChatEnabled: false);

            var agents = await ChatSessionAppService.GetChatableAgentsAsync();

            agents.ShouldContain(x => x.Id == enabledAgent.Id);
            agents.ShouldNotContain(x => x.Id == disabledAgent.Id);
        });
    }

    [Fact]
    public async Task Session_Of_Another_User_Should_Not_Be_Accessible()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"foreign-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var sessionRepository = ServiceProvider.GetRequiredService<IRepository<ChatSession, Guid>>();

            var foreignUserId = Guid.NewGuid();
            await EnsureUserAsync(foreignUserId);

            var foreignSession = new ChatSession
            {
                UserId = foreignUserId,
                AgentId = agent.Id,
                Title = "foreign"
            };

            await sessionRepository.InsertAsync(foreignSession, autoSave: true);

            var canViewAll = await ServiceProvider.GetRequiredService<Volo.Abp.Authorization.Permissions.IPermissionChecker>()
                .IsGrantedAsync(null, OmniAgentPermissions.Agents.Default);
            var list = (await ChatSessionAppService.GetPagedListAsync(new ChatSessionListRequestDto())).Items;

            if (canViewAll)
            {
                list.ShouldContain(x => x.Id == foreignSession.Id);
                (await ChatSessionAppService.GetAsync(foreignSession.Id)).Title.ShouldBe("foreign");
            }
            else
            {
                await Should.ThrowAsync<EntityNotFoundException>(
                    async () => await ChatSessionAppService.GetAsync(foreignSession.Id)
                );

                list.ShouldNotContain(x => x.Id == foreignSession.Id);
            }
        });
    }

    [Fact]
    public async Task Pending_User_Messages_Should_Be_Listed_Until_Delivered()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"pending-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            var userMessage = await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                AgentId = agent.Id,
                Role = ChatMessageRole.User,
                Content = "queued hello"
            });

            userMessage.DeliveredAt.ShouldBeNull();

            await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                Role = ChatMessageRole.Assistant,
                Content = "instant reply"
            });

            var pending = await ChatSessionAppService.GetPendingUserMessagesAsync();

            pending.ShouldContain(x => x.Id == userMessage.Id
                                        && x.ChatSessionId == session.Id
                                        && x.AgentId == agent.Id
                                        && x.Content == "queued hello");

            var delivered = await ChatSessionAppService.MarkMessageDeliveredAsync(userMessage.Id);

            delivered.DeliveredAt.ShouldNotBeNull();

            var pendingAfter = await ChatSessionAppService.GetPendingUserMessagesAsync();
            pendingAfter.ShouldNotContain(x => x.Id == userMessage.Id);
        });
    }

    [Fact]
    public async Task Create_Multi_Session_Should_Store_Participants()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var coordinator = await CreateAgentAsync($"coordinator-{Guid.NewGuid():N}", webChatEnabled: true);
            var participant = await CreateAgentAsync($"participant-{Guid.NewGuid():N}", webChatEnabled: true);

            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto
            {
                AgentId = coordinator.Id,
                Mode = ChatSessionMode.Multi,
                ParticipantAgentIds = [participant.Id, coordinator.Id]
            });

            session.Mode.ShouldBe(ChatSessionMode.Multi);
            session.ParticipantAgentIds.ShouldContain(participant.Id);
            session.ParticipantAgentIds.ShouldNotContain(coordinator.Id);

            var loaded = await ChatSessionAppService.GetAsync(session.Id);
            loaded.ParticipantAgentIds.ShouldContain(participant.Id);

            var list = (await ChatSessionAppService.GetPagedListAsync(new ChatSessionListRequestDto())).Items;
            list.ShouldContain(x => x.Id == session.Id && x.Mode == ChatSessionMode.Multi && x.ParticipantAgentIds.Contains(participant.Id));

            var appended = await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                AgentId = participant.Id,
                Role = ChatMessageRole.Assistant,
                Content = "participant reply"
            });

            appended.AgentId.ShouldBe(participant.Id);

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
                {
                    ChatSessionId = session.Id,
                    AgentId = Guid.NewGuid(),
                    Role = ChatMessageRole.Assistant,
                    Content = "foreign reply"
                })
            );
        });
    }

    [Fact]
    public async Task Synthesis_Toggle_Should_Persist_For_Multi_And_Be_Forced_Off_For_Direct()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var coordinator = await CreateAgentAsync($"synth-coordinator-{Guid.NewGuid():N}", webChatEnabled: true);
            var participant = await CreateAgentAsync($"synth-participant-{Guid.NewGuid():N}", webChatEnabled: true);

            var multi = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto
            {
                AgentId = coordinator.Id,
                Mode = ChatSessionMode.Multi,
                SynthesizeWithCoordinator = true,
                ParticipantAgentIds = [participant.Id]
            });

            multi.SynthesizeWithCoordinator.ShouldBeTrue();

            var loadedMulti = await ChatSessionAppService.GetAsync(multi.Id);
            loadedMulti.SynthesizeWithCoordinator.ShouldBeTrue();

            var list = (await ChatSessionAppService.GetPagedListAsync(new ChatSessionListRequestDto())).Items;
            list.ShouldContain(x => x.Id == multi.Id && x.SynthesizeWithCoordinator);

            var direct = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto
            {
                AgentId = coordinator.Id,
                SynthesizeWithCoordinator = true
            });

            direct.SynthesizeWithCoordinator.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Create_Multi_Without_Participants_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var coordinator = await CreateAgentAsync($"lonely-coordinator-{Guid.NewGuid():N}", webChatEnabled: true);

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await ChatSessionAppService.CreateAsync(new CreateChatSessionDto
                {
                    AgentId = coordinator.Id,
                    Mode = ChatSessionMode.Multi
                })
            );
        });
    }

    [Fact]
    public async Task Create_Multi_With_Non_WebChat_Participant_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var coordinator = await CreateAgentAsync($"coordinator2-{Guid.NewGuid():N}", webChatEnabled: true);
            var participant = await CreateAgentAsync($"plain-participant-{Guid.NewGuid():N}", webChatEnabled: false);

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await ChatSessionAppService.CreateAsync(new CreateChatSessionDto
                {
                    AgentId = coordinator.Id,
                    Mode = ChatSessionMode.Multi,
                    ParticipantAgentIds = [participant.Id]
                })
            );
        });
    }

    [Fact]
    public async Task Pending_Attachment_Should_Keep_File_Fields()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"attachment-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            var attachment = await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                AgentId = agent.Id,
                Role = ChatMessageRole.User,
                ContentType = ChatMessageContentType.File,
                Content = "data:text/plain;base64,aGVsbG8=",
                FileName = "hello.txt"
            });

            attachment.FileName.ShouldBe("hello.txt");
            attachment.ContentType.ShouldBe(ChatMessageContentType.File);

            var pending = await ChatSessionAppService.GetPendingUserMessagesAsync();

            pending.ShouldContain(x => x.Id == attachment.Id
                                        && x.ContentType == ChatMessageContentType.File
                                        && x.FileName == "hello.txt"
                                        && x.AgentId == agent.Id);
        });
    }

    [Fact]
    public async Task Rename_And_Delete_Should_Work()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"rename-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            var renamed = await ChatSessionAppService.RenameAsync(new RenameChatSessionDto
            {
                Id = session.Id,
                Title = "My conversation"
            });

            renamed.Title.ShouldBe("My conversation");

            await ChatSessionAppService.DeleteAsync(session.Id);

            var list = (await ChatSessionAppService.GetPagedListAsync(new ChatSessionListRequestDto())).Items;
            list.ShouldNotContain(x => x.Id == session.Id);

            await Should.ThrowAsync<EntityNotFoundException>(
                async () => await ChatSessionAppService.GetAsync(session.Id)
            );
        });
    }

    [Fact]
    public async Task Delete_Should_Remove_Chat_Runs_And_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"delete-run-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });
            var run = await ServiceProvider.GetRequiredService<IAutomationRunStarter>().StartChatAsync(new ChatRunStartInput
            {
                AgentId = agent.Id,
                OwnerUserId = CurrentUserId,
                ChatSessionId = session.Id,
                EventData = new Dictionary<string, string?>
                {
                    ["SessionId"] = session.Id.ToString(),
                    ["MessageText"] = "hello"
                }
            });

            var startedRun = run.ShouldNotBeNull();
            var runRepository = ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();
            var stepRepository = ServiceProvider.GetRequiredService<IRepository<AutomationStepRun, Guid>>();
            var runId = startedRun.Id;

            startedRun.ChatSessionId.ShouldBe(session.Id);

            await ChatSessionAppService.DeleteAsync(session.Id);

            (await runRepository.AnyAsync(x => x.Id == runId)).ShouldBeFalse();
            (await stepRepository.AnyAsync(x => x.AutomationRunId == runId)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task AppendMessageForUser_Should_Persist_When_ActingUser_Is_Owner()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"foruser-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            var appended = await ChatSessionAppService.AppendMessageForUserAsync(CurrentUserId, new AppendChatSessionMessageDto
            {
                ChatSessionId = session.Id,
                AgentId = agent.Id,
                Role = ChatMessageRole.Assistant,
                Content = "hub thread reply"
            });

            appended.Content.ShouldBe("hub thread reply");
            appended.DeliveredAt.ShouldNotBeNull();

            var loaded = await ChatSessionAppService.GetAsync(session.Id);
            loaded.Messages.ShouldContain(x => x.Role == ChatMessageRole.Assistant && x.Content == "hub thread reply");
        });
    }

    [Fact]
    public async Task AppendMessageForUser_Should_Throw_When_ActingUser_Does_Not_Own_Session()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"foruser-foreign-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var sessionRepository = ServiceProvider.GetRequiredService<IRepository<ChatSession, Guid>>();

            var foreignUserId = Guid.NewGuid();
            await EnsureUserAsync(foreignUserId);

            var foreignSession = new ChatSession
            {
                UserId = foreignUserId,
                AgentId = agent.Id,
                Title = "foreign"
            };

            await sessionRepository.InsertAsync(foreignSession, autoSave: true);

            var canViewAll = await ServiceProvider.GetRequiredService<Volo.Abp.Authorization.Permissions.IPermissionChecker>()
                .IsGrantedAsync(null, OmniAgentPermissions.Agents.Default);

            if (canViewAll)
            {
                var appended = await ChatSessionAppService.AppendMessageForUserAsync(CurrentUserId, new AppendChatSessionMessageDto
                {
                    ChatSessionId = foreignSession.Id,
                    AgentId = agent.Id,
                    Role = ChatMessageRole.Assistant,
                    Content = "admin override reply"
                });

                appended.Id.ShouldNotBe(Guid.Empty);
            }
            else
            {
                await Should.ThrowAsync<EntityNotFoundException>(
                    async () => await ChatSessionAppService.AppendMessageForUserAsync(CurrentUserId, new AppendChatSessionMessageDto
                    {
                        ChatSessionId = foreignSession.Id,
                        AgentId = agent.Id,
                        Role = ChatMessageRole.Assistant,
                        Content = "should not persist"
                    })
                );
            }
        });
    }

    [Fact]
    public async Task AppendMessageForUser_Should_Throw_When_Ambient_User_Differs()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"foruser-spoof-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            await Should.ThrowAsync<AbpAuthorizationException>(
                async () => await ChatSessionAppService.AppendMessageForUserAsync(Guid.NewGuid(), new AppendChatSessionMessageDto
                {
                    ChatSessionId = session.Id,
                    AgentId = agent.Id,
                    Role = ChatMessageRole.Assistant,
                    Content = "spoofed reply"
                })
            );
        });
    }

    [Fact]
    public async Task AppendMessage_Should_Throw_When_Session_Belongs_To_Another_User()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"append-foreign-agent-{Guid.NewGuid():N}", webChatEnabled: true);
            var sessionRepository = ServiceProvider.GetRequiredService<IRepository<ChatSession, Guid>>();

            var foreignUserId = Guid.NewGuid();
            await EnsureUserAsync(foreignUserId);

            var foreignSession = new ChatSession
            {
                UserId = foreignUserId,
                AgentId = agent.Id,
                Title = "foreign"
            };

            await sessionRepository.InsertAsync(foreignSession, autoSave: true);

            var canViewAll = await ServiceProvider.GetRequiredService<Volo.Abp.Authorization.Permissions.IPermissionChecker>()
                .IsGrantedAsync(null, OmniAgentPermissions.Agents.Default);

            if (canViewAll)
            {
                var appended = await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
                {
                    ChatSessionId = foreignSession.Id,
                    AgentId = agent.Id,
                    Role = ChatMessageRole.Assistant,
                    Content = "admin override reply"
                });

                appended.Id.ShouldNotBe(Guid.Empty);
            }
            else
            {
                await Should.ThrowAsync<EntityNotFoundException>(
                    async () => await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
                    {
                        ChatSessionId = foreignSession.Id,
                        AgentId = agent.Id,
                        Role = ChatMessageRole.Assistant,
                        Content = "should not persist"
                    })
                );
            }
        });
    }
}