using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261218125541_ToolApprovals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ChatSessionId",
            table: "ApprovalRequests",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ApprovalMode",
            table: "AgentMcpServers",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRequests_ChatSessionId_Status",
            table: "ApprovalRequests",
            columns: new[] { "ChatSessionId", "Status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ApprovalRequests_ChatSessionId_Status",
            table: "ApprovalRequests");

        migrationBuilder.DropColumn(
            name: "ChatSessionId",
            table: "ApprovalRequests");

        migrationBuilder.DropColumn(
            name: "ApprovalMode",
            table: "AgentMcpServers");
    }
}
