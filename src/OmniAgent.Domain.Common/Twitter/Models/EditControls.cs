using System;

namespace OmniAgent.Twitter.Models;

public class EditControls
{
    public bool IsEditEligible { get; set; }

    public DateTime EditableUntil { get; set; }

    public int EditsRemaining { get; set; }
}