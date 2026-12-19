using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261219183334_AutomationRunsAndPolicies : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "RetryCount",
            table: "Automations");

        migrationBuilder.AddColumn<int>(
            name: "WatchChangeTypes",
            table: "Automations",
            type: "integer",
            nullable: false,
            defaultValue: 15);

        migrationBuilder.AddColumn<int>(
            name: "MaxConsecutiveFailures",
            table: "Automations",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MaxModelRequestsPerStep",
            table: "Automations",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "MaxTokens",
            table: "Automations",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MaxToolCalls",
            table: "Automations",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "FailedAttempts",
            table: "Agents",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "ToolPolicies",
            table: "Agents",
            type: "text",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.CreateTable(
            name: "AutomationRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                AutomationId = table.Column<Guid>(type: "uuid", nullable: false),
                AutomationName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TriggerType = table.Column<int>(type: "integer", nullable: false),
                TriggerEventName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                TriggerEventData = table.Column<string>(type: "text", nullable: false),
                TriggerParameters = table.Column<string>(type: "text", nullable: false),
                StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TokensUsed = table.Column<long>(type: "bigint", nullable: true),
                ModelRequestCount = table.Column<int>(type: "integer", nullable: false),
                ToolCallCount = table.Column<int>(type: "integer", nullable: false),
                IsDryRun = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationRuns", x => x.Id);
                table.ForeignKey(
                    name: "FK_AutomationRuns_Agents_AgentId",
                    column: x => x.AgentId,
                    principalTable: "Agents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AutomationRuns_Automations_AutomationId",
                    column: x => x.AutomationId,
                    principalTable: "Automations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AutomationStepRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AutomationRunId = table.Column<Guid>(type: "uuid", nullable: false),
                Order = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                EndTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: true),
                ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                RetryCount = table.Column<int>(type: "integer", nullable: false),
                SideEffectCompleted = table.Column<bool>(type: "boolean", nullable: false),
                OutputSummary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationStepRuns", x => x.Id);
                table.ForeignKey(
                    name: "FK_AutomationStepRuns_AutomationRuns_AutomationRunId",
                    column: x => x.AutomationRunId,
                    principalTable: "AutomationRuns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AutomationToolCalls",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AutomationStepRunId = table.Column<Guid>(type: "uuid", nullable: false),
                PluginName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                FunctionName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                Success = table.Column<bool>(type: "boolean", nullable: false),
                ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ArgumentsSummary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ResultSummary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Decision = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AutomationToolCalls", x => x.Id);
                table.ForeignKey(
                    name: "FK_AutomationToolCalls_AutomationStepRuns_AutomationStepRunId",
                    column: x => x.AutomationStepRunId,
                    principalTable: "AutomationStepRuns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_AgentId_Status",
            table: "AutomationRuns",
            columns: new[] { "AgentId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_AutomationId_StartTime",
            table: "AutomationRuns",
            columns: new[] { "AutomationId", "StartTime" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_StartTime",
            table: "AutomationRuns",
            column: "StartTime");

        migrationBuilder.CreateIndex(
            name: "IX_AutomationStepRuns_AutomationRunId_Order",
            table: "AutomationStepRuns",
            columns: new[] { "AutomationRunId", "Order" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationToolCalls_AutomationStepRunId",
            table: "AutomationToolCalls",
            column: "AutomationStepRunId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AutomationToolCalls");

        migrationBuilder.DropTable(
            name: "AutomationStepRuns");

        migrationBuilder.DropTable(
            name: "AutomationRuns");

        migrationBuilder.DropColumn(
            name: "MaxConsecutiveFailures",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "MaxModelRequestsPerStep",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "MaxTokens",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "MaxToolCalls",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "FailedAttempts",
            table: "Agents");

        migrationBuilder.DropColumn(
            name: "ToolPolicies",
            table: "Agents");

        migrationBuilder.DropColumn(
            name: "WatchChangeTypes",
            table: "Automations");

        migrationBuilder.AddColumn<int>(
            name: "RetryCount",
            table: "Automations",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }
}
