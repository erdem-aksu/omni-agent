using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Localization;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Sharing;

public class ResourceAccessPolicyTests
{
    private readonly IRepository<ResourceShare, Guid> _resourceShareRepository = Substitute.For<IRepository<ResourceShare, Guid>>();
    private readonly IRepository<IdentityUser, Guid> _userRepository = Substitute.For<IRepository<IdentityUser, Guid>>();
    private readonly IPermissionChecker _permissionChecker = Substitute.For<IPermissionChecker>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly List<ResourceShare> _shares = [];
    private readonly List<IdentityUser> _users = [];
    private readonly FakeResourceAccessDefinition _agentDefinition = new(ResourceType.Agent);
    private readonly DateTime _now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public ResourceAccessPolicyTests()
    {
        _clock.Now.Returns(_now);
        _userRepository.GetQueryableAsync().Returns(_users.AsQueryable());
        _userRepository.AsyncExecuter.Returns(new AsyncQueryableExecuter([]));
        _resourceShareRepository
            .GetListAsync(Arg.Any<Expression<Func<ResourceShare, bool>>>())
            .Returns(
                call => Task.FromResult(
                    _shares
                        .AsQueryable()
                        .Where(call.Arg<Expression<Func<ResourceShare, bool>>>())
                        .ToList()
                )
            );
    }

    [Fact]
    public async Task Owner_Should_Get_Every_Allowed_Capability()
    {
        var user = AddUser();
        var resourceId = Guid.NewGuid();
        _agentDefinition.Owners.Add((resourceId, user.Id));

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe(_agentDefinition.AllowedCapabilities, ignoreOrder: true);
        await CreatePolicy().CheckAsync(user.Id, ResourceType.Agent, resourceId, ResourceCapability.Approve);
    }

    [Fact]
    public async Task Role_Shares_Should_Be_United()
    {
        var firstRoleId = Guid.NewGuid();
        var secondRoleId = Guid.NewGuid();
        var user = AddUser(firstRoleId, secondRoleId);
        var resourceId = Guid.NewGuid();

        AddShare(resourceId, ResourceCapability.View, GranteeType.Role, firstRoleId);
        AddShare(resourceId, ResourceCapability.Run, GranteeType.Role, secondRoleId);
        AddShare(resourceId, ResourceCapability.Edit, GranteeType.Role, Guid.NewGuid());

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe([ResourceCapability.View, ResourceCapability.Run], ignoreOrder: true);
    }

    [Fact]
    public async Task Direct_User_Share_Should_Be_Applied()
    {
        var user = AddUser();
        var resourceId = Guid.NewGuid();

        AddShare(resourceId, ResourceCapability.Run, GranteeType.User, user.Id);

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe([ResourceCapability.Run]);
    }

    [Fact]
    public async Task Expired_Share_Should_Be_Ignored()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var resourceId = Guid.NewGuid();

