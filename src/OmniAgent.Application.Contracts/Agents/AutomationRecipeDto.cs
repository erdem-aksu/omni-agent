using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationRecipeDto
{
    public const string RecipeFormat = "OmniAgent.Recipe";

    public const int SupportedVersion = 1;

    public string Format { get; set; } = RecipeFormat;

    public int Version { get; set; } = SupportedVersion;

    public DateTime ExportedAt { get; set; }

    public AgentRecipeDto Agent { get; set; } = new();
}

public class AgentRecipeDto
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string Version { get; set; } = "latest";

    public AgentResourceLimitsDto ResourceLimits { get; set; } = new();

    public AgentModelConfigDto ModelConfig { get; set; } = new();


    public List<AgentMcpServerDto> McpServers { get; set; } = [];

    public List<AgentPluginDto> Plugins { get; set; } = [];

    public List<AutomationDto> Automations { get; set; } = [];

    public List<AgentSkillRecipeDto> Skills { get; set; } = [];
}

public class AgentSkillRecipeDto
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string Instructions { get; set; } = null!;

    public string? ExtraFrontmatter { get; set; }

    public List<AgentSkillFileDto> Files { get; set; } = [];
}
