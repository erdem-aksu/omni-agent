namespace OmniAgent.Twitter.Models;

public class AnnotationEntity
{
    public int Start { get; set; }

    public int End { get; set; }

    public string NormalizedText { get; set; } = null!;

    public double Probability { get; set; }

    public string Type { get; set; } = null!;
}