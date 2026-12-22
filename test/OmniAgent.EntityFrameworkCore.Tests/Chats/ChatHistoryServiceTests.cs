using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Chats;

public class ChatHistoryServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private ChatHistoryService History => ServiceProvider.GetRequiredService<ChatHistoryService>();

    [Fact]
    public async Task Get_Should_Return_Every_Message_Before_The_Given_One()
    {
        var session = await CreateSessionAsync();
        var messages = new ChatSessionMessage[60];

        for (var i = 0; i < messages.Length; i++)
        {
            messages[i] = await AddMessageAsync(session.Id, $"message {i}");
        }

        var history = (await History.GetAsync(session.Id, messages[59].Id)).ShouldNotBeNull();

        history.Select(x => x.Text).ShouldBe(Enumerable.Range(0, 59).Select(x => $"User: message {x}"));
    }

    [Fact]
    public async Task Saved_Summary_Should_Replace_The_Messages_It_Covers_And_Only_Move_Forward()
    {
        var session = await CreateSessionAsync();
        var first = await AddMessageAsync(session.Id, "first");
        var second = await AddMessageAsync(session.Id, "second");
        await AddMessageAsync(session.Id, "third");

        await History.SaveSummaryAsync(session.Id, session.AgentId, "two messages", second.Id);
        await History.SaveSummaryAsync(session.Id, session.AgentId, "the same messages again", second.Id);
        await History.SaveSummaryAsync(session.Id, session.AgentId, "one message", first.Id);
        await History.SaveSummaryAsync(session.Id, Guid.NewGuid(), "from a stranger", second.Id);

        var history = (await History.GetAsync(session.Id, null)).ShouldNotBeNull();

        history.Count.ShouldBe(2);
        history[0].MessageId.ShouldBe(Guid.Empty);
        history[0].Text.ShouldEndWith("\ntwo messages");
        history[1].Text.ShouldBe("User: third");
    }

    [Fact]
    public async Task Attachment_Should_Be_Returned_Only_To_An_Agent_Of_Its_Session()
    {
        var session = await CreateSessionAsync();
        var otherSession = await CreateSessionAsync();
        var text = await AddMessageAsync(session.Id, "text");
        var attachment = await AddMessageAsync(session.Id, "data:image/png;base64,AQID", ChatMessageContentType.Image);

        (await History.GetAttachmentAsync(session.Id, session.AgentId, attachment.Id)).ShouldBe(attachment.Content);
        (await History.GetAttachmentAsync(session.Id, session.AgentId, text.Id)).ShouldBeNull();
        (await History.GetAttachmentAsync(session.Id, otherSession.AgentId, attachment.Id)).ShouldBeNull();
        (await History.GetAttachmentAsync(otherSession.Id, otherSession.AgentId, attachment.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task Marking_Delivered_Should_Only_Change_Listed_Messages_Of_The_Session()
    {
        var session = await CreateSessionAsync();
        var otherSession = await CreateSessionAsync();
        var listed = await AddMessageAsync(session.Id, "listed");
        await AddMessageAsync(session.Id, "unlisted");
        var other = await AddMessageAsync(otherSession.Id, "other");

        await History.MarkDeliveredAsync(session.Id, [listed.Id, other.Id]);

        var repository = ServiceProvider.GetRequiredService<IRepository<ChatSessionMessage, Guid>>();
        var delivered = await WithUnitOfWorkAsync(
            async () => await repository.AsyncExecuter.ToListAsync(
                (await repository.GetQueryableAsync()).Where(x => x.DeliveredAt != null).Select(x => x.Id)
            )
        );

        delivered.ShouldBe(new[] { listed.Id });
    }

    private async Task<ChatSession> CreateSessionAsync()
    {
        var userId = Guid.NewGuid();
        await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);

        var node = await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>()
            .InsertAsync(new Node { Name = $"node-{userId:N}", Host = "localhost", Config = "{}", MaxAgents = 1 }, autoSave: true);

        var agent = await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>()
            .InsertAsync(
                new Agent { Name = $"agent-{userId:N}", Version = "latest", UserId = userId, NodeId = node.Id },
                autoSave: true
            );

        return await ServiceProvider.GetRequiredService<IRepository<ChatSession, Guid>>()
            .InsertAsync(new ChatSession { UserId = userId, AgentId = agent.Id }, autoSave: true);
    }

    private Task<ChatSessionMessage> AddMessageAsync(
        Guid sessionId,
        string content,
        ChatMessageContentType contentType = ChatMessageContentType.Text) =>
        ServiceProvider.GetRequiredService<IRepository<ChatSessionMessage, Guid>>()
            .InsertAsync(
                new ChatSessionMessage { ChatSessionId = sessionId, Role = ChatMessageRole.User, ContentType = contentType, Content = content },
                autoSave: true
            );
}