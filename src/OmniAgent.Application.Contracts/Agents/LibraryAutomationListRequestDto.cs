using System;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class LibraryAutomationListRequestDto : PagedListRequestDto
{
    public Guid? CategoryId { get; set; }

    public bool IsVerified { get; set; }

    public bool IsOfficial { get; set; }

    public bool IsFeatured { get; set; }

    public LibraryAutomationSortBy SortBy { get; set; } = LibraryAutomationSortBy.Featured;
}