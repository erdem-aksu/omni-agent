using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Approvals;
using OmniAgent.Cache;
using OmniAgent.Permissions;
using Volo.Abp.Domain.Entities;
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
    private ApprovalChannelManager ApprovalChannelManager { get; }

    public SettingAppService(
        ISettingDefinitionManager settingDefinitionManager,
        ISettingManager settingManager,
        ISettingValueProviderManager settingValueProviderManager,
        ILocalEventBus localEventBus,
        ApprovalChannelManager approvalChannelManager)
    {
        SettingDefinitionManager = settingDefinitionManager;
        SettingManager = settingManager;
        SettingValueProviderManager = settingValueProviderManager;
        LocalEventBus = localEventBus;
        ApprovalChannelManager = approvalChannelManager;
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task<SettingValueDictionary> GetAsync()
    {
        var settings = new SettingValueDictionary();

        foreach (var definition in await GetDefinitionsAsync())
        {
            string? value = null;

            if (definition.IsEncrypted)
            {
                value = await GetSecretMarkerAsync(definition, GetProviderName(definition));
            }
            else
            {
                var providers = Enumerable.Reverse(SettingValueProviderManager.Providers);

                if (definition.Providers.Count > 0)
                {
                    providers = providers.Where(p => definition.Providers.Contains(p.Name));
                }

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
        var definitions = await GetDefinitionsAsync();

        await ValidateAsync(input, definitions);
        await ApprovalChannelManager.CheckSettingsAsync(
            input,
            CurrentTenant.IsAvailable ? TenantSettingValueProvider.ProviderName : GlobalSettingValueProvider.ProviderName
        );

        foreach (var definition in definitions)
        {
            var value = input.GetValueOrDefaultAs<string>(definition.Name);

            if (definition.IsEncrypted && string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (GetProviderName(definition) == TenantSettingValueProvider.ProviderName)
            {
                await SettingManager.SetForCurrentTenantAsync(definition.Name, value, true);
            }
            else
            {
                await SettingManager.SetGlobalAsync(definition.Name, value);
            }
        }
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task ClearAsync(string name)
    {
        var definition = FindDefinition(await GetDefinitionsAsync(), name);

        await SettingManager.SetAsync(definition.Name, null, GetProviderName(definition), null);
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

        foreach (var definition in await GetUserDefinitionsAsync())
        {
            var value = !definition.IsEncrypted
                ? await SettingProvider.GetOrNullAsync(definition.Name)
                : await GetSecretMarkerAsync(definition, UserSettingValueProvider.ProviderName);

            settings.SetValue(definition.Name, value, definition.GetValueType(typeof(string)));
        }

        return settings;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task UpdateForUserAsync(SettingValueDictionary input)
    {
        var definitions = await GetUserDefinitionsAsync();

        await ValidateAsync(input, definitions);
        await ApprovalChannelManager.CheckSettingsAsync(input, UserSettingValueProvider.ProviderName);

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

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task ClearForUserAsync(string name)
    {
        var definition = FindDefinition(await GetUserDefinitionsAsync(), name);

        await SettingManager.SetForCurrentUserAsync(definition.Name, null);
    }

    private async Task<List<SettingDefinition>> GetDefinitionsAsync()
    {
        var definitions = new List<SettingDefinition>();

        foreach (var definition in await SettingDefinitionManager.GetAllAsync())
        {
            if (CurrentTenant.IsAvailable
                && !definition.IsVisibleToClients
                && !definition.Providers.Contains(TenantSettingValueProvider.ProviderName))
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

        return definitions;
    }

    private async Task<List<SettingDefinition>> GetUserDefinitionsAsync()
    {
        var definitions = new List<SettingDefinition>();

        foreach (var definition in await SettingDefinitionManager.GetAllAsync())
        {
            if (definition.Providers.Contains(UserSettingValueProvider.ProviderName)
                && (definition.IsVisibleToClients
                    || (definition.GetUserCondition() is { } condition && await SettingProvider.IsTrueAsync(condition))))
            {
                definitions.Add(definition);
            }
        }

        return definitions;
    }

    private string GetProviderName(SettingDefinition definition) =>
        definition.Providers.Contains(GlobalSettingValueProvider.ProviderName)
        && !(CurrentTenant.IsAvailable && definition.Providers.Contains(TenantSettingValueProvider.ProviderName))
            ? GlobalSettingValueProvider.ProviderName
            : TenantSettingValueProvider.ProviderName;

    private async Task<string?> GetSecretMarkerAsync(SettingDefinition definition, string providerName) =>
        await SettingManager.GetOrNullAsync(definition.Name, providerName, null, fallback: false) == null ? null : string.Empty;

    private static SettingDefinition FindDefinition(List<SettingDefinition> definitions, string name) =>
        definitions.Find(x => x.Name == name) ?? throw new EntityNotFoundException(typeof(SettingDefinition), name);

    private static async Task ValidateAsync(SettingValueDictionary input, List<SettingDefinition> definitions)
    {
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
    }
}