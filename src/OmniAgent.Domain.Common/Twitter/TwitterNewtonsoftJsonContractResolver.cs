using System.Reflection;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter;

public class TwitterNewtonsoftJsonContractResolver : DefaultContractResolver
{
    public TwitterNewtonsoftJsonContractResolver()
    {
        NamingStrategy = new SnakeCaseNamingStrategy();
    }

    protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
    {
        var property = base.CreateProperty(member, memberSerialization);

        if (property.PropertyType?.BaseType?.IsGenericType == true && property.PropertyType.BaseType.GetGenericTypeDefinition() == typeof(TwitterParemeter<>))
        {
            var dataContractAttribute = property.PropertyType.GetCustomAttribute<DataContractAttribute>();

            if (dataContractAttribute != null && property.PropertyType.GetCustomAttribute<JsonPropertyAttribute>() == null)
            {
                property.PropertyName = dataContractAttribute.Name;
            }
        }

        return property;
    }
}