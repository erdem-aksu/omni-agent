using OmniAgent.Data;

namespace OmniAgent.Agents;

public class LibraryAutomationCreatedListRequestDto : PagedListRequestDto
{
    public LibraryAutomationStatus? Status { get; set; }
}
