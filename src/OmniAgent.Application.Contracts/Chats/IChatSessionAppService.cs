using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Chats;

public interface IChatSessionAppService : IApplicationService
{
    Task<List<ChatSessionListDto>> GetListAsync();

    Task<ChatSessionDto> GetAsync(Guid id);

    Task<List<ChatableAgentDto>> GetChatableAgentsAsync();

    Task<ChatSessionDto> CreateAsync(CreateChatSessionDto input);

    Task<ChatSessionDto> RenameAsync(RenameChatSessionDto input);

    Task DeleteAsync(Guid id);

    Task<ChatSessionMessageDto> AppendMessageAsync(AppendChatSessionMessageDto input);

    [RemoteService(IsEnabled = false)]
    Task<ChatSessionMessageDto> AppendMessageForUserAsync(Guid userId, AppendChatSessionMessageDto input);

    Task<List<PendingChatUserMessageDto>> GetPendingUserMessagesAsync();

    Task<ChatSessionMessageDto> MarkMessageDeliveredAsync(Guid messageId);
}