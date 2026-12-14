using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class LibraryAutomationListDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;

    public Guid? UserId { get; set; }

    public Guid? AgentId { get; set; }

    public string? AgentName { get; set; }

    public string? Description { get; set; }

    public string? ThumbnailPath { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public LibraryAutomationStatus Status { get; set; }

    public bool IsVerified { get; set; }

    public bool IsFeatured { get; set; }

    public int UsageCount { get; set; }

    public int DisplayOrder { get; set; }

    public string? UserName { get; set; }

    public DateTime CreationTime { get; set; }

    public DateTime? LastModificationTime { get; set; }
}