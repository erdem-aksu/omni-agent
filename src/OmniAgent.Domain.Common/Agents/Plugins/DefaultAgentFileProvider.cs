using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

public class DefaultAgentFileProvider : IAgentFileProvider, ITransientDependency
{
    public Task<byte[]?> GetContentsAsync(string name)
    {
        throw new NotImplementedException();
    }

    public Task<string> SaveAsync(byte[] fileData, string fileName)
    {
        throw new NotImplementedException();
    }
}