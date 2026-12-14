using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public interface ILibraryAutomationData
{
    string Name { get; set; }

    string? Description { get; set; }

    string? LongDescription { get; set; }

    string? ThumbnailPath { get; set; }

    string? AgentBio { get; set; }

    Guid? CategoryId { get; set; }

    List<LibraryAutomationMcpServer> McpServers { get; set; }

    List<LibraryAutomationEntry> Automations { get; set; }

    List<LibraryAutomationPlugin> Plugins { get; set; }

    LibraryAutomationModelConfig ModelConfig { get; set; }
}