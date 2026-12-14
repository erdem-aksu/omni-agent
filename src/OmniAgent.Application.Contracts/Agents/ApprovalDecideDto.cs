using System;

namespace OmniAgent.Agents;

public class ApprovalDecideDto
{
    public string Id { get; set; } = null!;

    public Guid? RequestId { get; set; }

    public string DirectoryPath { get; set; } = null!;

    public bool Approved { get; set; }
}