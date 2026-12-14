namespace OmniAgent.Reports;

public class TokenUsageDto
{
    public long Used { get; set; }

    // Zero means unlimited.
    public long Limit { get; set; }
}