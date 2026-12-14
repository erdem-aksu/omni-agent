using System;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Agents;

public class TelegramApprovalBotManager : DomainService
{
    private const string TelegramPluginName = "Telegram";

    private readonly IRepository<TelegramApprovalBot, Guid> _botRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IStringEncryptionService _stringEncryptionService;

    public TelegramApprovalBotManager(
        IRepository<TelegramApprovalBot, Guid> botRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        AgentPluginManager agentPluginManager,
        IStringEncryptionService stringEncryptionService)
    {
        _botRepository = botRepository;
        _agentPluginRepository = agentPluginRepository;
        _agentPluginManager = agentPluginManager;
        _stringEncryptionService = stringEncryptionService;
    }

    public async Task<string?> GetTokenAsync()
    {
        var bot = (await _botRepository.GetListAsync()).FirstOrDefault();

        return bot == null ? null : _stringEncryptionService.Decrypt(bot.EncryptedToken);
    }

    // Tokens of the same bot share the numeric prefix, also after the secret part has been rotated.
    public static bool IsSameBot(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left)
        && !string.IsNullOrWhiteSpace(right)
        && left.Trim().Split(':')[0] == right.Trim().Split(':')[0];

    public async Task<bool> IsUsedByAgentAsync(string token)
    {
        var definition = _agentPluginManager.GetPluginDefinition(TelegramPluginName);

        if (definition == null)
        {
            return false;
        }

        var plugins = await _agentPluginRepository.GetListAsync(x => x.PluginName == TelegramPluginName);

        return plugins.Any(
            plugin => IsSameBot(
                token,
                _agentPluginManager.DecryptConfiguration(plugin.Configuration, definition.FieldDefinitions)
                    .GetValueOrDefaultAs<string>("BotToken")
            )
        );
    }

    public async Task SetTokenAsync(string? token)
    {
        await _botRepository.DeleteManyAsync(await _botRepository.GetListAsync(), autoSave: true);

        if (!string.IsNullOrWhiteSpace(token))
        {
            await _botRepository.InsertAsync(
                new TelegramApprovalBot(GuidGenerator.Create())
                {
                    EncryptedToken = _stringEncryptionService.Encrypt(token.Trim())!
                },
                autoSave: true
            );
        }
    }
}