using Volo.Abp.Data;
using Volo.Abp.SettingManagement;
using Volo.Abp.Threading;

namespace OmniAgent.EntityFrameworkCore;

public static class OmniAgentEfCoreEntityExtensionMappings
{
    private static readonly OneTimeRunner OneTimeRunner = new();

    public static void Configure()
    {
        OmniAgentGlobalFeatureConfigurator.Configure();
        OmniAgentModuleExtensionConfigurator.Configure();

        OneTimeRunner.Run(
            () =>
            {
                AbpCommonDbProperties.DbTablePrefix = OmniAgentConsts.DbTablePrefix;
                SettingConsts.MaxValueLength = 8192;
                SettingConsts.MaxValueLengthValue = 8192;
            }
        );
    }
}