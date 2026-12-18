using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Agents;

public class ApprovalChannelSettingManager : DomainService
{
    private readonly IRepository<ApprovalChannelSetting, Guid> _settingRepository;
    private readonly IStringEncryptionService _stringEncryptionService;

    public ApprovalChannelSettingManager(
        IRepository<ApprovalChannelSetting, Guid> settingRepository,
        IStringEncryptionService stringEncryptionService)
    {
        _settingRepository = settingRepository;
        _stringEncryptionService = stringEncryptionService;
    }

    public async Task<Dictionary<string, string>> GetAsync(string channel) =>
        (await _settingRepository.GetListAsync(x => x.Channel == channel))
        .ToDictionary(x => x.Name, x => _stringEncryptionService.Decrypt(x.EncryptedValue)!);

    public Task<bool> IsConfiguredAsync(string channel) => _settingRepository.AnyAsync(x => x.Channel == channel);

    public async Task<string?> GetOrNullAsync(string channel, string name)
    {
        var setting = await _settingRepository.FirstOrDefaultAsync(x => x.Channel == channel && x.Name == name);

        return setting == null ? null : _stringEncryptionService.Decrypt(setting.EncryptedValue);
    }

    public async Task SetAsync(string channel, IReadOnlyDictionary<string, string> values)
    {
        await _settingRepository.DeleteAsync(x => x.Channel == channel, autoSave: true);

        await _settingRepository.InsertManyAsync(
            values
                .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                .Select(
                    x => new ApprovalChannelSetting(GuidGenerator.Create())
                    {
                        Channel = channel,
                        Name = x.Key,
                        EncryptedValue = _stringEncryptionService.Encrypt(x.Value.Trim())!
                    }
                ),
            autoSave: true
        );
    }
}