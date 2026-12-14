using System;
using System.Net.Http;
using System.Threading.Tasks;
using Minio;
using Minio.DataModel.Args;
using Minio.DataModel.ILM;
using Minio.DataModel.Tags;
using Minio.Exceptions;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.BlobStoring;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(MinioBlobProvider), typeof(Volo.Abp.BlobStoring.Minio.MinioBlobProvider), typeof(IBlobProvider))]
public class MinioBlobProvider : Volo.Abp.BlobStoring.Minio.MinioBlobProvider
{
    private IBlobContainerConfigurationProvider BlobConfigurationProvider { get; }

    public MinioBlobProvider(
        IHttpClientFactory httpClientFactory,
        IMinioBlobNameCalculator minioBlobNameCalculator,
        IBlobNormalizeNamingService blobNormalizeNamingService,
        IBlobContainerConfigurationProvider blobConfigurationProvider) : base(httpClientFactory, minioBlobNameCalculator, blobNormalizeNamingService)
    {
        BlobConfigurationProvider = blobConfigurationProvider;
    }

    public override async Task SaveAsync(BlobProviderSaveArgs args)
    {
        var blobName = MinioBlobNameCalculator.Calculate(args);
        var configuration = args.Configuration.GetMinioConfiguration();
        var client = GetMinioClient(args);
        var containerName = GetContainerName(args);

        if (!args.OverrideExisting && await BlobExistsAsync(client, containerName, blobName))
        {
            throw new BlobAlreadyExistsException($"Saving BLOB '{args.BlobName}' does already exists in the container '{containerName}'! Set {nameof(args.OverrideExisting)} if it should be overwritten.");
        }

        if (configuration.CreateBucketIfNotExists)
        {
            await CreateBucketIfNotExists(client, containerName);
        }

        var contentTypeProvider = args.Configuration.GetContentTypeProvider();
        var contentType = contentTypeProvider?.Invoke(blobName) ?? "application/octet-stream";

        await client.PutObjectAsync(
            new PutObjectArgs()
                .WithBucket(containerName)
                .WithObject(blobName)
                .WithContentType(contentType)
                .WithStreamData(args.BlobStream)
                .WithObjectSize(args.BlobStream.Length)
        );
    }

    protected override async Task CreateBucketIfNotExists(IMinioClient client, string containerName)
    {
        if (await client.BucketExistsAsync(new BucketExistsArgs().WithBucket(containerName)))
        {
            return;
        }

        await client.MakeBucketAsync(new MakeBucketArgs().WithBucket(containerName));

        var configuration = BlobConfigurationProvider.Get(containerName);

        if (!configuration.GetLifecycleEnabled())
        {
            return;
        }

        var lifecycleRule = new LifecycleRule
        {
            ID = "temp-file-expiry",
            Status = LifecycleRule.LifecycleRuleStatusEnabled,
            Filter = new RuleFilter { Prefix = configuration.GetLifecyclePrefix() },
            Expiration = new Expiration { Days = Math.Max(configuration.GetLifecycleExpiryDays(), 1) }
        };

        await client.SetBucketLifecycleAsync(
            new SetBucketLifecycleArgs()
                .WithBucket(containerName)
                .WithLifecycleConfiguration(new LifecycleConfiguration([lifecycleRule]))
        );
    }

    public async Task<bool> SetTagsAsync(BlobProviderTagArgs args)
    {
        var blobName = MinioBlobNameCalculator.Calculate(args);
        var client = GetMinioClient(args);
        var containerName = GetContainerName(args);

        if (!await BlobExistsAsync(client, containerName, blobName))
        {
            return false;
        }

        await client.SetObjectTagsAsync(
            new SetObjectTagsArgs()
                .WithBucket(containerName)
                .WithObject(blobName)
                .WithTagging(Tagging.GetObjectTags(args.Tags))
        );

        return true;
    }

    protected override async Task<bool> BlobExistsAsync(
        IMinioClient client,
        string containerName,
        string blobName)
    {
        if (!await client.BucketExistsAsync(new BucketExistsArgs().WithBucket(containerName)))
        {
            return false;
        }

        try
        {
            var objectStat = await client.StatObjectAsync(new StatObjectArgs().WithBucket(containerName).WithObject(blobName));

            // related with cloudflare minio head request cache issue
            if (objectStat == null || objectStat.LastModified == DateTime.MinValue)
            {
                return false;
            }
        }
        catch (Exception ex)
        {
            if (ex is ObjectNotFoundException)
            {
                return false;
            }

            // related with cloudflare minio head request cache issue
            if (ex is AccessDeniedException)
            {
                return false;
            }

            throw;
        }

        return true;
    }
}