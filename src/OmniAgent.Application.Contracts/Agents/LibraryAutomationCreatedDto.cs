using System;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class LibraryAutomationCreatedDto : EntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid? AgentId { get; set; }

    public string? AgentName { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? LongDescription { get; set; }

    public string? ThumbnailPath { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? CategoryIcon { get; set; }

    public string? CategoryColor { get; set; }

    public LibraryAutomationStatus Status { get; set; }

    public string? RejectionReason { get; set; }

    public bool HasPendingChange { get; set; }

    public bool IsVerified { get; set; }

    public bool IsFeatured { get; set; }

    public int UsageCount { get; set; }

    public int AutomationsCount { get; set; }

    public int PluginsCount { get; set; }

    public DateTime CreationTime { get; set; }

    public DateTime? LastModificationTime { get; set; }
}