using System.Collections.Generic;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public static class AgentPluginToolApproval
{
    public const string ConfigurationKey = "ToolApprovals";

    public const string DefaultMetadataKey = "RequiresApprovalByDefault";

    public const string CommandLineArgumentsMetadataKey = "CommandLineArguments";

    public static AgentPluginFieldDefinition CreateFieldDefinition() =>
        new()
        {
            Name = ConfigurationKey,
            DisplayName = new FixedLocalizableString(ConfigurationKey),
            ValueType = typeof(Dictionary<string, bool>),
            IsInternal = true
        };

    public static bool IsRequired(
        AgentPluginConfigurationDictionary configuration,
        string toolName,
        bool requiredByDefault) =>
        configuration.GetValueOrDefaultAs<Dictionary<string, bool>>(ConfigurationKey)?.TryGetValue(toolName, out var required) == true
            ? required
            : requiredByDefault;
}