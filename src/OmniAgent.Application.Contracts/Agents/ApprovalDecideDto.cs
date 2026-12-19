using System;

namespace OmniAgent.Agents;

public class ApprovalDecideDto
{
    public Guid Id { get; set; }

    public bool Approved { get; set; }

    public string? Answer { get; set; }
}