using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentSharingDto
{
    public Guid AgentId { get; set; }

    public List<AgentSharingRoleDto> Roles { get; set; } = [];

    /// <summary>
    /// Display names of the enabled plugins that keep members from using the agent.
    /// </summary>
    public List<string> BlockingPlugins { get; set; } = [];
}

public class AgentSharingRoleDto
{
    public Guid RoleId { get; set; }

    public string Name { get; set; } = null!;

    public bool IsShared { get; set; }
}

public class AgentSharingUpdateDto
{
    public Guid AgentId { get; set; }

    public List<Guid> RoleIds { get; set; } = [];
}