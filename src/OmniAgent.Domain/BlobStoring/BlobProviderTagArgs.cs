using System.Collections.Generic;
using System.Threading;
using Volo.Abp.BlobStoring;

namespace OmniAgent.BlobStoring;

public class BlobProviderTagArgs : BlobProviderArgs
{
    public IDictionary<string, string> Tags { get; set; }

    public BlobProviderTagArgs(
        string containerName,
        BlobContainerConfiguration configuration,
        string blobName,
        IDictionary<string, string> tags,
        CancellationToken cancellationToken = new())
        : base(containerName, configuration, blobName, cancellationToken)
    {
        Tags = tags;
    }
}