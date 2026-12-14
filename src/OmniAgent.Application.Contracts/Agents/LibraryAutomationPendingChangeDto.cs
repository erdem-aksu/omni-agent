using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class LibraryAutomationPendingChangeDto : EntityDto<Guid>
{
    public Guid LibraryAutomationId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? LongDescription { get; set; }

    public string? ThumbnailPath { get; set; }

    public string? AgentBio { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public List<LibraryAutomationMcpServerDto> McpServers { get; set; } = [];

    public List<LibraryAutomationEntryDto> Automations { get; set; } = [];

    public List<LibraryAutomationPluginDto> Plugins { get; set; } = [];

    public LibraryAutomationModelConfigDto ModelConfig { get; set; } = new();
}
