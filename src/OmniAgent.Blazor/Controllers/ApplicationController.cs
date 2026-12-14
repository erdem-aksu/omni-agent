using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RequestLocalization;
using Microsoft.Extensions.Options;
using Volo.Abp.AspNetCore.Controllers;
using Volo.Abp.AspNetCore.Mvc.AntiForgery;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations.ObjectExtending;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Features;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using TimeZone = Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations.TimeZone;

namespace OmniAgent.Blazor.Controllers;

[Route("api/application")]
[RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
[ReplaceControllers(typeof(AbpApplicationConfigurationController))]
public class ApplicationController : AbpApplicationConfigurationController
{
    public ApplicationController(
        IAbpApplicationConfigurationAppService applicationConfigurationAppService,
        IAbpAntiForgeryManager antiForgeryManager) : base(applicationConfigurationAppService, antiForgeryManager)
    {
    }

    [HttpGet("configuration")]
    public override async Task<ApplicationConfigurationDto> GetAsync(ApplicationConfigurationRequestOptions options)
    {
        AntiForgeryManager.SetCookie();

        var configuration = await base.GetAsync(options);

        configuration.Localization = null!;
        configuration.Features = null!;
        configuration.GlobalFeatures = null!;
        configuration.MultiTenancy = null!;
        configuration.CurrentTenant = null!;
        configuration.ObjectExtensions = null!;
        configuration.ExtraProperties = null!;

        return configuration;
    }
}

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(AbpApplicationConfigurationAppService), typeof(IAbpApplicationConfigurationAppService), typeof(ApplicationConfigurationAppService))]
public class ApplicationConfigurationAppService : AbpApplicationConfigurationAppService
{
    private readonly ISettingProvider _settingProvider;
    private readonly ITimezoneProvider _timezoneProvider;

    public ApplicationConfigurationAppService(
        IOptions<AbpLocalizationOptions> localizationOptions,
        IOptions<AbpRequestLocalizationOptions> requestLocalizationOptions,
        IOptions<AbpMultiTenancyOptions> multiTenancyOptions,
        IServiceProvider serviceProvider,
        IAbpAuthorizationPolicyProvider abpAuthorizationPolicyProvider,
        IPermissionDefinitionManager permissionDefinitionManager,
        DefaultAuthorizationPolicyProvider defaultAuthorizationPolicyProvider,
        IPermissionChecker permissionChecker,
        IAuthorizationService authorizationService,
        ICurrentUser currentUser,
        ISettingProvider settingProvider,
        ISettingDefinitionManager settingDefinitionManager,
        IFeatureDefinitionManager featureDefinitionManager,
        ILanguageProvider languageProvider,
        ITimezoneProvider timezoneProvider,
        IOptions<AbpClockOptions> abpClockOptions,
        ICachedObjectExtensionsDtoService cachedObjectExtensionsDtoService,
        IOptions<AbpApplicationConfigurationOptions> options)
        : base(
            localizationOptions,
            requestLocalizationOptions,
            multiTenancyOptions,
            serviceProvider,
            abpAuthorizationPolicyProvider,
            permissionDefinitionManager,
            defaultAuthorizationPolicyProvider,
            permissionChecker,
            authorizationService,
            currentUser,
            settingProvider,
            settingDefinitionManager,
            featureDefinitionManager,
            languageProvider,
            timezoneProvider,
            abpClockOptions,
            cachedObjectExtensionsDtoService,
            options
        )
    {
        _settingProvider = settingProvider;
        _timezoneProvider = timezoneProvider;
    }

    protected override async Task<TimingDto> GetTimingConfigAsync()
    {
        var timeZoneId = await _settingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);

        if (timeZoneId.IsNullOrWhiteSpace())
        {
            return new TimingDto();
        }

        return new TimingDto
        {
            TimeZone = new TimeZone
            {
                Windows = new WindowsTimeZone
                {
                    TimeZoneId = _timezoneProvider.IanaToWindows(timeZoneId)
                },
                Iana = new IanaTimeZone
                {
                    TimeZoneName = timeZoneId
                }
            }
        };
    }
}