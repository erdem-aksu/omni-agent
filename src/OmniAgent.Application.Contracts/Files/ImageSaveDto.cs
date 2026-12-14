namespace OmniAgent.Files;

public class ImageSaveDto
{
    public byte[] Content { get; set; } = null!;

    public string Name { get; set; } = null!;

    public int? ResizeWidth { get; set; }

    public int? ResizeHeight { get; set; }
}