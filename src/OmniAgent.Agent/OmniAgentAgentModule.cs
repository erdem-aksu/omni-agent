using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.BackgroundJobs;
using OmniAgent.Workers;
using Polly;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Autofac;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Http.Client;
using Volo.Abp.Http.Client.IdentityModel;
using Volo.Abp.Identity;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;
using Volo.Abp.VirtualFileSystem;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentHttpApiClientModule),
    typeof(OmniAgentApplicationCommonModule),
    typeof(AbpHttpClientIdentityModelModule),
    typeof(AbpIdentityHttpApiClientModule),
    typeof(AbpBackgroundWorkersModule),
    typeof(AbpAutofacModule)
)]
public class OmniAgentAgentModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        var agentId = configuration["Agent:Id"] ?? Guid.NewGuid().ToString();
        var clientToken = configuration["Agent:ClientToken"];

        PreConfigure<AbpHttpClientBuilderOptions>(
            options =>
            {
                options.ProxyClientActions.Add(
                    (_, _, client) =>
                    {
                        client.DefaultRequestHeaders.Add("User-Agent", $"OmniAgent.Agent-{agentId}");

                        if (!string.IsNullOrWhiteSpace(clientToken))
                        {
                            client.DefaultRequestHeaders.Add(AgentClientConsts.HeaderName, clientToken);
                        }
                    }
                );
                options.ProxyClientBuildActions.Add(
                    (_, clientBuilder) =>
                    {
                        clientBuilder.AddTransientHttpErrorPolicy(
                            policyBuilder => policyBuilder.WaitAndRetryAsync(3, i => TimeSpan.FromSeconds(Math.Pow(2, i)))
                        );
                    }
                );
            }
        );
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var hostingEnvironment = context.Services.GetSingletonInstance<IHostEnvironment>();

        Configure<AbpUnitOfWorkDefaultOptions>(
            options => { options.TransactionBehavior = UnitOfWorkTransactionBehavior.Disabled; }
        );

        Configure<AbpLocalizationOptions>(
            options => { options.Languages.Add(new LanguageInfo("en", "en", "English")); }
        );

        Configure<AbpAuditingOptions>(
            options =>
            {
                options.AlwaysLogOnException = false;
                options.IsEnabledForAnonymousUsers = false;
                options.IsEnabledForGetRequests = false;
            }
        );

        Configure<AbpMultiTenancyOptions>(options => { options.IsEnabled = false; });

        ConfigureAuthentication(context);
        ConfigureVirtualFileSystem(hostingEnvironment);
        ConfigureBackgroundJobs();

        context.Services.AddTransient<IAgentApprovalGate, RemoteApprovalGate>();
        context.Services.AddTransient<IToolPolicyAuditor, ToolPolicyAuditor>();
    }

    private void ConfigureAuthentication(ServiceConfigurationContext context)
    {
        context.Services.Configure<AbpClaimsPrincipalFactoryOptions>(
            options =>
            {
                options.IsDynamicClaimsEnabled = false;
                options.IsRemoteRefreshEnabled = false;
            }
        );
    }

    private void ConfigureVirtualFileSystem(IHostEnvironment hostingEnvironment)
    {
        if (hostingEnvironment.IsDevelopment())
        {
            Configure<AbpVirtualFileSystemOptions>(
                options =>
                {
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentDomainSharedModule>(Path.Combine(hostingEnvironment.ContentRootPath, "../../../../OmniAgent.Domain.Shared"));
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentApplicationContractsModule>(Path.Combine(hostingEnvironment.ContentRootPath, "../../../../OmniAgent.Application.Contracts"));
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentAgentModule>(Path.Combine(hostingEnvironment.ContentRootPath, "../../"));
                }
            );
        }
    }

    private void ConfigureBackgroundJobs()
    {
        Configure<BackgroundJobOptions>(
            options => { options.IsJobExecutionEnabled = false; }
        );

        Configure<AbpBackgroundWorkerOptions>(
            options => { options.IsEnabled = true; }
        );
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        var logger = context.ServiceProvider.GetRequiredService<ILogger<OmniAgentAgentModule>>();
        var configuration = context.ServiceProvider.GetRequiredService<IConfiguration>();

        logger.LogInformation("Agent__Id => {AgentId}", configuration["Agent:Id"]);
        logger.LogInformation("Agent__Version => {AgentVersion}", configuration["Agent:Version"]);
        logger.LogInformation("Agent__WorkerPeriod => {WorkerPeriod}", configuration["Agent:WorkerPeriod"]);
        logger.LogInformation("Agent__MaxConcurrentAutomations => {MaxConcurrentAutomations}", configuration["Agent:MaxConcurrentAutomations"]);
        logger.LogInformation("Agent__CpuThreshold => {CpuThreshold}", configuration["Agent:CpuThreshold"] ?? "80");
        logger.LogInformation("Agent__MemoryThreshold => {MemoryThreshold}", configuration["Agent:MemoryThreshold"] ?? "80");

        var cpuQuota = int.Parse(configuration["Agent:CpuQuota"] ?? "10000");
        var effectiveCores = cpuQuota / 100000.0;
        logger.LogInformation(
            "Allocated CPU Cores => {ProcessorCount} (Effective: {Effective} - {Ratio})",
            Environment.ProcessorCount,
            effectiveCores.ToString("F2", System.Globalization.CultureInfo.CurrentCulture),
            (effectiveCores / Environment.ProcessorCount).ToString("P", System.Globalization.CultureInfo.CurrentCulture));
        var memoryLimit = long.Parse(configuration["Agent:MemoryLimit"] ?? "268435456");
        logger.LogInformation("Allocated Memory => {MemoryMB} MB", memoryLimit / 1024 / 1024);

        var backgroundWorkerManager = context.ServiceProvider.GetRequiredService<IBackgroundWorkerManager>();

        var agentAppService = context.ServiceProvider.GetRequiredService<IAgentAppService>();
        var agentId = Guid.TryParse(configuration["Agent:Id"], out var id) ? id : Guid.Empty;
        _ = await RetryStartupCallAsync(() => agentAppService.GetForClientAsync(agentId), logger);

        await backgroundWorkerManager.AddAsync(context.ServiceProvider.GetRequiredService<UniversalAgentWorker>());
    }

    private static async Task<T> RetryStartupCallAsync<T>(Func<Task<T>> call, ILogger logger)
    {
        const int maxAttempts = 6;
        var attempt = 0;

        try
        {
            return await Policy
                .Handle<HttpRequestException>()
                .Or<AbpRemoteCallException>()
                .WaitAndRetryAsync(
                    maxAttempts - 1,
                    retry => TimeSpan.FromSeconds(Math.Min(2 * Math.Pow(2, retry - 1), 15)),
                    (exception, delay, _, _) => logger.LogWarning(
                        exception,
                        "Startup server call failed (attempt {Attempt}/{MaxAttempts}), retrying in {Delay}",
                        attempt,
                        maxAttempts,
                        delay)
                )
                .ExecuteAsync(() =>
                {
                    attempt++;
                    return call();
                });
        }
        catch (Exception ex) when (ex is HttpRequestException or AbpRemoteCallException)
        {
            logger.LogError(ex, "Startup server call failed after {MaxAttempts} attempts", maxAttempts);
            throw;
        }
    }
}