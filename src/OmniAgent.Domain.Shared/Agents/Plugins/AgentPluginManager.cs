using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginManager : ISingletonDependency
{
    private readonly Lazy<Dictionary<string, AgentPluginDefinition>> _pluginDefinitions;
    private readonly IServiceProvider _serviceProvider;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly AgentPluginOptions _options;

    public AgentPluginManager(
        IOptions<AgentPluginOptions> options,
        IServiceProvider serviceProvider,
        IStringEncryptionService stringEncryptionService)
    {
        _serviceProvider = serviceProvider;
        _stringEncryptionService = stringEncryptionService;
        _options = options.Value;

        _pluginDefinitions = new Lazy<Dictionary<string, AgentPluginDefinition>>(LoadPluginDefinitions, true);
    }

    private Dictionary<string, AgentPluginDefinition> LoadPluginDefinitions()
    {
        var context = new AgentPluginDefinitionContext();

        using (var scope = _serviceProvider.CreateScope())
        {
            var providers = _options
                .DefinitionProviders
                .Select(p => scope.ServiceProvider.GetRequiredService(p) as IAgentPluginDefinitionProvider)
                .ToList();

            foreach (var provider in providers)
            {
                provider?.Define(context);
            }
        }

        return context.GetDefinitions();
    }

    public AgentPluginDefinition? GetPluginDefinition(string name)
    {
        return _pluginDefinitions.Value.GetValueOrDefault(name);
    }

    public List<AgentPluginDefinition> GetAllPluginDefinitions()
    {
        return [.. _pluginDefinitions.Value.Values];
    }

    public bool IsPluginEventName(string eventName) =>
        _pluginDefinitions.Value.Values.Any(
            x => x.EventDefinitions.Any(e => string.Equals(e.Name, eventName, StringComparison.OrdinalIgnoreCase))
        );

    public (AgentPluginDefinition Plugin, AgentPluginEventDefinition Event)? FindEvent(string eventName)
    {
        foreach (var plugin in _pluginDefinitions.Value.Values)
        {
            if (plugin.EventDefinitions.Find(x => string.Equals(x.Name, eventName, StringComparison.OrdinalIgnoreCase))
                is { } definition)
            {
                return (plugin, definition);
            }
        }

        return null;
    }

    public bool IsExternalChannelEvent(string? eventName) =>
        _pluginDefinitions.Value.Values.Any(
            x => x.EventDefinitions.Any(
                e => e.IsExternalChannel && string.Equals(e.Name, eventName, StringComparison.OrdinalIgnoreCase)
            )
        );

    public AgentPluginConfigurationDictionary MapConfiguration(
        AgentPluginConfigurationDictionary sourceConfiguration,
        AgentPluginConfigurationDictionary targetConfiguration,
        List<AgentPluginFieldDefinition> fieldDefinitions,
        bool? encrypt = null,
        bool includeHidden = false)
    {
        var mappedConfiguration = new AgentPluginConfigurationDictionary();

        foreach (var field in fieldDefinitions)
        {
            if (sourceConfiguration.TryGetValue(field.Name, out var value))
            {
                if (field.IsEncrypted && !encrypt.HasValue)
                {
                    continue;
                }

                if (field.IsHiddenToClients && !includeHidden)
                {
                    continue;
                }

                if (value is null && field is { IsEncrypted: false, IsHiddenToClients: false })
                {
                    continue;
                }

                if (field.IsEncrypted)
                {
                    var stringValue = value as string ?? AgentPluginConfigurationDictionary.ChangeTypeAs<string>(value);

                    if (encrypt.HasValue && !string.IsNullOrEmpty(stringValue))
                    {
                        if (encrypt.Value)
                        {
                            mappedConfiguration[field.Name] = _stringEncryptionService.Encrypt(stringValue);
                        }
                        else
                        {
                            mappedConfiguration.SetValue(field.Name, _stringEncryptionService.Decrypt(stringValue), field.ValueType);
                        }

                        continue;
                    }
                }
                else if (value != null)
                {
                    mappedConfiguration.SetValue(field.Name, value, field.ValueType);

                    continue;
                }
            }

            if (targetConfiguration.TryGetValue(field.Name, out var targetValue))
            {
                if (targetValue == null || (field.IsHiddenToClients && !includeHidden) || (field.IsEncrypted && !encrypt.HasValue))
                {
                    continue;
                }

                mappedConfiguration.SetValue(field.Name, targetValue, field.ValueType);
            }
        }

        return mappedConfiguration;
    }

    public AgentPluginConfigurationDictionary EncryptConfiguration(
        AgentPluginConfigurationDictionary configuration,
        List<AgentPluginFieldDefinition> fieldDefinitions)
    {
        var encryptedConfiguration = new AgentPluginConfigurationDictionary();

        foreach (var field in fieldDefinitions)
        {
            if (configuration.TryGetValue(field.Name, out var value) && value != null)
            {
                if (field.IsEncrypted)
                {
                    var stringValue = value as string ?? AgentPluginConfigurationDictionary.ChangeTypeAs<string>(value);

                    if (!string.IsNullOrEmpty(stringValue))
                    {
                        encryptedConfiguration[field.Name] = _stringEncryptionService.Encrypt(stringValue);
                    }

                    continue;
                }

                encryptedConfiguration.SetValue(field.Name, value, field.ValueType);
            }
        }

        return encryptedConfiguration;
    }

    public AgentPluginConfigurationDictionary DecryptConfiguration(
        AgentPluginConfigurationDictionary configuration,
        List<AgentPluginFieldDefinition> fieldDefinitions)
    {
        var decryptedConfiguration = new AgentPluginConfigurationDictionary();

        foreach (var field in fieldDefinitions)
        {
            if (!configuration.TryGetValue(field.Name, out var value) || value == null)
            {
                continue;
            }

            if (field.IsEncrypted)
            {
                var stringValue = value as string ?? AgentPluginConfigurationDictionary.ChangeTypeAs<string>(value);

                if (!string.IsNullOrEmpty(stringValue))
                {
                    try
                    {
                        decryptedConfiguration.SetValue(field.Name, _stringEncryptionService.Decrypt(stringValue), field.ValueType);
                    }
                    catch
                    {
                        // ignored
                    }
                }

                continue;
            }

            decryptedConfiguration.SetValue(field.Name, value, field.ValueType);
        }

        return decryptedConfiguration;
    }
}