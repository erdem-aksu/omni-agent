using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261217113926_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AgentModelProviders",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "text", nullable: false),
                DisplayName = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                ProtocolKind = table.Column<string>(type: "text", nullable: false),
                DefaultEndpoint = table.Column<string>(type: "text", nullable: true),
                ModelsEndpoint = table.Column<string>(type: "text", nullable: true),
                Modalities = table.Column<int>(type: "integer", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                SupportsFunctionCalling = table.Column<bool>(type: "boolean", nullable: false),
                SupportsStreaming = table.Column<bool>(type: "boolean", nullable: false),
                ContextLength = table.Column<int>(type: "integer", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentModelProviders", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AgentTasks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                FromAgentId = table.Column<Guid>(type: "uuid", nullable: false),
                ToAgentId = table.Column<Guid>(type: "uuid", nullable: false),
                ChatSessionId = table.Column<Guid>(type: "uuid", nullable: true),
                ParentTaskId = table.Column<Guid>(type: "uuid", nullable: true),
                CorrelationId = table.Column<Guid>(type: "uuid", nullable: false),
                TaskText = table.Column<string>(type: "text", nullable: false),
                ContextJson = table.Column<string>(type: "text", nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                Result = table.Column<string>(type: "text", nullable: true),
                ErrorMessage = table.Column<string>(type: "text", nullable: true),
                Depth = table.Column<int>(type: "integer", nullable: false),
                DeliveredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CompletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentTasks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ExternalId = table.Column<string>(type: "text", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: true),
                NodeId = table.Column<Guid>(type: "uuid", nullable: true),
                PluginName = table.Column<string>(type: "text", nullable: true),
                Action = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                RequestedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DecidedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                DecidedById = table.Column<Guid>(type: "uuid", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalRequests", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogExcelFiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                FileName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogExcelFiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationName = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ImpersonatorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ImpersonatorUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ImpersonatorTenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ImpersonatorTenantName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ExecutionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExecutionDuration = table.Column<int>(type: "integer", nullable: false),
                ClientIpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ClientName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ClientId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CorrelationId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                BrowserInfo = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                HttpMethod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                Url = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Exceptions = table.Column<string>(type: "text", nullable: true),
                Comments = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                HttpStatusCode = table.Column<int>(type: "integer", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ChatPendingActions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ChatSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestedByAgentId = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                ActionType = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                ParametersJson = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                ResultMessage = table.Column<string>(type: "text", nullable: true),
                ErrorMessage = table.Column<string>(type: "text", nullable: true),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExecutedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChatPendingActions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ClaimTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Required = table.Column<bool>(type: "boolean", nullable: false),
                IsStatic = table.Column<bool>(type: "boolean", nullable: false),
                Regex = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                RegexDescription = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ValueType = table.Column<int>(type: "integer", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClaimTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Message = table.Column<string>(type: "text", nullable: true),
                Level = table.Column<int>(type: "integer", nullable: false),
                Exception = table.Column<string>(type: "text", nullable: true),
                TimeStamp = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                LogEvent = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FeatureGroups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeatureGroups", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Features",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GroupName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ParentName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                DefaultValue = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                IsVisibleToClients = table.Column<bool>(type: "boolean", nullable: false),
                IsAvailableToHost = table.Column<bool>(type: "boolean", nullable: false),
                AllowedProviders = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ValueType = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Features", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FeatureValues",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ProviderKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeatureValues", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LibraryAutomationCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Slug = table.Column<string>(type: "text", nullable: false),
                Icon = table.Column<string>(type: "text", nullable: true),
                Color = table.Column<string>(type: "text", nullable: true),
                DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LibraryAutomationCategories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LinkUsers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceUserId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceTenantId = table.Column<Guid>(type: "uuid", nullable: true),
                TargetUserId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetTenantId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LinkUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NodeRegistrationTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<string>(type: "text", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UsedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                NodeId = table.Column<Guid>(type: "uuid", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NodeRegistrationTokens", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Nodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Host = table.Column<string>(type: "text", nullable: true),
                Config = table.Column<string>(type: "text", nullable: true),
                Token = table.Column<string>(type: "text", nullable: true),
                TokenHash = table.Column<string>(type: "text", nullable: true),
                LastHeartbeatAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Version = table.Column<string>(type: "text", nullable: true),
                Capabilities = table.Column<string>(type: "text", nullable: true),
                MaxAgents = table.Column<int>(type: "integer", nullable: false),
                Tags = table.Column<List<string>>(type: "text[]", nullable: false),
                IsDisabled = table.Column<bool>(type: "boolean", nullable: false),
                OfflineSinceUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ReassignAgents = table.Column<bool>(type: "boolean", nullable: false),
                IsEnrolled = table.Column<bool>(type: "boolean", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Nodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictApplications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ClientId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ClientSecret = table.Column<string>(type: "text", nullable: true),
                ClientType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ConsentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                DisplayName = table.Column<string>(type: "text", nullable: true),
                DisplayNames = table.Column<string>(type: "text", nullable: true),
                JsonWebKeySet = table.Column<string>(type: "text", nullable: true),
                Permissions = table.Column<string>(type: "text", nullable: true),
                PostLogoutRedirectUris = table.Column<string>(type: "text", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                RedirectUris = table.Column<string>(type: "text", nullable: true),
                Requirements = table.Column<string>(type: "text", nullable: true),
                Settings = table.Column<string>(type: "text", nullable: true),
                FrontChannelLogoutUri = table.Column<string>(type: "text", nullable: true),
                ClientUri = table.Column<string>(type: "text", nullable: true),
                LogoUri = table.Column<string>(type: "text", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictScopes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                Descriptions = table.Column<string>(type: "text", nullable: true),
                DisplayName = table.Column<string>(type: "text", nullable: true),
                DisplayNames = table.Column<string>(type: "text", nullable: true),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                Resources = table.Column<string>(type: "text", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrganizationUnits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                Code = table.Column<string>(type: "character varying(95)", maxLength: 95, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                EntityVersion = table.Column<int>(type: "integer", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationUnits", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrganizationUnits_OrganizationUnits_ParentId",
                    column: x => x.ParentId,
                    principalTable: "OrganizationUnits",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "PermissionGrants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ProviderKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionGrants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PermissionGroups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionGroups", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Permissions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GroupName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ResourceName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ManagementPermissionName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ParentName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                MultiTenancySide = table.Column<byte>(type: "smallint", nullable: false),
                Providers = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                StateCheckers = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Permissions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ResourcePermissionGrants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ProviderKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ResourceName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ResourceKey = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourcePermissionGrants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                IsStatic = table.Column<bool>(type: "boolean", nullable: false),
                IsPublic = table.Column<bool>(type: "boolean", nullable: false),
                EntityVersion = table.Column<int>(type: "integer", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SecurityLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ApplicationName = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: true),
                Identity = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: true),
                Action = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                TenantName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ClientId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CorrelationId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ClientIpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                BrowserInfo = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecurityLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Sessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SessionId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Device = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                DeviceInfo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ClientId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                IpAddresses = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                SignedIn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                LastAccessed = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Settings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "character varying(8192)", maxLength: 8192, nullable: false),
                ProviderName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ProviderKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TelegramApprovalBots",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EncryptedToken = table.Column<string>(type: "text", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramApprovalBots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TokenUsages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                Tokens = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TokenUsages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserDelegations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                SourceUserId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetUserId = table.Column<Guid>(type: "uuid", nullable: false),
                StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserDelegations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Surname = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                SecurityStamp = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsExternal = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                PhoneNumber = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                AccessFailedCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                ShouldChangePasswordOnNextLogin = table.Column<bool>(type: "boolean", nullable: false),
                EntityVersion = table.Column<int>(type: "integer", nullable: false),
                LastPasswordChangeTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastSignInTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Leaved = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalTelegramMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApprovalRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                NonceHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ChatId = table.Column<long>(type: "bigint", nullable: false),
                MessageId = table.Column<int>(type: "integer", nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalTelegramMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ApprovalTelegramMessages_ApprovalRequests_ApprovalRequestId",
                    column: x => x.ApprovalRequestId,
                    principalTable: "ApprovalRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogActions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                AuditLogId = table.Column<Guid>(type: "uuid", nullable: false),
                ServiceName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                MethodName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Parameters = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ExecutionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ExecutionDuration = table.Column<int>(type: "integer", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogActions", x => x.Id);
                table.ForeignKey(
                    name: "FK_AuditLogActions_AuditLogs_AuditLogId",
                    column: x => x.AuditLogId,
                    principalTable: "AuditLogs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EntityChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AuditLogId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ChangeTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ChangeType = table.Column<byte>(type: "smallint", nullable: false),
                EntityTenantId = table.Column<Guid>(type: "uuid", nullable: true),
                EntityId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                EntityTypeFullName = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EntityChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_EntityChanges_AuditLogs_AuditLogId",
                    column: x => x.AuditLogId,
                    principalTable: "AuditLogs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictAuthorizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                CreationDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                Scopes = table.Column<string>(type: "text", nullable: true),
                Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Subject = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                table.ForeignKey(
                    name: "FK_OpenIddictAuthorizations_OpenIddictApplications_Application~",
                    column: x => x.ApplicationId,
                    principalTable: "OpenIddictApplications",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "OrganizationUnitRoles",
            columns: table => new
            {
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationUnitRoles", x => new { x.OrganizationUnitId, x.RoleId });
                table.ForeignKey(
                    name: "FK_OrganizationUnitRoles_OrganizationUnits_OrganizationUnitId",
                    column: x => x.OrganizationUnitId,
                    principalTable: "OrganizationUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_OrganizationUnitRoles_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RoleClaims",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ClaimType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ClaimValue = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_RoleClaims_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Agents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                NodeId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                ContainerId = table.Column<string>(type: "text", nullable: true),
                ClientTokenHash = table.Column<string>(type: "text", nullable: true),
                RequiredTags = table.Column<List<string>>(type: "text[]", nullable: false),
                AllowSkillProposals = table.Column<bool>(type: "boolean", nullable: false),
                ResourceLimits = table.Column<string>(type: "text", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Agents", x => x.Id);
                table.ForeignKey(
                    name: "FK_Agents_Nodes_NodeId",
                    column: x => x.NodeId,
                    principalTable: "Nodes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Agents_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentSkills",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Description = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                Instructions = table.Column<string>(type: "text", nullable: false),
                ExtraFrontmatter = table.Column<string>(type: "text", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSkills", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentSkills_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserClaims",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ClaimType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ClaimValue = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserClaims_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserLogins",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LoginProvider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ProviderKey = table.Column<string>(type: "character varying(196)", maxLength: 196, nullable: false),
                ProviderDisplayName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserLogins", x => new { x.UserId, x.LoginProvider });
                table.ForeignKey(
                    name: "FK_UserLogins_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserOrganizationUnits",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserOrganizationUnits", x => new { x.OrganizationUnitId, x.UserId });
                table.ForeignKey(
                    name: "FK_UserOrganizationUnits_OrganizationUnits_OrganizationUnitId",
                    column: x => x.OrganizationUnitId,
                    principalTable: "OrganizationUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserOrganizationUnits_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserPasskeys",
            columns: table => new
            {
                CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1024, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Data = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserPasskeys", x => x.CredentialId);
                table.ForeignKey(
                    name: "FK_UserPasskeys_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserPasswordHistories",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Password = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserPasswordHistories", x => new { x.UserId, x.Password });
                table.ForeignKey(
                    name: "FK_UserPasswordHistories_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserRoles",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_UserRoles_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserRoles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserTokens",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LoginProvider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                Value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_UserTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EntityPropertyChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                EntityChangeId = table.Column<Guid>(type: "uuid", nullable: false),
                NewValue = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                OriginalValue = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                PropertyName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PropertyTypeFullName = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EntityPropertyChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_EntityPropertyChanges_EntityChanges_EntityChangeId",
                    column: x => x.EntityChangeId,
                    principalTable: "EntityChanges",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                AuthorizationId = table.Column<Guid>(type: "uuid", nullable: true),
                CreationDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExpirationDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Payload = table.Column<string>(type: "text", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                RedemptionDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ReferenceId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Subject = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                Type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OpenIddictApplications",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                    column: x => x.AuthorizationId,
                    principalTable: "OpenIddictAuthorizations",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "AgentApprovers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                TelegramUserId = table.Column<long>(type: "bigint", nullable: false),
                TelegramChatId = table.Column<long>(type: "bigint", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentApprovers", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentApprovers_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentKnowledges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                Source = table.Column<string>(type: "text", nullable: true),
                ChunkSize = table.Column<int>(type: "integer", nullable: false),
                VectorSize = table.Column<int>(type: "integer", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentKnowledges", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentKnowledges_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Message = table.Column<string>(type: "text", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentLogs_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentMcpServers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Endpoint = table.Column<string>(type: "text", nullable: false),
                TransportType = table.Column<int>(type: "integer", nullable: false),
                Headers = table.Column<string>(type: "text", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentMcpServers", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentMcpServers_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentModelConfigs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                Model = table.Column<string>(type: "text", nullable: true),
                MaxInputTokens = table.Column<int>(type: "integer", nullable: false),
                MaxOutputTokens = table.Column<int>(type: "integer", nullable: false),
                ChatSystemPrompt = table.Column<string>(type: "text", nullable: true),
                Temperature = table.Column<double>(type: "double precision", nullable: false),
                TopP = table.Column<double>(type: "double precision", nullable: false),
                FrequencyPenalty = table.Column<double>(type: "double precision", nullable: false),
                PresencePenalty = table.Column<double>(type: "double precision", nullable: false),
                ApiKey = table.Column<string>(type: "text", nullable: true),
                ApiSecret = table.Column<string>(type: "text", nullable: true),
                Endpoint = table.Column<string>(type: "text", nullable: true),
                ImageType = table.Column<string>(type: "text", nullable: true),
                ImageModel = table.Column<string>(type: "text", nullable: true),
                ImageApiKey = table.Column<string>(type: "text", nullable: true),
                ImageApiSecret = table.Column<string>(type: "text", nullable: true),
                ImageEndpoint = table.Column<string>(type: "text", nullable: true),
                VideoType = table.Column<string>(type: "text", nullable: true),
                VideoModel = table.Column<string>(type: "text", nullable: true),
                VideoApiKey = table.Column<string>(type: "text", nullable: true),
                VideoApiSecret = table.Column<string>(type: "text", nullable: true),
                VideoEndpoint = table.Column<string>(type: "text", nullable: true),
                AudioType = table.Column<string>(type: "text", nullable: true),
                AudioModel = table.Column<string>(type: "text", nullable: true),
                AudioApiKey = table.Column<string>(type: "text", nullable: true),
                AudioApiSecret = table.Column<string>(type: "text", nullable: true),
                AudioEndpoint = table.Column<string>(type: "text", nullable: true),
                EmbeddingType = table.Column<string>(type: "text", nullable: true),
                EmbeddingModel = table.Column<string>(type: "text", nullable: true),
                EmbeddingApiKey = table.Column<string>(type: "text", nullable: true),
                EmbeddingApiSecret = table.Column<string>(type: "text", nullable: true),
                EmbeddingEndpoint = table.Column<string>(type: "text", nullable: true),
                EmbeddingDimension = table.Column<int>(type: "integer", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentModelConfigs", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentModelConfigs_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentPlugins",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                PluginName = table.Column<string>(type: "text", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                Configuration = table.Column<string>(type: "text", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentPlugins", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentPlugins_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentShares",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentShares", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentShares_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AgentShares_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Automations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                Priority = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Cron = table.Column<string>(type: "text", nullable: true),
                Interval = table.Column<string>(type: "text", nullable: true),
                StartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                EndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastExecution = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                NextExecution = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Steps = table.Column<string>(type: "text", nullable: false),
                StepMode = table.Column<int>(type: "integer", nullable: false),
                ContinueOnStepFailure = table.Column<bool>(type: "boolean", nullable: false),
                MaxRetries = table.Column<int>(type: "integer", nullable: false),
                RetryCount = table.Column<int>(type: "integer", nullable: false),
                Timeout = table.Column<TimeSpan>(type: "interval", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                DryRun = table.Column<bool>(type: "boolean", nullable: false),
                TriggerEventName = table.Column<string>(type: "text", nullable: true),
                ApiKey = table.Column<string>(type: "text", nullable: true),
                WatchPath = table.Column<string>(type: "text", nullable: true),
                WatchFilter = table.Column<string>(type: "text", nullable: true),
                IncludeSubdirectories = table.Column<bool>(type: "boolean", nullable: false),
                IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Automations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Automations_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ChatSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Mode = table.Column<int>(type: "integer", nullable: false),
                SynthesizeWithCoordinator = table.Column<bool>(type: "boolean", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                LastMessageAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChatSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_ChatSessions_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ChatSessions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "LibraryAutomations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                AgentId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                LongDescription = table.Column<string>(type: "text", nullable: true),
                ThumbnailPath = table.Column<string>(type: "text", nullable: true),
                AgentBio = table.Column<string>(type: "text", nullable: true),
                CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                RejectionReason = table.Column<string>(type: "text", nullable: true),
                IsVerified = table.Column<bool>(type: "boolean", nullable: false),
                IsFeatured = table.Column<bool>(type: "boolean", nullable: false),
                UsageCount = table.Column<int>(type: "integer", nullable: false),
                DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                PendingChange = table.Column<string>(type: "text", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Automations = table.Column<string>(type: "jsonb", nullable: true),
                McpServers = table.Column<string>(type: "jsonb", nullable: true),
                ModelConfig = table.Column<string>(type: "jsonb", nullable: false),
                Plugins = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LibraryAutomations", x => x.Id);
                table.ForeignKey(
                    name: "FK_LibraryAutomations_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LibraryAutomations_LibraryAutomationCategories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "LibraryAutomationCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LibraryAutomations_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentSkillAttachments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                SkillId = table.Column<Guid>(type: "uuid", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSkillAttachments", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentSkillAttachments_AgentSkills_SkillId",
                    column: x => x.SkillId,
                    principalTable: "AgentSkills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AgentSkillAttachments_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentSkillFiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SkillId = table.Column<Guid>(type: "uuid", nullable: false),
                Path = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                Length = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSkillFiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentSkillFiles_AgentSkills_SkillId",
                    column: x => x.SkillId,
                    principalTable: "AgentSkills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentSkillProposals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                SkillId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Description = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                Instructions = table.Column<string>(type: "text", nullable: true),
                Files = table.Column<string>(type: "text", nullable: true),
                Reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSkillProposals", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentSkillProposals_AgentSkills_SkillId",
                    column: x => x.SkillId,
                    principalTable: "AgentSkills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AgentSkillProposals_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AgentSkillProposals_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ChatSessionMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ChatSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: true),
                Role = table.Column<int>(type: "integer", nullable: false),
                ContentType = table.Column<int>(type: "integer", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                FileName = table.Column<string>(type: "text", nullable: true),
                DeliveredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChatSessionMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ChatSessionMessages_ChatSessions_ChatSessionId",
                    column: x => x.ChatSessionId,
                    principalTable: "ChatSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ChatSessionParticipants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ChatSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                ExtraProperties = table.Column<string>(type: "text", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChatSessionParticipants", x => x.Id);
                table.ForeignKey(
                    name: "FK_ChatSessionParticipants_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ChatSessionParticipants_ChatSessions_ChatSessionId",
                    column: x => x.ChatSessionId,
                    principalTable: "ChatSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AgentApprovers_AgentId_TelegramUserId_TelegramChatId",
            table: "AgentApprovers",
            columns: new[] { "AgentId", "TelegramUserId", "TelegramChatId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentKnowledges_AgentId",
            table: "AgentKnowledges",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentLogs_AgentId",
            table: "AgentLogs",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentMcpServers_AgentId",
            table: "AgentMcpServers",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentModelConfigs_AgentId",
            table: "AgentModelConfigs",
            column: "AgentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentModelProviders_Slug",
            table: "AgentModelProviders",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentPlugins_AgentId",
            table: "AgentPlugins",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_Agents_ClientTokenHash",
            table: "Agents",
            column: "ClientTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_Agents_NodeId",
            table: "Agents",
            column: "NodeId");

        migrationBuilder.CreateIndex(
            name: "IX_Agents_UserId",
            table: "Agents",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentShares_AgentId_RoleId",
            table: "AgentShares",
            columns: new[] { "AgentId", "RoleId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentShares_RoleId",
            table: "AgentShares",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkillAttachments_AgentId_SkillId",
            table: "AgentSkillAttachments",
            columns: new[] { "AgentId", "SkillId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkillAttachments_SkillId",
            table: "AgentSkillAttachments",
            column: "SkillId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkillFiles_SkillId_Path",
            table: "AgentSkillFiles",
            columns: new[] { "SkillId", "Path" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkillProposals_AgentId",
            table: "AgentSkillProposals",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkillProposals_SkillId",
            table: "AgentSkillProposals",
            column: "SkillId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkillProposals_UserId",
            table: "AgentSkillProposals",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkills_UserId",
            table: "AgentSkills",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSkills_UserId_Name",
            table: "AgentSkills",
            columns: new[] { "UserId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentTasks_ChatSessionId",
            table: "AgentTasks",
            column: "ChatSessionId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentTasks_OwnerUserId_CreationTime",
            table: "AgentTasks",
            columns: new[] { "OwnerUserId", "CreationTime" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentTasks_ToAgentId_Status",
            table: "AgentTasks",
            columns: new[] { "ToAgentId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRequests_ExternalId",
            table: "ApprovalRequests",
            column: "ExternalId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalTelegramMessages_ApprovalRequestId_ChatId",
            table: "ApprovalTelegramMessages",
            columns: new[] { "ApprovalRequestId", "ChatId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalTelegramMessages_NonceHash",
            table: "ApprovalTelegramMessages",
            column: "NonceHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogActions_AuditLogId",
            table: "AuditLogActions",
            column: "AuditLogId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogActions_TenantId_ServiceName_MethodName_ExecutionTi~",
            table: "AuditLogActions",
            columns: new[] { "TenantId", "ServiceName", "MethodName", "ExecutionTime" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_TenantId_ExecutionTime",
            table: "AuditLogs",
            columns: new[] { "TenantId", "ExecutionTime" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_TenantId_UserId_ExecutionTime",
            table: "AuditLogs",
            columns: new[] { "TenantId", "UserId", "ExecutionTime" });

        migrationBuilder.CreateIndex(
            name: "IX_Automations_AgentId",
            table: "Automations",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_ChatPendingActions_ChatSessionId_Status",
            table: "ChatPendingActions",
            columns: new[] { "ChatSessionId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_ChatPendingActions_OwnerUserId",
            table: "ChatPendingActions",
            column: "OwnerUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ChatSessionMessages_ChatSessionId",
            table: "ChatSessionMessages",
            column: "ChatSessionId");

        migrationBuilder.CreateIndex(
            name: "IX_ChatSessionParticipants_AgentId",
            table: "ChatSessionParticipants",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_ChatSessionParticipants_ChatSessionId_AgentId",
            table: "ChatSessionParticipants",
            columns: new[] { "ChatSessionId", "AgentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChatSessions_AgentId",
            table: "ChatSessions",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_ChatSessions_UserId_LastMessageAt",
            table: "ChatSessions",
            columns: new[] { "UserId", "LastMessageAt" });

        migrationBuilder.CreateIndex(
            name: "IX_EntityChanges_AuditLogId",
            table: "EntityChanges",
            column: "AuditLogId");

        migrationBuilder.CreateIndex(
            name: "IX_EntityChanges_TenantId_EntityTypeFullName_EntityId",
            table: "EntityChanges",
            columns: new[] { "TenantId", "EntityTypeFullName", "EntityId" });

        migrationBuilder.CreateIndex(
            name: "IX_EntityPropertyChanges_EntityChangeId",
            table: "EntityPropertyChanges",
            column: "EntityChangeId");

        migrationBuilder.CreateIndex(
            name: "IX_FeatureGroups_Name",
            table: "FeatureGroups",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Features_GroupName",
            table: "Features",
            column: "GroupName");

        migrationBuilder.CreateIndex(
            name: "IX_Features_Name",
            table: "Features",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FeatureValues_Name_ProviderName_ProviderKey",
            table: "FeatureValues",
            columns: new[] { "Name", "ProviderName", "ProviderKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LibraryAutomationCategories_Slug",
            table: "LibraryAutomationCategories",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LibraryAutomations_AgentId",
            table: "LibraryAutomations",
            column: "AgentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LibraryAutomations_CategoryId",
            table: "LibraryAutomations",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_LibraryAutomations_UserId",
            table: "LibraryAutomations",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_LinkUsers_SourceUserId_SourceTenantId_TargetUserId_TargetTe~",
            table: "LinkUsers",
            columns: new[] { "SourceUserId", "SourceTenantId", "TargetUserId", "TargetTenantId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NodeRegistrationTokens_TokenHash",
            table: "NodeRegistrationTokens",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictApplications_ClientId",
            table: "OpenIddictApplications",
            column: "ClientId");

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
            table: "OpenIddictAuthorizations",
            columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictScopes_Name",
            table: "OpenIddictScopes",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
            table: "OpenIddictTokens",
            columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictTokens_AuthorizationId",
            table: "OpenIddictTokens",
            column: "AuthorizationId");

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictTokens_ReferenceId",
            table: "OpenIddictTokens",
            column: "ReferenceId");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationUnitRoles_RoleId_OrganizationUnitId",
            table: "OrganizationUnitRoles",
            columns: new[] { "RoleId", "OrganizationUnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationUnits_Code",
            table: "OrganizationUnits",
            column: "Code");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationUnits_ParentId",
            table: "OrganizationUnits",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_PermissionGrants_TenantId_Name_ProviderName_ProviderKey",
            table: "PermissionGrants",
            columns: new[] { "TenantId", "Name", "ProviderName", "ProviderKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PermissionGroups_Name",
            table: "PermissionGroups",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Permissions_GroupName",
            table: "Permissions",
            column: "GroupName");

        migrationBuilder.CreateIndex(
            name: "IX_Permissions_ResourceName_Name",
            table: "Permissions",
            columns: new[] { "ResourceName", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResourcePermissionGrants_TenantId_Name_ResourceName_Resourc~",
            table: "ResourcePermissionGrants",
            columns: new[] { "TenantId", "Name", "ResourceName", "ResourceKey", "ProviderName", "ProviderKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RoleClaims_RoleId",
            table: "RoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_Roles_NormalizedName",
            table: "Roles",
            column: "NormalizedName");

        migrationBuilder.CreateIndex(
            name: "IX_SecurityLogs_TenantId_Action",
            table: "SecurityLogs",
            columns: new[] { "TenantId", "Action" });

        migrationBuilder.CreateIndex(
            name: "IX_SecurityLogs_TenantId_ApplicationName",
            table: "SecurityLogs",
            columns: new[] { "TenantId", "ApplicationName" });

        migrationBuilder.CreateIndex(
            name: "IX_SecurityLogs_TenantId_Identity",
            table: "SecurityLogs",
            columns: new[] { "TenantId", "Identity" });

        migrationBuilder.CreateIndex(
            name: "IX_SecurityLogs_TenantId_UserId",
            table: "SecurityLogs",
            columns: new[] { "TenantId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_Device",
            table: "Sessions",
            column: "Device");

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_SessionId",
            table: "Sessions",
            column: "SessionId");

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_TenantId_UserId",
            table: "Sessions",
            columns: new[] { "TenantId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_Settings_Name_ProviderName_ProviderKey",
            table: "Settings",
            columns: new[] { "Name", "ProviderName", "ProviderKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TokenUsages_UserId_Period",
            table: "TokenUsages",
            columns: new[] { "UserId", "Period" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserClaims_UserId",
            table: "UserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserLogins_LoginProvider_ProviderKey",
            table: "UserLogins",
            columns: new[] { "LoginProvider", "ProviderKey" });

        migrationBuilder.CreateIndex(
            name: "IX_UserOrganizationUnits_UserId_OrganizationUnitId",
            table: "UserOrganizationUnits",
            columns: new[] { "UserId", "OrganizationUnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_UserPasskeys_UserId",
            table: "UserPasskeys",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_RoleId_UserId",
            table: "UserRoles",
            columns: new[] { "RoleId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email");

        migrationBuilder.CreateIndex(
            name: "IX_Users_NormalizedEmail",
            table: "Users",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "IX_Users_NormalizedUserName",
            table: "Users",
            column: "NormalizedUserName");

        migrationBuilder.CreateIndex(
            name: "IX_Users_UserName",
            table: "Users",
            column: "UserName");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AgentApprovers");

        migrationBuilder.DropTable(
            name: "AgentKnowledges");

        migrationBuilder.DropTable(
            name: "AgentLogs");

        migrationBuilder.DropTable(
            name: "AgentMcpServers");

        migrationBuilder.DropTable(
            name: "AgentModelConfigs");

        migrationBuilder.DropTable(
            name: "AgentModelProviders");

        migrationBuilder.DropTable(
            name: "AgentPlugins");

        migrationBuilder.DropTable(
            name: "AgentShares");

        migrationBuilder.DropTable(
            name: "AgentSkillAttachments");

        migrationBuilder.DropTable(
            name: "AgentSkillFiles");

        migrationBuilder.DropTable(
            name: "AgentSkillProposals");

        migrationBuilder.DropTable(
            name: "AgentTasks");

        migrationBuilder.DropTable(
            name: "ApprovalTelegramMessages");

        migrationBuilder.DropTable(
            name: "AuditLogActions");

        migrationBuilder.DropTable(
            name: "AuditLogExcelFiles");

        migrationBuilder.DropTable(
            name: "Automations");

        migrationBuilder.DropTable(
            name: "ChatPendingActions");

        migrationBuilder.DropTable(
            name: "ChatSessionMessages");

        migrationBuilder.DropTable(
            name: "ChatSessionParticipants");

        migrationBuilder.DropTable(
            name: "ClaimTypes");

        migrationBuilder.DropTable(
            name: "EntityPropertyChanges");

        migrationBuilder.DropTable(
            name: "EventLogs");

        migrationBuilder.DropTable(
            name: "FeatureGroups");

        migrationBuilder.DropTable(
            name: "Features");

        migrationBuilder.DropTable(
            name: "FeatureValues");

        migrationBuilder.DropTable(
            name: "LibraryAutomations");

        migrationBuilder.DropTable(
            name: "LinkUsers");

        migrationBuilder.DropTable(
            name: "NodeRegistrationTokens");

        migrationBuilder.DropTable(
            name: "OpenIddictScopes");

        migrationBuilder.DropTable(
            name: "OpenIddictTokens");

        migrationBuilder.DropTable(
            name: "OrganizationUnitRoles");

        migrationBuilder.DropTable(
            name: "PermissionGrants");

        migrationBuilder.DropTable(
            name: "PermissionGroups");

        migrationBuilder.DropTable(
            name: "Permissions");

        migrationBuilder.DropTable(
            name: "ResourcePermissionGrants");

        migrationBuilder.DropTable(
            name: "RoleClaims");

        migrationBuilder.DropTable(
            name: "SecurityLogs");

        migrationBuilder.DropTable(
            name: "Sessions");

        migrationBuilder.DropTable(
            name: "Settings");

        migrationBuilder.DropTable(
            name: "TelegramApprovalBots");

        migrationBuilder.DropTable(
            name: "TokenUsages");

        migrationBuilder.DropTable(
            name: "UserClaims");

        migrationBuilder.DropTable(
            name: "UserDelegations");

        migrationBuilder.DropTable(
            name: "UserLogins");

        migrationBuilder.DropTable(
            name: "UserOrganizationUnits");

        migrationBuilder.DropTable(
            name: "UserPasskeys");

        migrationBuilder.DropTable(
            name: "UserPasswordHistories");

        migrationBuilder.DropTable(
            name: "UserRoles");

        migrationBuilder.DropTable(
            name: "UserTokens");

        migrationBuilder.DropTable(
            name: "AgentSkills");

        migrationBuilder.DropTable(
            name: "ApprovalRequests");

        migrationBuilder.DropTable(
            name: "ChatSessions");

        migrationBuilder.DropTable(
            name: "EntityChanges");

        migrationBuilder.DropTable(
            name: "LibraryAutomationCategories");

        migrationBuilder.DropTable(
            name: "OpenIddictAuthorizations");

        migrationBuilder.DropTable(
            name: "OrganizationUnits");

        migrationBuilder.DropTable(
            name: "Roles");

        migrationBuilder.DropTable(
            name: "Agents");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "OpenIddictApplications");

        migrationBuilder.DropTable(
            name: "Nodes");

        migrationBuilder.DropTable(
            name: "Users");
    }
}