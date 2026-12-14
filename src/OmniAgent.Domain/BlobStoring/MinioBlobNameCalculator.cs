using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.BlobStoring;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IMinioBlobNameCalculator))]
public class MinioBlobNameCalculator : IMinioBlobNameCalculator, ITransientDependency
{
    public string Calculate(BlobProviderArgs args)
    {
        return args.BlobName;
    }
}