using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class LibraryAutomationPublicListDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? ThumbnailPath { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? CategoryIcon { get; set; }

    public string? CategoryColor { get; set; }

    public bool IsVerified { get; set; }

    public bool IsFeatured { get; set; }

    public int UsageCount { get; set; }

    public int DisplayOrder { get; set; }

    public string? UserName { get; set; }

    public DateTime CreationTime { get; set; }

    public DateTime? LastModificationTime { get; set; }
}