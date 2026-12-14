using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Chats;

[RemoteService(IsEnabled = false)]
public interface IChatPendingActionAppService : IApplicationService
{
    Task<ChatPendingActionDto> CreateAsync(Guid userId, CreateChatPendingActionDto input);

    Task<ChatPendingActionDto> GetAsync(Guid userId, Guid actionId);

    Task<List<ChatPendingActionDto>> GetBySessionAsync(Guid userId, Guid chatSessionId);

    Task<ChatPendingActionDto> ExecuteAsync(Guid userId, Guid actionId);

    Task<ChatPendingActionDto> CancelAsync(Guid userId, Guid actionId);
}