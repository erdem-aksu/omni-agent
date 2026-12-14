using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class LibraryAutomationCategory : FullAuditedAggregateRoot<Guid>
{
    public string Name { get; set; } = null!;

    public string Slug { get; set; } = null!;

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public LibraryAutomationCategory()
    {
    }

    public LibraryAutomationCategory(Guid id)
        : base(id)
    {
    }
}