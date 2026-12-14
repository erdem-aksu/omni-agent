using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Identity;

namespace OmniAgent.Agents;

public class LibraryAutomation : FullAuditedAggregateRoot<Guid>, ILibraryAutomationData
{
    public Guid? UserId { get; set; }

    public Guid? AgentId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? LongDescription { get; set; }

    public string? ThumbnailPath { get; set; }

    public string? AgentBio { get; set; }

    public Guid? CategoryId { get; set; }

    public LibraryAutomationCategory? Category { get; set; }

    public LibraryAutomationStatus Status { get; set; } = LibraryAutomationStatus.Draft;

    public string? RejectionReason { get; set; }

    public bool IsVerified { get; set; }

    public bool IsFeatured { get; set; }

    public int UsageCount { get; set; }

    public int DisplayOrder { get; set; } = 1000;

    public List<LibraryAutomationMcpServer> McpServers { get; set; } = [];

    public List<LibraryAutomationEntry> Automations { get; set; } = [];

    public List<LibraryAutomationPlugin> Plugins { get; set; } = [];

    public LibraryAutomationModelConfig ModelConfig
    {
        get => field ?? new LibraryAutomationModelConfig();
        set;
    } = new();

    [NotMapped]
    public LibraryAutomationPendingChange? PendingChange { get; set; }

    public Agent? Agent { get; set; }

    public IdentityUser? User { get; set; }

    public LibraryAutomation()
    {
    }

    public LibraryAutomation(Guid id) : base(id)
    {
    }
}