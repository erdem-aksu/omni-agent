using System.Threading.Tasks;
using OmniAgent.Permissions;
using Hangfire.Dashboard;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Users;

namespace OmniAgent.Blazor.Filters;

public class HangfireAuthorizationFilter : IDashboardAsyncAuthorizationFilter
{
    public async Task<bool> AuthorizeAsync(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        var currentUser = httpContext.RequestServices.GetRequiredService<ICurrentUser>();

        if (!currentUser.IsAuthenticated)
        {
            return false;
        }

        var permissionManager = httpContext.RequestServices.GetRequiredService<IPermissionChecker>();

        return await permissionManager.IsGrantedAsync(OmniAgentPermissions.BackgroundJobs);
    }
}