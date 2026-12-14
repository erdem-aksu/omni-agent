namespace OmniAgent.Agents;

public class AgentResourceLimitsDto
{
    public long? MemoryLimit { get; set; }

    public long? CpuQuota { get; set; }

    public long? CpuShares { get; set; }

    public ushort? BlkioWeight { get; set; }
}