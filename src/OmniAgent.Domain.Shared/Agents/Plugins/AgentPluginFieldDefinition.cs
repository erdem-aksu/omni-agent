using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginFieldDefinition
{
    public string Name { get; init; } = null!;

    public ILocalizableString DisplayName { get; init; } = null!;

    public ILocalizableString? Description { get; init; }

    public Type ValueType { get; init; } = typeof(string);

    public DataType? DataType { get; init; }

    public bool IsRequired { get; init; }

    public bool IsEncrypted { get; init; }

    public bool IsHiddenToClients { get; init; }

    public bool IsInternal { get; init; }

    public object? DefaultValue { get; init; }

    public List<NameValue>? SelectItems { get; init; }

    private Action<AgentPluginConfigurationValidator, IStringLocalizerFactory>? _validation;

    private Action<AgentPluginConfigurationValidator, IStringLocalizerFactory> Validation
    {
        get
        {
            if (_validation == null)
            {
                _validation = typeof(AgentPluginFieldDefinition)
                    .GetMethod(nameof(ApplyDefaultValidation), BindingFlags.NonPublic | BindingFlags.Instance)!
                    .MakeGenericMethod(ValueType)
                    .CreateDelegate<Action<AgentPluginConfigurationValidator, IStringLocalizerFactory>>(this);
            }

            return _validation!;
        }
    }

    private void ApplyDefaultValidation<TValue>(AgentPluginConfigurationValidator validator, IStringLocalizerFactory localizerFactory)
    {
        GetDefaultValidation<TValue>(validator, localizerFactory);
    }

    private IRuleBuilderOptions<AgentPluginConfigurationDictionary, TValue?> GetDefaultValidation<TValue>(AgentPluginConfigurationValidator v, IStringLocalizerFactory l)
    {
        return v.RuleFor(f => f.GetValueOrDefaultAs<TValue>(Name, default))
            .Configure(
                p =>
                {
                    p.PropertyName = Name;
                    p.SetDisplayName(v.PluginDefinition.DisplayName.Localize(l) + " - " + DisplayName.Localize(l));
                }
            )
            .If(
                IsRequired && v.IsEnabled && (!IsEncrypted || v.IsNew),
                o => o.NotEmpty()
            )
            .Must(
                o =>
                {
                    if (o == null)
                    {
                        return true;
                    }

                    try
                    {
                        AgentPluginConfigurationDictionary.ChangeType(o, ValueType);
                    }
                    catch
                    {
                        return false;
                    }

                    return true;
                }
            );
    }

    public AgentPluginFieldDefinition SetValidation<TValue>(Action<AgentPluginConfigurationValidator, IRuleBuilderInitial<AgentPluginConfigurationDictionary, TValue?>, IStringLocalizerFactory>? validation)
    {
        _validation = (v, l) =>
        {
            GetDefaultValidation<TValue>(v, l)
                .If(
                    validation != null,
                    r => r.DependentRules(
                        () =>
                        {
                            var customRule = v.RuleFor(f => f.GetValueOrDefaultAs<TValue>(Name, default))
                                .Configure(
                                    p =>
                                    {
                                        p.PropertyName = Name;
                                        p.SetDisplayName(v.PluginDefinition.DisplayName.Localize(l) + " - " + DisplayName.Localize(l));
                                    }
                                );

                            validation!.Invoke(v, customRule, l);
                        }
                    )
                );
        };

        return this;
    }

    public Action<AgentPluginConfigurationValidator, IStringLocalizerFactory> GetValidation() => Validation;
}