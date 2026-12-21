using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261221101433_AutomationOwnership : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AutomationRuns_Agents_AgentId",
            table: "AutomationRuns");

        migrationBuilder.DropForeignKey(
            name: "FK_Automations_Agents_AgentId",
            table: "Automations");

        migrationBuilder.DropIndex(
            name: "IX_Automations_AgentId",
            table: "Automations");

        migrationBuilder.DropIndex(
            name: "IX_AutomationRuns_AgentId",
            table: "AutomationRuns");

        migrationBuilder.DropColumn(
            name: "AgentId",
            table: "AutomationRuns");

        // Ownership moved from the agent to the user, so old automations are dropped instead of migrated.
        migrationBuilder.Sql("""DELETE FROM "Automations";""");

        migrationBuilder.DropColumn(
            name: "AgentId",
            table: "Automations");

        migrationBuilder.AddColumn<Guid>(
            name: "UserId",
            table: "Automations",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AlterColumn<string>(
            name: "TargetAgentName",
            table: "AutomationStepRuns",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(256)",
            oldMaxLength: 256);

        migrationBuilder.AlterColumn<Guid>(
            name: "TargetAgentId",
            table: "AutomationStepRuns",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "UserId",
            table: "Automations");

        migrationBuilder.AddColumn<Guid>(
            name: "AgentId",
            table: "Automations",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AlterColumn<string>(
            name: "TargetAgentName",
            table: "AutomationStepRuns",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(256)",
            oldMaxLength: 256,
            oldNullable: true);

        migrationBuilder.AlterColumn<Guid>(
            name: "TargetAgentId",
            table: "AutomationStepRuns",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "AgentId",
            table: "AutomationRuns",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateIndex(
            name: "IX_Automations_AgentId",
            table: "Automations",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_AgentId",
            table: "AutomationRuns",
            column: "AgentId");

        migrationBuilder.AddForeignKey(
            name: "FK_AutomationRuns_Agents_AgentId",
            table: "AutomationRuns",
            column: "AgentId",
            principalTable: "Agents",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Automations_Agents_AgentId",
            table: "Automations",
            column: "AgentId",
            principalTable: "Agents",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}