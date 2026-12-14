using MessagePack;
using MessagePack.Resolvers;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Cache.MessagePack;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IDistributedCacheSerializer))]
public class EFMessagePackSerializer : IDistributedCacheSerializer, ISingletonDependency
{
    private static readonly IFormatterResolver CustomResolvers = CompositeResolver.Create(
        [
            DBNullFormatter.Instance
        ],
        [
            NativeDateTimeResolver.Instance,
            ContractlessStandardResolver.Instance,
            StandardResolverAllowPrivate.Instance,
            TypelessContractlessStandardResolver.Instance,
            DynamicGenericResolver.Instance
        ]
    );

    public byte[] Serialize<T>(T? obj)
    {
        return MessagePackSerializer.Serialize(obj, MessagePackSerializerOptions.Standard.WithResolver(CustomResolvers));
    }

    public T Deserialize<T>(byte[]? data)
    {
        if (data == null)
        {
            return default!;
        }

        return MessagePackSerializer.Deserialize<T>(data, MessagePackSerializerOptions.Standard.WithResolver(CustomResolvers));
    }
}