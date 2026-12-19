using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentMemoryPlugin : BaseAgentPlugin, IAgentMemoryPlugin
{
    private IAgentMemoryStore MemoryStore => LazyServiceProvider.LazyGetRequiredService<IAgentMemoryStore>();

    private Guid AgentId =>
        Kernel.Data.TryGetValue("AgentId", out var value) && value is Guid agentId
            ? agentId
            : throw new InvalidOperationException("The agent id is not available in this kernel.");

    [KernelFunction("Remember")]
    [HasSideEffects]
    [Description("Save or update a long-term memory for this agent. The key names the memory, the value is what to remember.")]
    public async Task<string> RememberAsync(string key, string value)
    {
        key = key.Trim();

        if (key.Length == 0)
        {
            return "A memory key is required.";
        }

        if (key.Length > AgentMemoryLimits.MaxKeyLength)
        {
            return $"The memory key is too long (max {AgentMemoryLimits.MaxKeyLength} characters).";
        }

        if (value.Length > AgentMemoryLimits.MaxValueLength)
        {
            return $"The memory value is too long (max {AgentMemoryLimits.MaxValueLength} characters).";
        }

        await MemoryStore.SaveAsync(AgentId, key, value);

        return $"Remembered '{key}'.";
    }

    [KernelFunction("Recall")]
    [Description("Read this agent's long-term memories, newest first. Pass a query to only get the memories whose key or value contains it.")]
    public async Task<string> RecallAsync(string? query = null)
    {
        var memories = await MemoryStore.GetAllAsync(AgentId);

        var filtered = string.IsNullOrWhiteSpace(query)
            ? memories
            : memories
                .Where(m => m.Key.Contains(query, StringComparison.OrdinalIgnoreCase)
                            || m.Value.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

        if (filtered.Count == 0)
        {
            return string.IsNullOrWhiteSpace(query) ? "No memories yet." : $"No memories match '{query}'.";
        }

        var result = string.Join("\n", filtered.Take(AgentMemoryLimits.MaxRecallResults).Select(m => $"- {m.Key}: {m.Value}"));

        return filtered.Count > AgentMemoryLimits.MaxRecallResults
            ? $"{result}\n({filtered.Count - AgentMemoryLimits.MaxRecallResults} more memories were not shown. Use a query to narrow them.)"
            : result;
    }

    [KernelFunction("Forget")]
    [HasSideEffects]
    [Description("Delete one of this agent's long-term memories by its key.")]
    public async Task<string> ForgetAsync(string key)
    {
        key = key.Trim();

        await MemoryStore.DeleteAsync(AgentId, key);

        return $"Forgot '{key}'.";
    }
}