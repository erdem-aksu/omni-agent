using Medallion.Threading;

namespace OmniAgent.Services;

public class NullDistributedLockProvider : IDistributedLockProvider
{
    public IDistributedLock CreateLock(string name)
    {
        return null!;
    }
}