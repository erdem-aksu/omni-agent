using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class LibraryAutomationPendingChange : ILibraryAutomationData
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? LongDescription { get; set; }

    public string? ThumbnailPath { get; set; }

    public string? AgentBio { get; set; }

    public Guid? CategoryId { get; set; }

    public List<LibraryAutomationMcpServer> McpServers { get; set; } = [];

    public List<LibraryAutomationEntry> Automations { get; set; } = [];

    public List<LibraryAutomationPlugin> Plugins { get; set; } = [];

    public LibraryAutomationModelConfig ModelConfig
    {
        get => field ?? new LibraryAutomationModelConfig();
        set;
    } = new();
}