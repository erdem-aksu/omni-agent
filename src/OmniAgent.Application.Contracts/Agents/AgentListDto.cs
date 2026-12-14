using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentListDto : AuditedEntityDto<Guid>
{
    public string Name { get; set; } = null!;

    public string Version { get; set; } = null!;

    public AgentStatus Status { get; set; }

    public string UserName { get; set; } = null!;

    public string UserEmail { get; set; } = null!;

    public string ServerName { get; set; } = null!;

    public string? Description { get; set; }

    public string? ModelConfigType { get; set; }

    public string? ModelConfigModel { get; set; }

    public int AutomationsCount { get; set; }

    public int PluginsCount { get; set; }

    public int McpServersCount { get; set; }

    public bool IsShared { get; set; }
}