using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Data;

public class DataProtectionKeyInitializer : ITransientDependency
{
    public ILogger<DataProtectionKeyInitializer> Logger { get; set; }

    private readonly IDataProtectionProvider _dataProtectionProvider;
    private readonly IAbpDistributedLock _distributedLock;

    public DataProtectionKeyInitializer(
        IDataProtectionProvider dataProtectionProvider,
        IAbpDistributedLock distributedLock)
    {
        _dataProtectionProvider = dataProtectionProvider;
        _distributedLock = distributedLock;
        Logger = NullLogger<DataProtectionKeyInitializer>.Instance;
    }

    public async Task EnsureKeysAsync()
    {
        await using var handle = await _distributedLock.TryAcquireAsync(
            "DataProtectionKeys",
            TimeSpan.FromMinutes(2)
        );

        if (handle == null)
        {
            Logger.LogInformation("DataProtection key generation lock is held by another instance; skipping key initialization.");
            return;
        }

        Logger.LogInformation("Ensuring DataProtection keys exist...");

        _dataProtectionProvider
            .CreateProtector("OmniAgent.KeyInitialization")
            .Protect(new byte[] { 1 });

        Logger.LogInformation("DataProtection keys are ready.");
    }
}
