namespace OmniAgent.Agents;

public class FileApprovalDecideDto
{
    public string Id { get; set; } = null!;

    public string DirectoryPath { get; set; } = null!;

    public bool Approved { get; set; }
}