using System;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.EventLogs;
using OmniAgent.Nodes;
using OmniAgent.Sharing;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.Reflection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.SettingManagement;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.Timing;

namespace OmniAgent.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ReplaceDbContext(typeof(ISettingManagementDbContext))]
[ConnectionStringName("Default")]
public class OmniAgentDbContext :
    AbpDbContext<OmniAgentDbContext>,
    IIdentityDbContext,
    ISettingManagementDbContext,
    IDataProtectionKeyContext
{
    public DbSet<IdentityUser> Users { get; set; }
    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; set; }

    public DbSet<Setting> Settings { get; set; } = null!;
    public DbSet<SettingDefinitionRecord> SettingDefinitionRecords { get; set; } = null!;

    public DbSet<EventLog> EventLogs { get; set; } = null!;
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
    public DbSet<Node> Nodes { get; set; } = null!;
    public DbSet<NodeRegistrationToken> NodeRegistrationTokens { get; set; } = null!;
    public DbSet<Agent> Agents { get; set; } = null!;
    public DbSet<AgentLog> AgentLogs { get; set; } = null!;
    public DbSet<ResourceShare> ResourceShares { get; set; } = null!;
    public DbSet<AgentModelConfig> AgentModelConfigs { get; set; } = null!;
    public DbSet<AgentKnowledge> AgentKnowledges { get; set; } = null!;
    public DbSet<AgentMemory> AgentMemories { get; set; } = null!;
    public DbSet<AgentMcpServer> AgentMcpServers { get; set; } = null!;
    public DbSet<AgentPlugin> AgentPlugins { get; set; } = null!;
    public DbSet<Automation> Automations { get; set; } = null!;
    public DbSet<AgentRun> AgentRuns { get; set; } = null!;
    public DbSet<AutomationRun> AutomationRuns { get; set; } = null!;
    public DbSet<AutomationStepRun> AutomationStepRuns { get; set; } = null!;
    public DbSet<LibraryAutomation> LibraryAutomations { get; set; } = null!;
    public DbSet<LibraryAutomationCategory> LibraryAutomationCategories { get; set; } = null!;

    public DbSet<ChatSession> ChatSessions { get; set; } = null!;

    public DbSet<ChatSessionMessage> ChatSessionMessages { get; set; } = null!;

    public DbSet<ChatSessionParticipant> ChatSessionParticipants { get; set; } = null!;

    public DbSet<ChatPendingAction> ChatPendingActions { get; set; } = null!;

    public DbSet<AgentTask> AgentTasks { get; set; } = null!;

    public DbSet<AgentModelProvider> AgentModelProviders { get; set; } = null!;

    public DbSet<ApprovalRequest> ApprovalRequests { get; set; } = null!;

    public DbSet<TokenUsage> TokenUsages { get; set; } = null!;

    public DbSet<AgentApprover> AgentApprovers { get; set; } = null!;

    public DbSet<ApprovalNotification> ApprovalNotifications { get; set; } = null!;

    public DbSet<ApprovalChannelSetting> ApprovalChannelSettings { get; set; } = null!;

    public DbSet<AgentSkill> AgentSkills { get; set; } = null!;

    public DbSet<AgentSkillAttachment> AgentSkillAttachments { get; set; } = null!;

    public DbSet<AgentSkillFile> AgentSkillFiles { get; set; } = null!;

    public DbSet<AgentSkillProposal> AgentSkillProposals { get; set; } = null!;

    public OmniAgentDbContext(DbContextOptions<OmniAgentDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<SettingDefinitionRecord>().Metadata.SetIsTableExcludedFromMigrations(true);

        var secretProtector = LazyServiceProvider?.LazyGetService<IStringEncryptionService>() is { } encryptionService
            ? new StoredSecretProtector(encryptionService)
            : null;

        modelBuilder.ConfigurePermissionManagement();
        modelBuilder.ConfigureSettingManagement();
        modelBuilder.ConfigureAuditLogging();
        modelBuilder.ConfigureIdentity();
        modelBuilder.ConfigureOpenIddict();
        modelBuilder.ConfigureFeatureManagement();

        modelBuilder.Entity<EventLog>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "EventLogs", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.OwnsOne(
                    e => e.LogEvent,
                    ob =>
                    {
                        ob.ToJson();
                        ob.OwnsOne(e => e.Properties);
                    }
                );
            }
        );

        modelBuilder.Entity<DataProtectionKey>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "DataProtectionKeys", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();
            }
        );

        modelBuilder.Entity<Node>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "Nodes", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasMany(e => e.Agents).WithOne(e => e.Node).HasForeignKey(e => e.NodeId).OnDelete(DeleteBehavior.Restrict);
            }
        );

        modelBuilder.Entity<NodeRegistrationToken>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "NodeRegistrationTokens", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasIndex(e => e.TokenHash).IsUnique();
            }
        );

        modelBuilder.Entity<Agent>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "Agents", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.ResourceLimits).HasJsonConversion();
                b.Property(e => e.ToolPolicies).HasJsonConversion();

                b.HasIndex(e => e.ClientTokenHash);

                b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.ModelConfig).WithOne(e => e.Agent).HasForeignKey<AgentModelConfig>(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Logs).WithOne(e => e.Agent).HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Knowledges).WithOne(e => e.Agent).HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.McpServers).WithOne(e => e.Agent).HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Plugins).WithOne(e => e.Agent).HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.SkillAttachments).WithOne(e => e.Agent).HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
            }
        );

        modelBuilder.Entity<ResourceShare>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ResourceShares", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.ResourceType).HasConversion<string>();

                b.HasIndex(e => new { e.ResourceType, e.ResourceId, e.GranteeType, e.GranteeId }).IsUnique();
                b.HasIndex(e => new { e.ResourceType, e.ResourceId });
            }
        );

        modelBuilder.Entity<AgentLog>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentLogs", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();
            }
        );

        modelBuilder.Entity<AgentModelConfig>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentModelConfigs", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();
            }
        );


        modelBuilder.Entity<AgentKnowledge>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentKnowledges", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();
            }
        );

        modelBuilder.Entity<AgentMemory>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentMemories", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Key).HasMaxLength(AgentMemoryLimits.MaxKeyLength);
                b.Property(e => e.Value).HasMaxLength(AgentMemoryLimits.MaxValueLength);

                b.HasOne(e => e.Agent).WithMany().HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(e => new { e.AgentId, e.Key }).IsUnique();
            }
        );

        modelBuilder.Entity<AgentMcpServer>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentMcpServers", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Headers).HasEncryptedJsonConversion(secretProtector);
            }
        );

        modelBuilder.Entity<AgentPlugin>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentPlugins", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Configuration).HasJsonConversion();
            }
        );

        modelBuilder.Entity<Automation>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "Automations", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Interval).HasJsonConversion();
                b.Property(e => e.Steps).HasJsonConversion();
                b.Property(e => e.ApiKey).HasEncryptedConversion(secretProtector);

                b.HasIndex(e => new { e.IsActive, e.NextExecution });
            }
        );

        modelBuilder.Entity<AgentRun>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentRuns", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.AutomationName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.TriggerEventName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.ErrorMessage).HasMaxLength(AgentRunLimits.MaxErrorLength);
                b.Property(e => e.TriggerEventData).HasJsonConversion();
                b.Property(e => e.TriggerParameters).HasJsonConversion();

                b.HasOne<Agent>().WithMany().HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne<Automation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Steps).WithOne().HasForeignKey(e => e.AgentRunId).OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(e => new { e.AutomationId, e.StartTime });
                b.HasIndex(e => new { e.AgentId, e.Status });
                b.HasIndex(e => e.StartTime);
            }
        );

        modelBuilder.Entity<AgentStepRun>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentStepRuns", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Name).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.ErrorMessage).HasMaxLength(AgentRunLimits.MaxErrorLength);
                b.Property(e => e.OutputSummary).HasMaxLength(AgentRunLimits.MaxOutputSummaryLength);

                b.HasMany(e => e.ToolCalls).WithOne().HasForeignKey(e => e.AgentStepRunId).OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(e => new { e.AgentRunId, e.Order });
            }
        );

        modelBuilder.Entity<AutomationToolCall>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AutomationToolCalls", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.PluginName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.FunctionName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.ErrorMessage).HasMaxLength(AgentRunLimits.MaxErrorLength);
                b.Property(e => e.ArgumentsSummary).HasMaxLength(AgentRunLimits.MaxArgumentsSummaryLength);
                b.Property(e => e.ResultSummary).HasMaxLength(AgentRunLimits.MaxResultSummaryLength);

                b.HasIndex(e => e.AgentStepRunId);
            }
        );

        modelBuilder.Entity<AutomationRun>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AutomationRuns", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.AutomationName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.TemplateKey).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.TriggerEventName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.ErrorMessage).HasMaxLength(AutomationRunLimits.MaxErrorLength);
                b.Property(e => e.TriggerEventData).HasJsonConversion();
                b.Property(e => e.TriggerParameters).HasJsonConversion();

                b.HasOne<Automation>().WithMany().HasForeignKey(e => e.AutomationId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Steps).WithOne().HasForeignKey(e => e.AutomationRunId).OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(e => new { e.Status, e.DeadlineUtc });
                b.HasIndex(e => new { e.AutomationId, e.StartTime });
                b.HasIndex(e => new { e.ChatSessionId, e.StartTime });
                b.HasIndex(e => e.ParentRunId);
                b.HasIndex(e => e.AgentTaskId);
            }
        );

        modelBuilder.Entity<AutomationStepRun>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AutomationStepRuns", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Name).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.TargetAgentName).HasMaxLength(AgentRunLimits.MaxNameLength);
                b.Property(e => e.ErrorMessage).HasMaxLength(AutomationRunLimits.MaxErrorLength);
                b.Property(e => e.Step).HasJsonConversion();

                b.HasIndex(e => new { e.Status, e.NextAttemptTime, e.AutomationRunId });
                b.HasIndex(e => new { e.TargetAgentId, e.Status });
                b.HasIndex(e => e.AgentRunId);
            }
        );

        modelBuilder.Entity<LibraryAutomationCategory>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "LibraryAutomationCategories", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasIndex(x => x.Slug).IsUnique();
            }
        );

        modelBuilder.Entity<LibraryAutomation>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "LibraryAutomations", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasOne(e => e.Agent).WithOne(e => e.LibraryAutomation).HasForeignKey<LibraryAutomation>(e => e.AgentId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);

                b.Property(e => e.PendingChange).HasJsonConversion();

                b.OwnsOne(
                    e => e.ModelConfig,
                    ob =>
                    {
                        ob.ToJson();

                        ob.Property(e => e.ExtraProperties).HasJsonConversion();
                    }
                );

                b.OwnsMany(e => e.McpServers, ob => ob.ToJson());

                b.OwnsMany(
                    e => e.Automations,
                    ob =>
                    {
                        ob.ToJson();

                        ob.Property(e => e.Interval).HasJsonConversion();
                        ob.Property(e => e.Steps).HasJsonConversion();
                    }
                );

                b.OwnsMany(
                    e => e.Plugins,
                    ob =>
                    {
                        ob.ToJson();

                        ob.Property(p => p.Configuration).HasJsonConversion();
                    }
                );
            }
        );

        modelBuilder.Entity<ChatSession>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ChatSessions", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Agent).WithMany().HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Messages).WithOne(e => e.ChatSession).HasForeignKey(e => e.ChatSessionId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(e => e.Participants).WithOne(e => e.ChatSession).HasForeignKey(e => e.ChatSessionId).OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(e => new { e.UserId, e.LastMessageAt });
            }
        );

        modelBuilder.Entity<ChatSessionMessage>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ChatSessionMessages", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasIndex(e => e.ChatSessionId);
            }
        );

        modelBuilder.Entity<AgentModelProvider>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentModelProviders", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasIndex(e => e.Slug).IsUnique();
            }
        );

        modelBuilder.Entity<ChatSessionParticipant>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ChatSessionParticipants", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasOne(e => e.Agent).WithMany().HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(e => new { e.ChatSessionId, e.AgentId }).IsUnique();
            }
        );

        modelBuilder.Entity<ChatPendingAction>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ChatPendingActions", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasIndex(e => new { e.ChatSessionId, e.Status });
                b.HasIndex(e => e.OwnerUserId);
            }
        );

        modelBuilder.Entity<AgentTask>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentTasks", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasOne(e => e.FromAgent).WithMany().HasForeignKey(e => e.FromAgentId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.ToAgent).WithMany().HasForeignKey(e => e.ToAgentId).OnDelete(DeleteBehavior.Restrict);

                b.Property(e => e.EventName).HasMaxLength(AgentRunLimits.MaxNameLength);

                b.HasIndex(e => new { e.ToAgentId, e.Status });
                b.HasIndex(e => new { e.OwnerUserId, e.CreationTime });
                b.HasIndex(e => e.ChatSessionId);
            }
        );

        modelBuilder.Entity<ApprovalRequest>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ApprovalRequests", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Answer).HasMaxLength(ApprovalDecisionManager.MaxAnswerLength);

                b.HasIndex(e => e.ExternalId).IsUnique();
                b.HasIndex(e => new { e.ChatSessionId, e.Status });
            }
        );

        modelBuilder.Entity<AgentApprover>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentApprovers", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Channel).HasMaxLength(64);
                b.Property(e => e.UserId).HasMaxLength(256);
                b.Property(e => e.RecipientId).HasMaxLength(256);
                b.HasOne<Agent>().WithMany().HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(e => new { e.AgentId, e.Channel, e.UserId, e.RecipientId }).IsUnique();
            }
        );

        modelBuilder.Entity<ApprovalNotification>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ApprovalNotifications", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Channel).HasMaxLength(64);
                b.Property(e => e.RecipientId).HasMaxLength(256);
                b.Property(e => e.NonceHash).HasMaxLength(64);
                b.Property(e => e.ExternalMessageId).HasMaxLength(256);
                b.HasOne<ApprovalRequest>().WithMany().HasForeignKey(e => e.ApprovalRequestId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(e => e.NonceHash).IsUnique();
                b.HasIndex(e => new { e.ApprovalRequestId, e.Channel, e.RecipientId }).IsUnique();
            }
        );

        modelBuilder.Entity<ApprovalChannelSetting>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "ApprovalChannelSettings", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Channel).HasMaxLength(64);
                b.Property(e => e.Name).HasMaxLength(64);
                b.HasIndex(e => new { e.Channel, e.Name }).IsUnique();
            }
        );

        modelBuilder.Entity<AgentSkill>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentSkills", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Name).HasMaxLength(AgentSkillLimits.MaxNameLength);
                b.Property(e => e.Description).HasMaxLength(AgentSkillLimits.MaxDescriptionLength);

                b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(e => e.UserId);
                b.HasIndex(e => new { e.UserId, e.Name }).IsUnique();
                b.HasMany(e => e.Files).WithOne().HasForeignKey(e => e.SkillId).OnDelete(DeleteBehavior.Cascade);
            }
        );

        modelBuilder.Entity<AgentSkillFile>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentSkillFiles", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Path).HasMaxLength(AgentSkillLimits.MaxPathLength);
                b.HasIndex(e => new { e.SkillId, e.Path }).IsUnique();
            }
        );

        modelBuilder.Entity<AgentSkillProposal>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentSkillProposals", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.Property(e => e.Name).HasMaxLength(AgentSkillLimits.MaxNameLength);
                b.Property(e => e.Description).HasMaxLength(AgentSkillLimits.MaxDescriptionLength);
                b.Property(e => e.Reason).HasMaxLength(AgentSkillLimits.MaxReasonLength);

                b.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Agent).WithMany().HasForeignKey(e => e.AgentId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Skill).WithMany().HasForeignKey(e => e.SkillId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(e => e.UserId);
                b.HasIndex(e => e.AgentId);
                b.HasIndex(e => e.SkillId);
            }
        );

        modelBuilder.Entity<AgentSkillAttachment>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "AgentSkillAttachments", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasOne(e => e.Skill).WithMany().HasForeignKey(e => e.SkillId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(e => new { e.AgentId, e.SkillId }).IsUnique();
                b.HasIndex(e => e.SkillId);
            }
        );

        modelBuilder.Entity<TokenUsage>(
            b =>
            {
                b.ToTable(OmniAgentConsts.DbTablePrefix + "TokenUsages", OmniAgentConsts.DbSchema);
                b.ConfigureByConvention();

                b.HasIndex(e => new { e.UserId, e.Period }).IsUnique();
            }
        );

        // Entity types added by the module configurations above were not in the model during ABP's pass.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            ConfigureUtcDateTimeConverters(entityType);
        }
    }

    protected override void ConfigureValueConverter<TEntity>(ModelBuilder modelBuilder, IMutableEntityType mutableEntityType) =>
        ConfigureUtcDateTimeConverters(mutableEntityType);

    private static void ConfigureUtcDateTimeConverters(IMutableEntityType mutableEntityType)
    {
        if (mutableEntityType.BaseType != null
            || mutableEntityType.ClrType.IsDefined(typeof(DisableDateTimeNormalizationAttribute), true)
            || mutableEntityType.ClrType.IsDefined(typeof(OwnedAttribute), true)
            || mutableEntityType.IsOwned())
        {
            return;
        }

        foreach (var property in mutableEntityType.GetProperties())
        {
            if (property.PropertyInfo is not { CanWrite: true } propertyInfo
                || (property.ClrType != typeof(DateTime) && property.ClrType != typeof(DateTime?))
                || ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<DisableDateTimeNormalizationAttribute>(propertyInfo) != null)
            {
                continue;
            }

            var propertyName = $"{mutableEntityType.DisplayName()}.{property.Name}";
            property.SetValueConverter(
                property.ClrType == typeof(DateTime)
                    ? new UtcDateTimeValueConverter(propertyName)
                    : new UtcNullableDateTimeValueConverter(propertyName)
            );
        }
    }

    public override void Initialize(AbpEfCoreDbContextInitializationContext initializationContext)
    {
        base.Initialize(initializationContext);

        ChangeTracker.Tracking += ChangeTracker_Tracking;
    }

    protected virtual void ChangeTracker_Tracking(object? sender, EntityTrackingEventArgs e)
    {
        if (e is { State: EntityState.Added, FromQuery: false })
        {
            CheckAndSetId(e.Entry);
        }
    }

    protected override void UpdateConcurrencyStamp(EntityEntry entry)
    {
        if (!DataFilter.IsEnabled<IHasConcurrencyStamp>())
        {
            return;
        }

        base.UpdateConcurrencyStamp(entry);
    }
}