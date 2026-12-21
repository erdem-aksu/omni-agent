using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Security.Claims;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using FluentValidation;
using FluentValidation.AspNetCore;
using Hangfire;
using Hangfire.Redis.StackExchange;
using Medallion.Threading;
using Medallion.Threading.Redis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using MudBlazor.Services;
using OmniAgent.Account;
using OmniAgent.AuditLogs;
using OmniAgent.BackgroundJobs;
using OmniAgent.Blazor.Bundling;
using OmniAgent.Blazor.Components;
using OmniAgent.Blazor.Controllers;
using OmniAgent.Blazor.Filters;
using OmniAgent.Blazor.Hubs;
using OmniAgent.Blazor.Menus;
using OmniAgent.Blazor.Routing;
using OmniAgent.Blazor.Services;
using OmniAgent.Blazor.Swagger;
using OmniAgent.Blazor.Theme;
using OmniAgent.BlobStoring;
using OmniAgent.Data;
using OmniAgent.ElasticSearch;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Helpers;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using OmniAgent.OpenIddict;
using OmniAgent.Security;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using StackExchange.Redis;
using Volo.Abp;
using Volo.Abp.AspNetCore.Auditing;
using Volo.Abp.AspNetCore.Components.Server;
using Volo.Abp.AspNetCore.Components.Web;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc.AntiForgery;
using Volo.Abp.AspNetCore.Mvc.ApiExploring;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations;
using Volo.Abp.AspNetCore.Mvc.Libs;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.ProxyScripting;
using Volo.Abp.AspNetCore.Mvc.UI.Bundling;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared.Bundling;
using Volo.Abp.AspNetCore.Mvc.UI.Theming;
using Volo.Abp.AspNetCore.Serilog;
using Volo.Abp.AspNetCore.SignalR;
using Volo.Abp.AspNetCore.VirtualFileSystem;
using Volo.Abp.Auditing;
using Volo.Abp.Autofac;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.FileSystem;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.Caching;
using Volo.Abp.Caching.StackExchangeRedis;
using Volo.Abp.DistributedLocking;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.Http;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.Json;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict;
using Volo.Abp.Security.Claims;
using Volo.Abp.Swashbuckle;
using Volo.Abp.UI.Navigation;
using Volo.Abp.UI.Navigation.Urls;
using Volo.Abp.Users;
using Volo.Abp.VirtualFileSystem;
using BackgroundJobArgsHelper = OmniAgent.BackgroundJobs.BackgroundJobArgsHelper;
using ErrorController = Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared.Controllers.ErrorController;
using ForwardedHeadersOptions = Microsoft.AspNetCore.Builder.ForwardedHeadersOptions;
using IPNetwork = System.Net.IPNetwork;

namespace OmniAgent.Blazor;

