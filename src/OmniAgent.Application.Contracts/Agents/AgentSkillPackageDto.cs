using System.Collections.Generic;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

/// <summary>
/// A whole skill as it is shown before being saved.
/// </summary>
public class AgentSkillPackageDto
{
    public string? SourcePath { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    [DisableAuditing]
    public string Instructions { get; set; } = null!;

    [DisableAuditing]
    public string? ExtraFrontmatter { get; set; }

    public List<AgentSkillFileDto> Files { get; set; } = [];

    /// <summary>
    /// Why the package cannot be imported.
    /// </summary>
    public string? Error { get; set; }
}