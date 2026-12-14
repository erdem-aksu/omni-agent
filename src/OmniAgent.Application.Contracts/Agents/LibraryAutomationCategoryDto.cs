using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class LibraryAutomationCategoryDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;

    public string Slug { get; set; } = null!;

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; }
}