[DependsOn(
    typeof(OmniAgentApplicationModule),
    typeof(OmniAgentEntityFrameworkCoreModule),
    typeof(AbpIdentityAspNetCoreModule),
    typeof(AbpBackgroundWorkersModule),
    typeof(AbpAutofacModule),
    typeof(AbpSwashbuckleModule),
    typeof(AbpAspNetCoreSerilogModule),
    typeof(AbpAspNetCoreComponentsServerModule),
    typeof(AbpAspNetCoreMvcUiBundlingModule),
    typeof(AbpOpenIddictAspNetCoreModule),
    typeof(AbpExceptionHandlingModule),
    typeof(AbpCachingStackExchangeRedisModule),
    typeof(AbpAspNetCoreSignalRModule)
)]
public class OmniAgentBlazorModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        var hostingEnvironment = context.Services.GetHostingEnvironment();

        StringEncryptionPassphraseValidator.Validate(configuration);

        context.Services.PreConfigure<AbpMvcDataAnnotationsLocalizationOptions>(
            options =>
            {
                options.AddAssemblyResource(
                    typeof(OmniAgentResource),
                    typeof(OmniAgentDomainModule).Assembly,
                    typeof(OmniAgentDomainSharedModule).Assembly,
                    typeof(OmniAgentApplicationModule).Assembly,
                    typeof(OmniAgentApplicationContractsModule).Assembly,
                    typeof(OmniAgentBlazorModule).Assembly
                );
            }
        );

        PreConfigure<OpenIddictBuilder>(
            builder =>
            {
                builder.AddValidation(
                    options =>
                    {
                        options.AddAudiences("OmniAgent");
                        options.UseLocalServer();
                        options.UseAspNetCore();
                    }
                );
            }
        );

        PreConfigure<AbpOpenIddictAspNetCoreOptions>(
            options => { options.AddDevelopmentEncryptionAndSigningCertificate = false; }
        );

        PreConfigure<OpenIddictServerBuilder>(
            builder =>
            {
                var keyStorage = hostingEnvironment.IsDevelopment() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.MachineKeySet;

                builder.AddEncryptionCertificate(OpenIddictCertificateLoader.Load(configuration, hostingEnvironment.ContentRootPath, OpenIddictCertificateLoader.EncryptionCertificateFileName, keyStorage));
                builder.AddSigningCertificate(OpenIddictCertificateLoader.Load(configuration, hostingEnvironment.ContentRootPath, OpenIddictCertificateLoader.SigningCertificateFileName, keyStorage));

                builder.SetAccessTokenLifetime(TimeSpan.FromDays(7));
                builder.SetIdentityTokenLifetime(TimeSpan.FromDays(7));
                builder.SetRefreshTokenLifetime(TimeSpan.FromDays(30));

                builder.Configure(
                    options =>
                    {
                        options.AuthorizationEndpointUris.Clear();
                        options.DeviceAuthorizationEndpointUris.Clear();
                        options.RevocationEndpointUris.Clear();
                        options.ResponseTypes.Clear();
                        options.GrantTypes.Clear();

                        options.GrantTypes.Add(OpenIddictConstants.GrantTypes.Password);
                        options.GrantTypes.Add(OpenIddictConstants.GrantTypes.RefreshToken);
                        options.GrantTypes.Add(OpenIddictConstants.GrantTypes.ClientCredentials);
                    }
                );
            }
        );

        PreConfigure<AbpAspNetCoreComponentsWebOptions>(
            options => { options.IsBlazorWebApp = true; }
        );
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var hostingEnvironment = context.Services.GetHostingEnvironment();
        var configuration = context.Services.GetConfiguration();

        // Add services to the container.
        context.Services.AddRazorComponents()
            .AddInteractiveServerComponents();
        context.Services.AddHealthChecks();

        ConfigureBlazorHub();
        ConfigureBlazorComponents(context);
        ConfigureUrls(configuration);
        ConfigureConventionalControllers();
        ConfigureBundles(hostingEnvironment);
        ConfigureCache();
        ConfigureOpenIddict();
        ConfigureAuthentication(context);
        ConfigureSso(context, configuration);
        ConfigureValidation(context);
        ConfigureBlobStoring(context, configuration);
        ConfigureElasticSearch(configuration);
        ConfigureVirtualFileSystem(hostingEnvironment);
        ConfigureDataProtection(context, configuration, hostingEnvironment);
        ConfigureDistributedLocking(context, configuration);
        ConfigureBackgroundJobs(context, configuration);
        ConfigureCors(context, configuration);
        ConfigureRouter();
        ConfigureAntiForgery();
        ConfigureMenu();
        ConfigureAuditLogging();
        ConfigureForwardedHeaders(configuration);
        ConfigureRateLimiters(context, configuration);
        ConfigureSwaggerServices(context, configuration);
    }

    private void ConfigureBlazorHub()
    {
        Configure<HubOptions>(
            options =>
            {
                options.MaximumReceiveMessageSize = 1024 * 1024;
                options.DisableImplicitFromServicesParameters = true;
            }
        );
    }

    private void ConfigureUrls(IConfiguration configuration)
    {
        Configure<AppUrlOptions>(
            options =>
            {
                var mvcApp = options.Applications["MVC"];
                mvcApp.RootUrl = configuration["App:SelfUrl"];
                mvcApp.Urls["Login"] = "login";
                mvcApp.Urls["PasswordReset"] = "password-reset";
                mvcApp.Urls["EmailConfirmation"] = "Account/EmailConfirmation";
                options.RedirectAllowedUrls.AddRange(configuration["App:RedirectAllowedUrls"]?.Split(',') ?? []);
            }
        );
    }

    private void ConfigureConventionalControllers()
    {
        Configure<AbpAspNetCoreMvcOptions>(
            options =>
            {
                options.ConventionalControllers.Create(
                    typeof(OmniAgentApplicationModule).Assembly,
                    setting =>
                    {
                        setting.RootPath = "";
                        setting.ControllerModelConfigurer = controllerModel =>
                        {
                            foreach (var modelAction in controllerModel.Actions)
                            {
                                modelAction.ApiExplorer.IsVisible = modelAction.IsRemoteService(
                                    OmniAgentRemoteServiceConsts.RemotePublicServiceName
                                );
                                if (modelAction.ApiExplorer.IsVisible == false)
                                {
                                    foreach (var selector in modelAction.Selectors)
                                    {
                                        selector.AttributeRouteModel = new AttributeRouteModel();
                                    }
                                }
                            }
                        };
                    }
                );

                options.ControllersToRemove.Add(typeof(AbpServiceProxyScriptController));
                options.ControllersToRemove.Add(typeof(AbpApplicationConfigurationScriptController));
                options.ControllersToRemove.Add(typeof(AbpApplicationLocalizationScriptController));
                options.ControllersToRemove.Add(typeof(AbpApplicationLocalizationController));
                options.ControllersToRemove.Add(typeof(FileController));
                options.ControllersToRemove.Add(typeof(ErrorController));
            }
        );

        Configure<AbpMvcLibsOptions>(
            options => { options.CheckLibs = false; }
        );
    }

    private void ConfigureCache()
    {
        Configure<AbpDistributedCacheOptions>(
            options =>
            {
                options.KeyPrefix = "OmniAgent:";
                options.HideErrors = false;
            }
        );
    }

    private void ConfigureElasticSearch(IConfiguration configuration)
    {
        Configure<ElasticSearchOptions>(configuration.GetSection("ElasticSearch"));
    }

    private void ConfigureMenu()
    {
        Configure<AbpNavigationOptions>(options => { options.MenuContributors.Add(new OmniAgentMenuContributor()); });
    }

    private void ConfigureRouter()
    {
        Configure<AbpRouterOptions>(options => { options.AppAssembly = typeof(OmniAgentBlazorModule).Assembly; });
    }

    private void ConfigureAntiForgery()
    {
        Configure<AbpAntiForgeryOptions>(options => { options.AutoValidate = false; });
    }

    private void ConfigureValidation(ServiceConfigurationContext context)
    {
        Configure<MvcOptions>(
            options => { options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true; }
        );

        ValidatorOptions.Global.DefaultRuleLevelCascadeMode = CascadeMode.Stop;
        context.Services.AddFluentValidationAutoValidation(
            options => { options.DisableDataAnnotationsValidation = true; }
        );
    }

    private void ConfigureBlobStoring(ServiceConfigurationContext context, IConfiguration configuration)
    {
        var useMinio = !string.IsNullOrWhiteSpace(configuration["BlobStoring:Minio:Endpoint"]);
        var fileSystemBasePath = configuration["BlobStoring:FileSystem:BasePath"]
                                 ?? Path.Combine(AppContext.BaseDirectory, "blob-storage");

        Configure<AbpBlobStoringOptions>(
            options =>
            {
                options.Containers.ConfigureDefault(
                    container =>
                    {
                        container.IsMultiTenant = false;
                        if (!useMinio)
                        {
                            container.UseFileSystem(c => c.BasePath = fileSystemBasePath);
                        }
                        else
                        {
                            container.UseMinio(c => configuration.GetSection("BlobStoring:Minio").Bind(c));
                        }

                        container.SetPublicUrl(configuration["BlobStoring:PublicUrl"]);

                        var contentTypeProvider = context.Services.GetRequiredService<AbpFileExtensionContentTypeProvider>();
                        container.SetContentTypeProvider(ext => contentTypeProvider.TryGetContentType(ext, out var contentType) ? contentType : null);
                    }
                );

                options.Containers.Configure<TempBlobContainer>(
                    container =>
                    {
                        container.IsMultiTenant = false;
                        if (!useMinio)
                        {
                            container.UseFileSystem(c => c.BasePath = Path.Combine(fileSystemBasePath, "temp"));
                        }
                        else
                        {
                            container.UseMinio(
                                c =>
                                {
                                    configuration.GetSection("BlobStoring:Minio").Bind(c);
                                    c.BucketName = "";
                                }
                            );
                        }

                        container.SetPublicUrl(configuration["BlobStoring:PublicUrl"]);
                        container.SetLifecycleEnabled(true);
                        container.SetLifecycleExpiryDays(1);

                        var contentTypeProvider = context.Services.GetRequiredService<AbpFileExtensionContentTypeProvider>();
                        container.SetContentTypeProvider(ext => contentTypeProvider.TryGetContentType(ext, out var contentType) ? contentType : null);
                    }
                );
            }
        );
    }

    private void ConfigureBundles(IHostEnvironment hostingEnvironment)
    {
        Configure<AbpBundlingOptions>(
            options =>
            {
                options.Mode = hostingEnvironment.IsDevelopment()
                    ? BundlingMode.None
                    : BundlingMode.BundleAndMinify;

                //BLAZOR UI
                options.StyleBundles.Add(
                    BlazorGlobalBundles.Styles.Global,
                    bundle => { bundle.Contributors.Add<BlazorGlobalStyleContributor>(); }
                );
                options.ScriptBundles.Add(
                    BlazorGlobalBundles.Scripts.Global,
                    bundle => { bundle.Contributors.Add<BlazorGlobalScriptContributor>(); }
                );

                //WEB
                options.StyleBundles.Configure(
                    StandardBundles.Styles.Global,
                    bundle => bundle.Contributors.Remove<SharedThemeGlobalStyleContributor>(true)
                );
                options.ScriptBundles.Configure(
                    StandardBundles.Scripts.Global,
                    bundle => bundle.Contributors.Remove<SharedThemeGlobalScriptContributor>(true)
                );
                options.StyleBundles.Add(
                    WebGlobalBundles.Styles.Global,
                    bundle => { bundle.Contributors.Add<WebGlobalStyleContributor>(); }
                );
                options.ScriptBundles.Add(
                    WebGlobalBundles.Scripts.Global,
                    bundle => { bundle.Contributors.Add<WebGlobalScriptContributor>(); }
                );
            }
        );

        Configure<AbpThemingOptions>(
            options =>
            {
                options.Themes.Add<BasicTheme>();
                options.DefaultThemeName = BasicTheme.Name;
            }
        );
    }

    private void ConfigureOpenIddict()
    {
        Configure<OpenIddictServerAspNetCoreOptions>(
            options => { options.DisableTransportSecurityRequirement = true; }
        );
    }

    private void ConfigureAuthentication(ServiceConfigurationContext context)
    {
        context.Services.ConfigureApplicationCookie(
            options => options.ForwardDefaultSelector = ctx =>
            {
                var authorization = ctx.Request.Headers.Authorization.ToString();
                return (!authorization.IsNullOrWhiteSpace() && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                       || (ctx.Request.Path.StartsWithSegments("/api")
                           && !ctx.Request.Path.StartsWithSegments("/api/library")
                            && !ctx.Request.Path.StartsWithSegments("/api/agent-skills/export"))
                    ? OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
                    : null;
            }
        );

        context.Services.Configure<AbpClaimsPrincipalFactoryOptions>(
            options =>
            {
                options.IsDynamicClaimsEnabled = true;
                options.IsRemoteRefreshEnabled = false;
            }
        );
    }

    private void ConfigureSso(ServiceConfigurationContext context, IConfiguration configuration)
    {
        var sso = SsoOptions.From(configuration);

        if (!sso.IsEnabled)
        {
            return;
        }

        context.Services.AddAuthentication()
            .AddOpenIdConnect(
                SsoOptions.Scheme,
                sso.DisplayName,
                options =>
                {
                    options.SignInScheme = IdentityConstants.ExternalScheme;
                    options.Authority = sso.Authority;
                    options.ClientId = sso.ClientId;
                    options.ClientSecret = sso.ClientSecret;
                    options.ResponseType = OpenIdConnectResponseType.Code;
                    options.UsePkce = true;
                    options.CallbackPath = "/signin-sso";
                    options.GetClaimsFromUserInfoEndpoint = true;
                    options.Scope.Add("email");
                    options.ClaimActions.MapJsonKey("email_verified", "email_verified");
                    options.ClaimActions.MapJsonKey(ClaimTypes.Email, "email");
                }
            );
    }

    private void ConfigureVirtualFileSystem(IWebHostEnvironment hostingEnvironment)
    {
        Configure<AbpVirtualFileSystemOptions>(
            options => { options.FileSets.AddEmbedded<OmniAgentBlazorModule>(); }
        );

        if (hostingEnvironment.IsDevelopment())
        {
            Configure<AbpVirtualFileSystemOptions>(
                options =>
                {
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentDomainSharedModule>(Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}OmniAgent.Domain.Shared"));
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentDomainModule>(Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}OmniAgent.Domain"));
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentApplicationContractsModule>(Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}OmniAgent.Application.Contracts"));
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentApplicationModule>(Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}OmniAgent.Application.Application"));
                    options.FileSets.ReplaceEmbeddedByPhysical<OmniAgentBlazorModule>(hostingEnvironment.ContentRootPath);
                }
            );
        }
    }

    private void ConfigureBlazorComponents(ServiceConfigurationContext context)
    {
        context.Services.AddMudServices();
        context.Services.AddTransient<MudBlazor.MudLocalizer, AppMudLocalizer>();
        context.Services.AddScoped<AppThemeService>();
        context.Services.AddScoped<AppDialogService>();
    }

    private void ConfigureDataProtection(
        ServiceConfigurationContext context,
        IConfiguration configuration,
        IHostEnvironment hostingEnvironment)
    {
        var dataProtectionBuilder = context.Services.AddDataProtection().SetApplicationName("OmniAgent");

        var keyStorage = hostingEnvironment.IsDevelopment() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.MachineKeySet;

        dataProtectionBuilder.ProtectKeysWithCertificate(
            OpenIddictCertificateLoader.Load(configuration, hostingEnvironment.ContentRootPath, OpenIddictCertificateLoader.EncryptionCertificateFileName, keyStorage)
        );

        var redis = ConnectionMultiplexer.Connect(configuration["Redis:Configuration"]!);
        dataProtectionBuilder.PersistKeysToStackExchangeRedis(redis, "OmniAgent-Protection-Keys");
    }

    private void ConfigureDistributedLocking(ServiceConfigurationContext context, IConfiguration configuration)
    {
        context.Services.Configure<AbpDistributedLockOptions>(
            options => { options.KeyPrefix = "OmniAgent:"; }
        );

        context.Services.AddSingleton<IDistributedLockProvider>(
            _ =>
            {
                var connection = ConnectionMultiplexer.Connect(configuration["Redis:Configuration"]!);
                return new RedisDistributedSynchronizationProvider(connection.GetDatabase());
            }
        );
    }

    private void ConfigureBackgroundJobs(ServiceConfigurationContext context, IConfiguration configuration)
    {
        Configure<AbpBackgroundJobOptions>(
            options => { options.IsJobExecutionEnabled = false; }
        );

        Configure<BackgroundJobOptions>(
            options => { options.IsJobExecutionEnabled = false; }
        );

        context.Services.AddHangfire(
            config =>
            {
                config.UseRedisStorage(
                    configuration["Redis:Configuration"]!,
                    new RedisStorageOptions
                    {
                        Prefix = "{OmniAgentHangfire}:"
                    }
                );
            }
        );
    }

    private void ConfigureAuditLogging()
    {
        Configure<AbpAuditingOptions>(
            options =>
            {
                options.AlwaysLogOnException = false;
                options.IsEnabledForAnonymousUsers = false;
                options.IsEnabledForGetRequests = false;
                options.Contributors.Add(new AppAuditLogContributor());
            }
        );

        Configure<AbpAspNetCoreAuditingOptions>(
            options => { options.IgnoredUrls.Add("/hangfire/stats"); }
        );
    }

    private void ConfigureCors(ServiceConfigurationContext context, IConfiguration configuration)
    {
        context.Services.AddCors(
            options =>
            {
                options.AddDefaultPolicy(
                    builder =>
                    {
                        builder
                            .WithOrigins(
                                configuration["App:CorsOrigins"]
                                    ?.Split(",", StringSplitOptions.RemoveEmptyEntries)
                                    .Select(o => o.RemovePostFix("/"))
                                    .ToArray() ?? []
                            )
                            .WithAbpExposedHeaders()
                            .SetIsOriginAllowedToAllowWildcardSubdomains()
                            .AllowAnyHeader()
                            .AllowAnyMethod()
                            .AllowCredentials();
                    }
                );
            }
        );
    }

    private void ConfigureForwardedHeaders(IConfiguration configuration)
    {
        Configure<ForwardedHeadersOptions>(
            options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = null;
                foreach (var ip in configuration.GetSection("KnownProxies").Get<string[]>() ?? [])
                {
                    if (ip.Contains('/'))
                    {
                        var ipBlock = ip.Split('/');
                        options.KnownIPNetworks.Add(
                            new IPNetwork(
                                IPAddress.Parse(ipBlock[0]),
                                Convert.ToInt32(ipBlock[1])
                            )
                        );
                    }
                    else
                    {
                        options.KnownProxies.Add(IPAddress.Parse(ip));
                    }
                }
            }
        );
    }

    private static void WarnAboutForwardedHeadersConfiguration(ApplicationInitializationContext context)
    {
        var logger = context.ServiceProvider.GetRequiredService<ILogger<OmniAgentBlazorModule>>();
        var knownProxies = context.GetConfiguration().GetSection("KnownProxies").Get<string[]>() ?? [];

        if (knownProxies.Length == 0)
        {
            logger.LogWarning(
                "KnownProxies is not configured. X-Forwarded-* headers are trusted from loopback only, so behind a reverse proxy the client IP, the scheme and IP based rate limits fall back to the proxy address."
            );
        }

        foreach (var entry in knownProxies.Where(x => x.EndsWith("/0", StringComparison.Ordinal)))
        {
            logger.LogWarning("KnownProxies entry {Entry} trusts every client; any caller can spoof its IP address through X-Forwarded-For.", entry);
        }
    }

    private void ConfigureRateLimiters(ServiceConfigurationContext context, IConfiguration configuration)
    {
        context.Services.AddRateLimiter(
            limiterOptions =>
            {
                limiterOptions.OnRejected = async (ctx, cancellationToken) =>
                {
                    if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        ctx.HttpContext.Response.Headers.RetryAfter =
                            ((int) retryAfter.TotalSeconds).ToString(NumberFormatInfo.InvariantInfo);
                    }

                    ctx.HttpContext.RequestServices.GetService<ILoggerFactory>()
                        ?.CreateLogger("Microsoft.AspNetCore.RateLimiting.RateLimitingMiddleware")
                        .LogInformation("Rate limit exceeded. Request from {ClientIp} to {RequestPath} rejected.", ctx.HttpContext.Connection.RemoteIpAddress, ctx.HttpContext.Request.Path);

                    var localizer = ctx.HttpContext.RequestServices.GetRequiredService<IStringLocalizer<OmniAgentResource>>();

                    ctx.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                    if (ctx.HttpContext.Request.IsAjax() || ctx.HttpContext.Request.CanAccept("application/json"))
                    {
                        var jsonSerializer = ctx.HttpContext.RequestServices.GetRequiredService<IJsonSerializer>();
                        ctx.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                        ctx.HttpContext.Response.Headers.Append("Content-Type", "application/json");
                        await ctx.HttpContext.Response.WriteAsync(
                            jsonSerializer.Serialize(
                                new RemoteServiceErrorResponse(
                                    new RemoteServiceErrorInfo
                                    {
                                        Code = "429",
                                        Message = localizer["RateLimitExceeded"]
                                    }
                                )
                            ),
                            cancellationToken
                        );
                    }
                };

                var (whitelistIps, whitelistNetworks) = IPHelper.ParseIpAddresses(configuration.GetSection("RateLimiting:WhitelistIps").Get<string[]>());
                var whitelistEndpoints = configuration.GetSection("RateLimiting:WhitelistEndpoints").Get<string[]>() ?? [];

                limiterOptions.AddPolicy(
                    "IpBasedRateLimiting",
                    ctx =>
                    {
                        var currentUser = ctx.RequestServices.GetService<ICurrentUser>();
                        var clientIp = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                        if (IPHelper.CheckKnownAddress(clientIp, whitelistIps, whitelistNetworks))
                        {
                            return RateLimitPartition.GetNoLimiter("host");
                        }

                        if (whitelistEndpoints.Any(e => ctx.Request.Path.StartsWithSegments(e)))
                        {
                            return RateLimitPartition.GetNoLimiter("host");
                        }

                        if (currentUser?.IsAuthenticated == true)
                        {
                            return RateLimitPartition.GetTokenBucketLimiter(
                                clientIp,
                                _ => new TokenBucketRateLimiterOptions
                                {
                                    TokenLimit = 5,
                                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                                    QueueLimit = 2,
                                    ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                                    TokensPerPeriod = 5,
                                    AutoReplenishment = true
                                }
                            );
                        }

                        return RateLimitPartition.GetTokenBucketLimiter(
                            clientIp,
                            _ => new TokenBucketRateLimiterOptions
                            {
                                TokenLimit = 1,
                                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                                QueueLimit = 1,
                                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                                TokensPerPeriod = 1,
                                AutoReplenishment = true
                            }
                        );
                    }
                );
            }
        );
    }

    private static void ConfigureSwaggerServices(ServiceConfigurationContext context, IConfiguration configuration)
    {
        context.Services.Configure<AbpRemoteServiceApiDescriptionProviderOptions>(
            options => { options.SupportedResponseTypes.RemoveAll(t => t.StatusCode is not 200 and not 500); }
        );

        context.Services.AddAbpSwaggerGen(
            options =>
            {
                options.AddServer(new OpenApiServer { Url = $"{configuration["App:SelfUrl"]}" });

                options.SwaggerDoc("api", new OpenApiInfo { Title = "OmniAgent Api", Version = "v1" });

                options.DocInclusionPredicate(
                    (document, description) =>
                    {
                        return document switch
                        {
                            "api" => description.IsRemoteService(
                                OmniAgentRemoteServiceConsts.RemotePublicServiceName
                            ),
                            _ => true
                        };
                    }
                );

                options.CustomSchemaIds(
                    t =>
                    {
                        string GetFullNameHandlingNullableAndGenerics(Type type)
                        {
                            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
                            {
                                return type.GenericTypeArguments[0].Name;
                            }

                            if (type.IsGenericType)
                            {
                                var genericType = type.GetGenericTypeDefinition();
                                return $"{genericType.Name[..genericType.Name.IndexOf('`')]}<{type.GenericTypeArguments.Select(GetFullNameHandlingNullableAndGenerics).Aggregate((a, b) => a + "," + b)}>";
                            }

                            return type.Name;
                        }

                        return GetFullNameHandlingNullableAndGenerics(t);
                    }
                );
                options.CustomOperationIds(
                    d => (d.ActionDescriptor as ControllerActionDescriptor)?.ActionName
                );

                options.DocumentFilter<MultipleDocumentFilter>();
                options.OperationFilter<EnumTypesOperationFilter>();
                options.SchemaFilter<EnumTypesSchemaFilter>();

                options.MapType<TimeSpan>(() => new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-span", Example = "00:00:00" });
                options.MapType<DateOnly>(() => new OpenApiSchema { Type = JsonSchemaType.String, Format = "date", Example = "0001-01-01" });
                options.MapType<TimeOnly>(() => new OpenApiSchema { Type = JsonSchemaType.String, Format = "time", Example = "00:00:00" });
            }
        );
    }

    public override async Task OnPreApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        await context.ServiceProvider
            .GetRequiredService<DataProtectionKeyInitializer>()
            .EnsureKeysAsync();

        await context.ServiceProvider
            .GetRequiredService<OmniAgentDbMigrationService>()
            .MigrateAsync();

        context.ServiceProvider.GetRequiredService<JobStorage>();
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        await base.OnApplicationInitializationAsync(context);

        var backgroundWorkerManager = context.ServiceProvider.GetRequiredService<IBackgroundWorkerManager>();

        await backgroundWorkerManager.AddAsync(
            context.ServiceProvider.GetRequiredService<ApprovalChannelWorker>()
        );
        await backgroundWorkerManager.AddAsync(
            context.ServiceProvider.GetRequiredService<AutomationDispatchWorker>()
        );
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        var env = context.GetEnvironment();
        var app = context.GetApplicationBuilder();

        app.UseAbpRequestLocalization(
            options =>
            {
                options.RequestCultureProviders.RemoveAll(p => p is not CookieRequestCultureProvider);
                options.RequestCultureProviders.Insert(0, new LanguageHeaderRequestCultureProvider { Options = options });
            }
        );

        WarnAboutForwardedHeadersConfiguration(context);

        app.UseForwardedHeaders();

        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseExceptionHandler("/error", createScopeForErrors: true);
            app.UseStatusCodePagesWithReExecute("/error/{0}", createScopeForStatusCodePages: true);
        }

        app.UseAbpSecurityHeaders();
        app.UseCorrelationId();
        app.MapAbpStaticAssets();
        app.UseRouting();
        app.UseCors();
        app.UseAuthentication();
        app.UseAbpOpenIddictValidation();
        app.UseAbpTimeZone();
        app.UseUnitOfWork();
        app.UseRateLimiter();
        app.UseDynamicClaims();
        app.UseAntiforgery();
        app.UseAuthorization();
        app.UseAuditing();
        app.UseAbpSerilogEnrichers();

        app.UseAbpSwaggerUI(
            c =>
            {
                c.SwaggerEndpoint("/swagger/api/swagger.json", "OmniAgent API");

                c.OAuthScopes("OmniAgent");
            }
        );

        app.UseConfiguredEndpoints(
            builder =>
            {
                builder.MapHealthChecks("/health");

                builder.MapRazorComponents<App>()
                    .AddInteractiveServerRenderMode()
                    .AddAdditionalAssemblies([.. builder.ServiceProvider.GetRequiredService<IOptions<AbpRouterOptions>>().Value.AdditionalAssemblies])
                    .DisableRateLimiting();

                builder.MapRazorPages()
                    .RequireRateLimiting("IpBasedRateLimiting");

                builder.MapControllers()
                    .RequireRateLimiting("IpBasedRateLimiting");

                builder.MapHangfireDashboard(
                        "/hangfire",
                        new DashboardOptions
                        {
                            AsyncAuthorization = [new HangfireAuthorizationFilter()],
                            DisplayNameFunc = BackgroundJobArgsHelper.GetDashboardDisplayNameProvider()
                        }
                    )
                    .RequireAuthorization();

                builder.MapSwagger()
                    .RequireAuthorization(OmniAgentPermissions.Settings.Default);
            }
        );
    }
}