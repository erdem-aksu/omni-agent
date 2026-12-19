using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using OmniAgent.Agents.Plugins;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class RemoteAgentMemoryStore : IAgentMemoryStore, ITransientDependency
{
    private readonly IAgentMemoryAppService _memoryAppService;
    private readonly IConfiguration _configuration;

    public RemoteAgentMemoryStore(IAgentMemoryAppService memoryAppService, IConfiguration configuration)
    {
        _memoryAppService = memoryAppService;
        _configuration = configuration;
    }

    public async Task<List<AgentMemoryEntry>> GetAllAsync(Guid agentId) =>
        (await _memoryAppService.GetAllForClientAsync(new AgentMemoryClientRequestDto { Token = GetToken(), AgentId = agentId }))
        .Select(x => new AgentMemoryEntry(x.Key, x.Value, x.UpdatedAtUtc))
        .ToList();

    public Task SaveAsync(Guid agentId, string key, string value) =>
        _memoryAppService.SaveForClientAsync(
            new AgentMemorySaveForClientDto { Token = GetToken(), AgentId = agentId, Key = key, Value = value }
        );

    public Task DeleteAsync(Guid agentId, string key) =>
        _memoryAppService.DeleteForClientAsync(
            new AgentMemoryClientRequestDto { Token = GetToken(), AgentId = agentId, Key = key }
        );

    private string GetToken() =>
        !string.IsNullOrWhiteSpace(_configuration["Agent:NodeToken"])
            ? _configuration["Agent:NodeToken"]!
            : throw new ArgumentException("Memory requires an agent that is connected to a node.");
}