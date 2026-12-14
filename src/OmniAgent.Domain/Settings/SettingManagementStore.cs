using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace OmniAgent.Settings;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(ISettingManagementStore))]
public class SettingManagementStore : Volo.Abp.SettingManagement.SettingManagementStore, ISettingManagementStore
{
    public SettingManagementStore(
        ISettingRepository settingRepository,
        IGuidGenerator guidGenerator,
        IDistributedCache<SettingCacheItem> cache,
        ISettingDefinitionManager settingDefinitionManager)
        : base(settingRepository, guidGenerator, cache, settingDefinitionManager)
    {
    }

    [UnitOfWork]
    public new async Task<List<SettingValue>> GetListAsync(string[] names, string providerName, string providerKey)
    {
        if (names.IsNullOrEmpty())
        {
            return [];
        }

        return await base.GetListAsync(names, providerName, providerKey);
    }
}