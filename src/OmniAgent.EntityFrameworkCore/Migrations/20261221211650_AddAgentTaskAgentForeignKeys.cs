using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261221211650_AddAgentTaskAgentForeignKeys : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_AgentTasks_FromAgentId",
            table: "AgentTasks",
            column: "FromAgentId");

        migrationBuilder.AddForeignKey(
            name: "FK_AgentTasks_Agents_FromAgentId",
            table: "AgentTasks",
            column: "FromAgentId",
            principalTable: "Agents",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AgentTasks_Agents_ToAgentId",
            table: "AgentTasks",
            column: "ToAgentId",
            principalTable: "Agents",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AgentTasks_Agents_FromAgentId",
            table: "AgentTasks");

        migrationBuilder.DropForeignKey(
            name: "FK_AgentTasks_Agents_ToAgentId",
            table: "AgentTasks");

        migrationBuilder.DropIndex(
            name: "IX_AgentTasks_FromAgentId",
            table: "AgentTasks");
    }
}
