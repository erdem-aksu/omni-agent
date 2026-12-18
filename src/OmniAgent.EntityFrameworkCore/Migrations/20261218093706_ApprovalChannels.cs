using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261218093706_ApprovalChannels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ApprovalChannelSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                EncryptedValue = table.Column<string>(type: "text", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalChannelSettings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalNotifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApprovalRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                RecipientId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                NonceHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ExternalMessageId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalNotifications", x => x.Id);
                table.ForeignKey(
                    name: "FK_ApprovalNotifications_ApprovalRequests_ApprovalRequestId",
                    column: x => x.ApprovalRequestId,
                    principalTable: "ApprovalRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddColumn<string>(
            name: "Channel",
            table: "AgentApprovers",
            type: "character varying(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "RecipientId",
            table: "AgentApprovers",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "UserId",
            table: "AgentApprovers",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql(
            """
            UPDATE "AgentApprovers"
            SET "Channel" = 'Telegram',
                "UserId" = CAST("TelegramUserId" AS text),
                "RecipientId" = CAST("TelegramChatId" AS text);

            INSERT INTO "ApprovalNotifications"
                ("Id", "ApprovalRequestId", "AgentId", "Channel", "RecipientId", "NonceHash", "ExternalMessageId", "CreationTime", "CreatorId")
            SELECT "Id", "ApprovalRequestId", "AgentId", 'Telegram', CAST("ChatId" AS text), "NonceHash", CAST("MessageId" AS text), "CreationTime", "CreatorId"
            FROM "ApprovalTelegramMessages";

            INSERT INTO "ApprovalChannelSettings" ("Id", "Channel", "Name", "EncryptedValue", "CreationTime", "CreatorId")
            SELECT "Id", 'Telegram', 'BotToken', "EncryptedToken", "CreationTime", "CreatorId"
            FROM "TelegramApprovalBots";
            """);

        migrationBuilder.DropTable(
            name: "ApprovalTelegramMessages");

        migrationBuilder.DropTable(
            name: "TelegramApprovalBots");

        migrationBuilder.DropIndex(
            name: "IX_AgentApprovers_AgentId_TelegramUserId_TelegramChatId",
            table: "AgentApprovers");

        migrationBuilder.DropColumn(
            name: "TelegramChatId",
            table: "AgentApprovers");

        migrationBuilder.DropColumn(
            name: "TelegramUserId",
            table: "AgentApprovers");

        migrationBuilder.CreateIndex(
            name: "IX_AgentApprovers_AgentId_Channel_UserId_RecipientId",
            table: "AgentApprovers",
            columns: new[] { "AgentId", "Channel", "UserId", "RecipientId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalChannelSettings_Channel_Name",
            table: "ApprovalChannelSettings",
            columns: new[] { "Channel", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalNotifications_ApprovalRequestId_Channel_RecipientId",
            table: "ApprovalNotifications",
            columns: new[] { "ApprovalRequestId", "Channel", "RecipientId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalNotifications_NonceHash",
            table: "ApprovalNotifications",
            column: "NonceHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ApprovalTelegramMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                ApprovalRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                ChatId = table.Column<long>(type: "bigint", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                MessageId = table.Column<int>(type: "integer", nullable: true),
                NonceHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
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
            name: "TelegramApprovalBots",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                EncryptedToken = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramApprovalBots", x => x.Id);
            });

        migrationBuilder.DropIndex(
            name: "IX_AgentApprovers_AgentId_Channel_UserId_RecipientId",
            table: "AgentApprovers");

        migrationBuilder.AddColumn<long>(
            name: "TelegramChatId",
            table: "AgentApprovers",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<long>(
            name: "TelegramUserId",
            table: "AgentApprovers",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.Sql(
            """
            DELETE FROM "AgentApprovers" WHERE "Channel" <> 'Telegram';

            UPDATE "AgentApprovers"
            SET "TelegramUserId" = CAST("UserId" AS bigint),
                "TelegramChatId" = CAST("RecipientId" AS bigint);

            INSERT INTO "ApprovalTelegramMessages"
                ("Id", "AgentId", "ApprovalRequestId", "ChatId", "CreationTime", "CreatorId", "MessageId", "NonceHash")
            SELECT "Id", "AgentId", "ApprovalRequestId", CAST("RecipientId" AS bigint), "CreationTime", "CreatorId", CAST("ExternalMessageId" AS integer), "NonceHash"
            FROM "ApprovalNotifications"
            WHERE "Channel" = 'Telegram';

            INSERT INTO "TelegramApprovalBots" ("Id", "CreationTime", "CreatorId", "EncryptedToken")
            SELECT "Id", "CreationTime", "CreatorId", "EncryptedValue"
            FROM "ApprovalChannelSettings"
            WHERE "Channel" = 'Telegram' AND "Name" = 'BotToken';
            """);

        migrationBuilder.DropTable(
            name: "ApprovalChannelSettings");

        migrationBuilder.DropTable(
            name: "ApprovalNotifications");

        migrationBuilder.DropColumn(
            name: "Channel",
            table: "AgentApprovers");

        migrationBuilder.DropColumn(
            name: "RecipientId",
            table: "AgentApprovers");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "AgentApprovers");

        migrationBuilder.CreateIndex(
            name: "IX_AgentApprovers_AgentId_TelegramUserId_TelegramChatId",
            table: "AgentApprovers",
            columns: new[] { "AgentId", "TelegramUserId", "TelegramChatId" },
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
    }
}