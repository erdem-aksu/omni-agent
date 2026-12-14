using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Chats;

public class RenameChatSessionDto : EntityDto<Guid>
{
    public string Title { get; set; } = string.Empty;
}