        AddShare(resourceId, ResourceCapability.View, GranteeType.Role, roleId, _now.AddMinutes(-1));
        AddShare(resourceId, ResourceCapability.Run, GranteeType.Role, roleId, _now.AddMinutes(1));

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe([ResourceCapability.Run]);
    }

    [Fact]
    public async Task Capability_That_Was_Not_Shared_Should_Be_Denied()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var resourceId = Guid.NewGuid();
        var policy = CreatePolicy();

        AddShare(resourceId, ResourceCapability.View, GranteeType.Role, roleId);

        await policy.CheckAsync(user.Id, ResourceType.Agent, resourceId, ResourceCapability.View);
        await Should.ThrowAsync<AbpAuthorizationException>(
            () => policy.CheckAsync(user.Id, ResourceType.Agent, resourceId, ResourceCapability.Edit)
        );
    }

    [Fact]
    public async Task Global_Permission_Should_Grant_Without_A_Share()
    {
        var user = AddUser();
        var resourceId = Guid.NewGuid();
        _agentDefinition.GlobalPermissions[ResourceCapability.View] = ["Agents.Default"];
        _permissionChecker.IsGrantedAsync("Agents.Default").Returns(true);

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe([ResourceCapability.View]);
    }

    [Fact]
    public async Task Share_Should_Grant_Without_A_Global_Permission()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var resourceId = Guid.NewGuid();
        _agentDefinition.GlobalPermissions[ResourceCapability.Approve] = ["Agents.Approve"];

        AddShare(resourceId, ResourceCapability.Approve, GranteeType.Role, roleId);

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe([ResourceCapability.Approve]);
    }

    [Fact]
    public async Task Share_And_Global_Permission_Should_Be_United_Not_Intersected()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var resourceId = Guid.NewGuid();
        _agentDefinition.GlobalPermissions[ResourceCapability.Run] = ["Agents.TriggerShared"];
        _permissionChecker.IsGrantedAsync("Agents.TriggerShared").Returns(true);

        AddShare(resourceId, ResourceCapability.View, GranteeType.Role, roleId);

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBe([ResourceCapability.View, ResourceCapability.Run], ignoreOrder: true);
    }

    [Fact]
    public async Task Capability_Outside_The_Definition_Should_Not_Be_Granted()
    {
        var user = AddUser();
        var resourceId = Guid.NewGuid();
        _agentDefinition.AllowedCapabilitiesOverride = new HashSet<ResourceCapability> { ResourceCapability.View };
        _agentDefinition.GlobalPermissions[ResourceCapability.Run] = ["Agents.TriggerShared"];
        _permissionChecker.IsGrantedAsync("Agents.TriggerShared").Returns(true);

        var capabilities = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId);

        capabilities.ShouldBeEmpty();
    }

    [Fact]
    public async Task Batch_Should_Return_Each_Resource_With_One_Query()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var policy = CreatePolicy();

        AddShare(firstId, ResourceCapability.View, GranteeType.Role, roleId);
        AddShare(secondId, ResourceCapability.Run, GranteeType.Role, roleId);

        var result = await policy.GetCapabilitiesAsync(user.Id, ResourceType.Agent, [firstId, secondId]);

        result[firstId].ShouldBe([ResourceCapability.View]);
        result[secondId].ShouldBe([ResourceCapability.Run]);

        await policy.GetCapabilitiesAsync(user.Id, ResourceType.Agent, [firstId, secondId]);

        await _resourceShareRepository.Received(1).GetListAsync(Arg.Any<Expression<Func<ResourceShare, bool>>>());
        await _userRepository.Received(1).GetQueryableAsync();
    }

    [Fact]
    public async Task Batch_With_Owned_Resources_Should_Use_One_Ownership_Query()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var ownedId = Guid.NewGuid();
        var sharedId = Guid.NewGuid();
        var otherId = Guid.NewGuid();

        _agentDefinition.Owners.Add((ownedId, user.Id));
        AddShare(sharedId, ResourceCapability.View, GranteeType.Role, roleId);

        var result = await CreatePolicy().GetCapabilitiesAsync(user.Id, ResourceType.Agent, [ownedId, sharedId, otherId]);

        result[ownedId].ShouldBe(_agentDefinition.AllowedCapabilities, ignoreOrder: true);
        result[sharedId].ShouldBe([ResourceCapability.View]);
        result[otherId].ShouldBeEmpty();

        _agentDefinition.OwnershipQueries.ShouldBe(1);
        await _resourceShareRepository.Received(1).GetListAsync(Arg.Any<Expression<Func<ResourceShare, bool>>>());
    }

    [Fact]
    public async Task Different_Resource_Types_Should_Not_Leak()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var resourceId = Guid.NewGuid();
        var otherType = (ResourceType)1;
        var otherDefinition = new FakeResourceAccessDefinition(otherType);
        var policy = CreatePolicy(_agentDefinition, otherDefinition);

        AddShare(resourceId, ResourceCapability.View, GranteeType.Role, roleId);

        (await policy.GetCapabilitiesAsync(user.Id, ResourceType.Agent, resourceId))
            .ShouldBe([ResourceCapability.View]);
        (await policy.GetCapabilitiesAsync(user.Id, otherType, resourceId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Shared_Resource_Ids_Should_Only_Include_Resources_Granting_The_Capability()
    {
        var roleId = Guid.NewGuid();
        var user = AddUser(roleId);
        var runId = Guid.NewGuid();
        var viewId = Guid.NewGuid();
        var expiredId = Guid.NewGuid();

        AddShare(runId, ResourceCapability.Run, GranteeType.Role, roleId);
        AddShare(viewId, ResourceCapability.View, GranteeType.Role, roleId);
        AddShare(expiredId, ResourceCapability.Run, GranteeType.Role, roleId, _now.AddMinutes(-1));

        (await CreatePolicy().GetSharedResourceIdsAsync(user.Id, ResourceType.Agent, ResourceCapability.Run))
            .ShouldBe([runId]);
    }

    [Fact]
    public async Task Granted_For_All_Should_Accept_Any_Granting_Permission()
    {
        _agentDefinition.GlobalPermissions[ResourceCapability.Run] = ["Agents.Upsert", "Agents.TriggerShared"];
        _permissionChecker.IsGrantedAsync("Agents.TriggerShared").Returns(true);

        (await CreatePolicy().IsGrantedForAllAsync(ResourceType.Agent, ResourceCapability.Run)).ShouldBeTrue();
        (await CreatePolicy().IsGrantedForAllAsync(ResourceType.Agent, ResourceCapability.Approve)).ShouldBeFalse();
    }

    private ResourceAccessPolicy CreatePolicy(params IResourceAccessDefinition[] definitions) =>
        new(
            definitions.Length == 0 ? [_agentDefinition] : definitions,
            _resourceShareRepository,
            _userRepository,
            _permissionChecker,
            _clock,
            new TestStringLocalizer<OmniAgentResource>()
        );

    private IdentityUser AddUser(params Guid[] roleIds)
    {
        var user = new IdentityUser(Guid.NewGuid(), $"user-{Guid.NewGuid():N}", $"{Guid.NewGuid():N}@test.local");

        foreach (var roleId in roleIds)
        {
            user.AddRole(roleId);
        }

        _users.Add(user);

        return user;
    }

    private void AddShare(
        Guid resourceId,
        ResourceCapability capabilities,
        GranteeType granteeType,
        Guid granteeId,
        DateTime? expiresAt = null,
        ResourceType resourceType = ResourceType.Agent) =>
        _shares.Add(
            new ResourceShare(Guid.NewGuid())
            {
                ResourceType = resourceType,
                ResourceId = resourceId,
                GranteeType = granteeType,
                GranteeId = granteeId,
                Capabilities = capabilities,
                ExpiresAt = expiresAt
            }
        );

    private sealed class FakeResourceAccessDefinition : IResourceAccessDefinition
    {
        public FakeResourceAccessDefinition(ResourceType resourceType)
        {
            ResourceType = resourceType;
        }

        public ResourceType ResourceType { get; }

        public IReadOnlySet<ResourceCapability> AllowedCapabilities =>
            AllowedCapabilitiesOverride ?? Enum.GetValues<ResourceCapability>().ToHashSet();

        public IReadOnlySet<ResourceCapability>? AllowedCapabilitiesOverride { get; set; }

        public Dictionary<ResourceCapability, string[]> GlobalPermissions { get; } = [];

        public HashSet<(Guid ResourceId, Guid UserId)> Owners { get; } = [];

        public int OwnershipQueries { get; private set; }

        public Task<IReadOnlySet<Guid>> GetOwnedResourceIdsAsync(Guid userId, IReadOnlyCollection<Guid> resourceIds)
        {
            OwnershipQueries++;

            return Task.FromResult<IReadOnlySet<Guid>>(
                resourceIds.Where(x => Owners.Contains((x, userId))).ToHashSet()
            );
        }

        public IReadOnlyList<string> GrantingPermissions(ResourceCapability capability) =>
            GlobalPermissions.TryGetValue(capability, out var permissions) ? permissions : [];
    }
}