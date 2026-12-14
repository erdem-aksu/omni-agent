using System;
using OmniAgent.Agents;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Chats;

public class ChatableAgentDto : EntityDto<Guid>
{
    public string Name { get; set; } = string.Empty;

    public AgentStatus Status { get; set; }

    public bool IsShared { get; set; }
}