using System;
using System.Collections.Generic;
using OmniAgent.Files;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class LibraryAutomationDto : AuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid? AgentId { get; set; }

    public Guid? UserId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? LongDescription { get; set; }

    public string? ThumbnailPath { get; set; }

    public ImageSaveDto? ThumbnailFile { get; set; }

    public string? AgentBio { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CustomCategoryName { get; set; }

    public string? CategoryName { get; set; }

    public LibraryAutomationStatus Status { get; set; }

    public string? RejectionReason { get; set; }

    public bool IsVerified { get; set; }

    public bool IsFeatured { get; set; }

    public int DisplayOrder { get; set; }

    public List<LibraryAutomationMcpServerDto> McpServers { get; set; } = [];

    public List<LibraryAutomationEntryDto> Automations { get; set; } = [];

    public List<LibraryAutomationPluginDto> Plugins { get; set; } = [];

    public LibraryAutomationModelConfigDto ModelConfig { get; set; } = new();

    public LibraryAutomationPendingChangeDto? PendingChange { get; set; }

    public bool DiscardPendingChanges { get; set; }
}