using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Blazor.Services;

[ExposeServices(typeof(CircuitHandler))]
public class TimeZoneCircuitHandler(UserTimeZoneState userTimeZone, ICurrentTimezoneProvider currentTimezoneProvider)
    : CircuitHandler, IScopedDependency
{
    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken) =>
        userTimeZone.EnsureLoadedAsync();

    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            using var _ = currentTimezoneProvider.Change(userTimeZone.TimeZoneId);
            await next(context);
        };
}