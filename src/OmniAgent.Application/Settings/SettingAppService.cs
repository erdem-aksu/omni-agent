using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Cache;
using OmniAgent.Permissions;
using Volo.Abp.EventBus.Local;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Volo.Abp.Validation;

namespace OmniAgent.Settings;

[RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteServiceName)]
public class SettingAppService : OmniAgentAppService, ISettingAppService
{
    private ISettingDefinitionManager SettingDefinitionManager { get; }
    private ISettingManager SettingManager { get; }
    private ISettingValueProviderManager SettingValueProviderManager { get; }
    private ILocalEventBus LocalEventBus { get; }

    public SettingAppService(
        ISettingDefinitionManager settingDefinitionManager,
        ISettingManager settingManager,
        ISettingValueProviderManager settingValueProviderManager,
        ILocalEventBus localEventBus)
    {
        SettingDefinitionManager = settingDefinitionManager;
        SettingManager = settingManager;
        SettingValueProviderManager = settingValueProviderManager;
        LocalEventBus = localEventBus;
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task<SettingValueDictionary> GetAsync()
    {
        var settings = new SettingValueDictionary();

        var definitions = await SettingDefinitionManager.GetAllAsync();

        foreach (var definition in definitions)
        {
            if (CurrentTenant.IsAvailable && !definition.IsVisibleToClients)
            {
                continue;
            }

            var permission = definition.GetPermission();

            if (permission == null || !await AuthorizationService.IsGrantedAsync(permission))
            {
                continue;
            }

            var providers = Enumerable.Reverse(SettingValueProviderManager.Providers);

            if (definition.Providers.Count > 0)
            {
                providers = providers.Where(p => definition.Providers.Contains(p.Name));
            }

            string? value = null;

            if (!definition.IsEncrypted)
            {
                foreach (var provider in providers)
                {
                    if (provider is UserSettingValueProvider)
                    {
                        continue;
                    }

                    value = await provider.GetOrNullAsync(definition);

                    if (value != null)
                    {
                        break;
                    }
                }
            }

            settings.SetValue(definition.Name, value, definition.GetValueType(typeof(string)));
        }

        return settings;
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task UpdateAsync(SettingValueDictionary input)
    {
        var allDefinitions = await SettingDefinitionManager.GetAllAsync();
        var definitions = new List<SettingDefinition>();

        foreach (var definition in allDefinitions)
        {
            if (CurrentTenant.IsAvailable && !definition.IsVisibleToClients)
            {
                continue;
            }

            var permission = definition.GetPermission();

            if (permission == null || !await AuthorizationService.IsGrantedAsync(permission))
            {
                continue;
            }

            definitions.Add(definition);
        }

        input.NormalizeValuesType(definitions);

        var validator = new SettingValueDictionaryValidator(definitions);
        var validationResult = await validator.ValidateAsync(input);

        if (!validationResult.IsValid)
        {
            throw new AbpValidationException(
                [
                    .. validationResult.Errors.Select(
                        error => new ValidationResult(error.ErrorMessage, [error.PropertyName])
                    )
                ]
            );
        }

        foreach (var definition in definitions)
        {
            var value = input.GetValueOrDefaultAs<string>(definition.Name);

            if (definition.IsEncrypted && string.IsNullOrEmpty(value))
            {
                continue;
            }

            var providers = Enumerable.Reverse(SettingValueProviderManager.Providers);

            if (definition.Providers.Count > 0)
            {
                providers = providers.Where(p => definition.Providers.Contains(p.Name));
            }

            foreach (var provider in providers)
            {
                switch (provider)
                {
                    case ConfigurationSettingValueProvider:
                    case DefaultValueSettingValueProvider:
                        break;
                    case GlobalSettingValueProvider:
                        await SettingManager.SetGlobalAsync(definition.Name, value);
                        break;
                    case TenantSettingValueProvider:
                        await SettingManager.SetForCurrentTenantAsync(definition.Name, value, true);
                        break;
                }
            }
        }
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task ClearEntityCacheAsync()
    {
        await LocalEventBus.PublishAsync(new EFCacheClearEventData(), false);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<SettingValueDictionary> GetForUserAsync()
    {
        var settings = new SettingValueDictionary();

        var definitions = await SettingDefinitionManager.GetAllAsync();

        foreach (var definition in definitions)
        {
            if (!definition.IsVisibleToClients || !definition.Providers.Contains(UserSettingValueProvider.ProviderName))
            {
                continue;
            }

            var value = !definition.IsEncrypted
                ? await SettingProvider.GetOrNullAsync(definition.Name)
                : null;

            settings.SetValue(definition.Name, value, definition.GetValueType(typeof(string)));
        }

        return settings;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task UpdateForUserAsync(SettingValueDictionary input)
    {
        var allDefinitions = await SettingDefinitionManager.GetAllAsync();
        var definitions = new List<SettingDefinition>();

        foreach (var definition in allDefinitions)
        {
            if (!definition.IsVisibleToClients || !definition.Providers.Contains(UserSettingValueProvider.ProviderName))
            {
                continue;
            }

            definitions.Add(definition);
        }

        input.NormalizeValuesType(definitions);

        var validator = new SettingValueDictionaryValidator(definitions);
        var validationResult = await validator.ValidateAsync(input);

        if (!validationResult.IsValid)
        {
            throw new AbpValidationException(
                [
                    .. validationResult.Errors.Select(
                        error => new ValidationResult(error.ErrorMessage, [error.PropertyName])
                    )
                ]
            );
        }

        foreach (var definition in definitions)
        {
            var value = input.GetValueOrDefaultAs<string>(definition.Name);

            if (definition.IsEncrypted && string.IsNullOrEmpty(value))
            {
                continue;
            }

            await SettingManager.SetForCurrentUserAsync(definition.Name, value, true);
        }
    }
}