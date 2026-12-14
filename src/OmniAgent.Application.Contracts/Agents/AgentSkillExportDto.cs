namespace OmniAgent.Agents;

public class AgentSkillExportDto
{
    public string FileName { get; set; } = null!;

    public byte[] Content { get; set; } = null!;
}