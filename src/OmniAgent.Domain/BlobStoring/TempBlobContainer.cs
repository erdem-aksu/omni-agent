using Volo.Abp.BlobStoring;

namespace OmniAgent.BlobStoring;

[BlobContainerName(Name)]
public class TempBlobContainer
{
    public const string Name = "temp";
}