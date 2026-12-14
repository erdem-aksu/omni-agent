namespace OmniAgent.Twitter.Models;

public class ContextAnnotation
{
    public ContextAnnotationDomain Domain { get; set; } = new();

    public ContextAnnotationEntity Entity { get; set; } = new();
}