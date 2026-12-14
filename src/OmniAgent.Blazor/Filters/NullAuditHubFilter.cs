using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Volo.Abp.AspNetCore.SignalR.Auditing;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Filters;

[ExposeServices(typeof(AbpAuditHubFilter))]
public class NullAuditHubFilter : AbpAuditHubFilter, IScopedDependency
{
    public override ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        return next(invocationContext);
    }
}