using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222183452_ApprovalChannelAccounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ApprovalChannelSettings");

        migrationBuilder.DropIndex(
            name: "IX_ApprovalNotifications_ApprovalRequestId_Channel_RecipientId",
            table: "ApprovalNotifications");

        migrationBuilder.AddColumn<string>(
            name: "AccountId",
            table: "ApprovalNotifications",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalNotifications_ApprovalRequestId_Channel_AccountId_R~",
            table: "ApprovalNotifications",
            columns: new[] { "ApprovalRequestId", "Channel", "AccountId", "RecipientId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ApprovalNotifications_ApprovalRequestId_Channel_AccountId_R~",
            table: "ApprovalNotifications");

        migrationBuilder.DropColumn(
            name: "AccountId",
            table: "ApprovalNotifications");

        migrationBuilder.CreateTable(
            name: "ApprovalChannelSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                EncryptedValue = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalChannelSettings", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalNotifications_ApprovalRequestId_Channel_RecipientId",
            table: "ApprovalNotifications",
            columns: new[] { "ApprovalRequestId", "Channel", "RecipientId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalChannelSettings_Channel_Name",
            table: "ApprovalChannelSettings",
            columns: new[] { "Channel", "Name" },
            unique: true);
    }
}
