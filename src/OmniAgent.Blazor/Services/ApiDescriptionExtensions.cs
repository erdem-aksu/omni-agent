using System.Linq;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Controllers;
using Volo.Abp;
using Volo.Abp.Reflection;

namespace OmniAgent.Blazor.Services;

public static class ApiDescriptionExtensions
{
    public const string DefaultRemoteServiceName = "Default";

    public static bool IsRemoteService(this ApiDescription apiDescriptor, params string[] remoteServiceNames)
    {
        if (apiDescriptor.ActionDescriptor is not ControllerActionDescriptor controllerActionDescriptor)
        {
            return false;
        }

        var remoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<RemoteServiceAttribute>(controllerActionDescriptor.MethodInfo);
        if (remoteServiceAttr != null)
        {
            return remoteServiceAttr.IsEnabled && remoteServiceAttr.AllowedNames.Intersect(remoteServiceNames).Any();
        }

        var classRemoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<RemoteServiceAttribute>(controllerActionDescriptor.ControllerTypeInfo);
        if (classRemoteServiceAttr != null)
        {
            return classRemoteServiceAttr.IsEnabled && classRemoteServiceAttr.AllowedNames.Intersect(remoteServiceNames).Any();
        }

        var abpRemoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<Volo.Abp.RemoteServiceAttribute>(controllerActionDescriptor.MethodInfo);
        if (abpRemoteServiceAttr != null)
        {
            return abpRemoteServiceAttr.IsEnabled && remoteServiceNames.Contains(abpRemoteServiceAttr.Name);
        }

        var abpClassRemoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<Volo.Abp.RemoteServiceAttribute>(controllerActionDescriptor.ControllerTypeInfo);
        if (abpClassRemoteServiceAttr != null)
        {
            return abpClassRemoteServiceAttr.IsEnabled && remoteServiceNames.Contains(abpClassRemoteServiceAttr.Name);
        }

        return remoteServiceNames.Contains(DefaultRemoteServiceName) && typeof(IRemoteService).IsAssignableFrom(controllerActionDescriptor.ControllerTypeInfo);
    }

    public static bool IsRemoteService(this ActionModel actionModel, params string[] remoteServiceNames)
    {
        var remoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<RemoteServiceAttribute>(actionModel.ActionMethod);
        if (remoteServiceAttr != null)
        {
            return remoteServiceAttr.IsEnabled && remoteServiceAttr.AllowedNames.Intersect(remoteServiceNames).Any();
        }

        var classRemoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<RemoteServiceAttribute>(actionModel.Controller.ControllerType);
        if (classRemoteServiceAttr != null)
        {
            return classRemoteServiceAttr.IsEnabled && classRemoteServiceAttr.AllowedNames.Intersect(remoteServiceNames).Any();
        }

        var abpRemoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<Volo.Abp.RemoteServiceAttribute>(actionModel.ActionMethod);
        if (abpRemoteServiceAttr != null)
        {
            return abpRemoteServiceAttr.IsEnabled && remoteServiceNames.Contains(abpRemoteServiceAttr.Name);
        }

        var abpClassRemoteServiceAttr = ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<Volo.Abp.RemoteServiceAttribute>(actionModel.Controller.ControllerType);
        if (abpClassRemoteServiceAttr != null)
        {
            return abpClassRemoteServiceAttr.IsEnabled && remoteServiceNames.Contains(abpClassRemoteServiceAttr.Name);
        }

        return remoteServiceNames.Contains(DefaultRemoteServiceName) && typeof(IRemoteService).IsAssignableFrom(actionModel.Controller.ControllerType);
    }
}