using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261221181750_AddAutomationRunAgentTaskId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AgentTaskId",
            table: "AutomationRuns",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_AgentTaskId",
            table: "AutomationRuns",
            column: "AgentTaskId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AutomationRuns_AgentTaskId",
            table: "AutomationRuns");

        migrationBuilder.DropColumn(
            name: "AgentTaskId",
            table: "AutomationRuns");
    }
}