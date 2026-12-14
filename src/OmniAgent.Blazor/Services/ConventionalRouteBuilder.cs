using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.Options;
using Volo.Abp.AspNetCore.Mvc.Conventions;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

[Dependency(ReplaceServices = true)]
public class ConventionalRouteBuilder : Volo.Abp.AspNetCore.Mvc.Conventions.ConventionalRouteBuilder
{
    public ConventionalRouteBuilder(IOptions<AbpConventionalControllerOptions> options) : base(options)
    {
    }

    public override string Build(string rootPath, string controllerName, ActionModel action, string httpMethod, ConventionalControllerSetting? configuration)
    {
        if (action.IsRemoteService(OmniAgentRemoteServiceConsts.RemotePublicServiceName)
            && action.ActionName.Contains("ForPublic"))
        {
            action.ActionName = action.ActionName.Replace("ForPublic", "");
        }

        var url = base.Build(rootPath, controllerName, action, httpMethod, configuration);

        if (string.IsNullOrEmpty(rootPath))
        {
            url = url.Replace("//", "/");
        }

        return url;
    }
}