using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Files;

public class FileSaveDto
{
    [Required]
    public byte[] Content { get; set; } = null!;

    [Required]
    public string Name { get; set; } = null!;

    public int? ResizeWidth { get; set; }

    public int? ResizeHeight { get; set; }
}