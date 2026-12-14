using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Settings;

public interface ISettingAppService : IApplicationService
{
    Task<SettingValueDictionary> GetAsync();

    Task UpdateAsync(SettingValueDictionary input);

    Task ClearEntityCacheAsync();

    Task<SettingValueDictionary> GetForUserAsync();

    Task UpdateForUserAsync(SettingValueDictionary input);
}