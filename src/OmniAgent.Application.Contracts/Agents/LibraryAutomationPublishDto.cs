using System;
using OmniAgent.Files;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class LibraryAutomationPublishDto : IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? LongDescription { get; set; }

    public string? ThumbnailPath { get; set; }

    public ImageSaveDto? ThumbnailFile { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CustomCategoryName { get; set; }

    public LibraryAutomationStatus Status { get; set; }

    public bool DiscardPendingChanges { get; set; }

    public Guid? UserId { get; set; }
}