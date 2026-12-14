using System;
using System.Globalization;
using System.Threading.Tasks;
using OmniAgent.Settings;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.DistributedLocking;
using Volo.Abp.SettingManagement;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class TokenBudgetManager : DomainService
{
    private readonly IRepository<TokenUsage, Guid> _usageRepository;
    private readonly ISettingManager _settingManager;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public TokenBudgetManager(
        IRepository<TokenUsage, Guid> usageRepository,
        ISettingManager settingManager,
        IAbpDistributedLock distributedLock,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _usageRepository = usageRepository;
        _settingManager = settingManager;
        _distributedLock = distributedLock;
        _unitOfWorkManager = unitOfWorkManager;
    }

    private static int CurrentPeriod => DateTime.UtcNow.Year * 100 + DateTime.UtcNow.Month;

    // Zero means unlimited. A limit set for the user overrides the default one.
    public async Task<long> GetLimitAsync(Guid userId) => await GetUserLimitAsync(userId) ?? await GetDefaultLimitAsync();

    // Read through the setting manager, ISettingProvider would return the current user's own limit.
    public async Task<long> GetDefaultLimitAsync() =>
        Parse(await _settingManager.GetOrNullGlobalAsync(OmniAgentSettings.Agent.MonthlyTokenLimit)) ?? 0;

    public async Task<long?> GetUserLimitAsync(Guid userId) =>
        Parse(await _settingManager.GetOrNullForUserAsync(OmniAgentSettings.Agent.MonthlyTokenLimit, userId, fallback: false));

    // Null removes the user's limit. The value is stored even when it equals the default one.
    public Task SetUserLimitAsync(Guid userId, long? limit) =>
        _settingManager.SetForUserAsync(
            userId,
            OmniAgentSettings.Agent.MonthlyTokenLimit,
            limit?.ToString(CultureInfo.InvariantCulture),
            forceToSet: true
        );

    public async Task<long> GetUsedAsync(Guid userId)
    {
        var period = CurrentPeriod;
        var usage = await _usageRepository.FindAsync(x => x.UserId == userId && x.Period == period);

        return usage?.Tokens ?? 0;
    }

    public async Task<bool> IsAvailableAsync(Guid userId)
    {
        var limit = await GetLimitAsync(userId);

        return limit <= 0 || await GetUsedAsync(userId) < limit;
    }

    public async Task AddAsync(Guid userId, long tokens)
    {
        if (tokens <= 0)
        {
            return;
        }

        var period = CurrentPeriod;

        await using var handle = await _distributedLock.TryAcquireAsync($"TokenUsage:{userId}", TimeSpan.FromSeconds(30))
                                 ?? throw new TimeoutException("Could not lock the token usage counter.");

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);
        var usage = await _usageRepository.FindAsync(x => x.UserId == userId && x.Period == period);

        if (usage == null)
        {
            await _usageRepository.InsertAsync(new TokenUsage(GuidGenerator.Create()) { UserId = userId, Period = period, Tokens = tokens });
        }
        else
        {
            usage.Tokens += tokens;
            await _usageRepository.UpdateAsync(usage);
        }

        await unitOfWork.CompleteAsync();
    }

    private static long? Parse(string? value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit) ? limit : null;
}