using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using OmniAgent.Extensions;
using OmniAgent.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Http.Client.ClientProxying;
using Volo.Abp.Http.Modeling;
using Volo.Abp.Http.ProxyScripting.Generators;
using Volo.Abp.Timing;

namespace OmniAgent.Blazor.Services;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(Volo.Abp.Http.Client.ClientProxying.ClientProxyUrlBuilder), typeof(ClientProxyUrlBuilder))]
public class ClientProxyUrlBuilder : Volo.Abp.Http.Client.ClientProxying.ClientProxyUrlBuilder
{
    protected static ConcurrentDictionary<Type, MethodInfo> GetFieldValueMethodCache { get; }

    static ClientProxyUrlBuilder()
    {
        GetFieldValueMethodCache = new ConcurrentDictionary<Type, MethodInfo>();
    }

    public ClientProxyUrlBuilder(
        IServiceScopeFactory serviceScopeFactory,
        IOptions<AbpHttpClientProxyingOptions> httpClientProxyingOptions,
        IClock clock)
        : base(serviceScopeFactory, httpClientProxyingOptions, clock)
    {
    }

    protected override Task AddQueryStringParametersAsync(StringBuilder urlBuilder, ActionApiDescriptionModel action, IReadOnlyDictionary<string, object?> methodArguments, ApiVersionInfo apiVersion)
    {
        var queryStringParameters = action.Parameters
            .Where(p => p.BindingSourceId.IsIn(ParameterBindingSources.ModelBinding, ParameterBindingSources.Query))
            .ToDictionary(
                p => p.Name,
                p =>
                {
                    var value = methodArguments.GetOrDefault(p.NameOnMethod);
                    if (value == null)
                    {
                        return null;
                    }

                    if (p.Name == p.NameOnMethod)
                    {
                        return value;
                    }

                    var modelType = value.GetType();

                    var methodInfo = GetFieldValueMethodCache.GetOrAdd(
                        modelType,
                        type =>
                        {
                            return typeof(ExpressionHelper<>)
                                .MakeGenericType(type)
                                .GetMethods()
                                .First(m => m is { Name: nameof(ExpressionHelper<object>.GetFieldValue), IsGenericMethod: false });
                        }
                    );

                    return methodInfo.Invoke(null, [value, p.Name]);
                }
            )
            .ToKeyValueString();

        if (apiVersion.ShouldSendInQueryString())
        {
            queryStringParameters.Add("api-version", apiVersion.Version);
        }

        var queryString = QueryString.Create(queryStringParameters);

        if (queryString.HasValue)
        {
            urlBuilder.Append(queryString);
        }

        return Task.CompletedTask;
    }
}