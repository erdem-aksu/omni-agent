using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261221080105_AutomationRuns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameTable(
            name: "AutomationRuns",
            newName: "AgentRuns");

        migrationBuilder.RenameIndex(
            name: "IX_AutomationRuns_AgentId_Status",
            newName: "IX_AgentRuns_AgentId_Status",
            table: "AgentRuns");

        migrationBuilder.RenameIndex(
            name: "IX_AutomationRuns_AutomationId_StartTime",
            newName: "IX_AgentRuns_AutomationId_StartTime",
            table: "AgentRuns");

        migrationBuilder.RenameIndex(
            name: "IX_AutomationRuns_StartTime",
            newName: "IX_AgentRuns_StartTime",
            table: "AgentRuns");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentRuns" RENAME CONSTRAINT "PK_AutomationRuns" TO "PK_AgentRuns";""");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentRuns" RENAME CONSTRAINT "FK_AutomationRuns_Agents_AgentId" TO "FK_AgentRuns_Agents_AgentId";""");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentRuns" RENAME CONSTRAINT "FK_AutomationRuns_Automations_AutomationId" TO "FK_AgentRuns_Automations_AutomationId";""");

        migrationBuilder.RenameTable(
            name: "AutomationStepRuns",
            newName: "AgentStepRuns");

        migrationBuilder.RenameColumn(
            name: "AutomationRunId",
            table: "AgentStepRuns",
            newName: "AgentRunId");

        migrationBuilder.RenameIndex(
            name: "IX_AutomationStepRuns_AutomationRunId_Order",
            newName: "IX_AgentStepRuns_AgentRunId_Order",
            table: "AgentStepRuns");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentStepRuns" RENAME CONSTRAINT "PK_AutomationStepRuns" TO "PK_AgentStepRuns";""");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentStepRuns" RENAME CONSTRAINT "FK_AutomationStepRuns_AutomationRuns_AutomationRunId" TO "FK_AgentStepRuns_AgentRuns_AgentRunId";""");

        migrationBuilder.RenameColumn(
            name: "AutomationStepRunId",
            table: "AutomationToolCalls",
            newName: "AgentStepRunId");

        migrationBuilder.RenameIndex(
            name: "IX_AutomationToolCalls_AutomationStepRunId",
            newName: "IX_AutomationToolCalls_AgentStepRunId",
            table: "AutomationToolCalls");

        migrationBuilder.Sql(
            """ALTER TABLE "AutomationToolCalls" RENAME CONSTRAINT "FK_AutomationToolCalls_AutomationStepRuns_AutomationStepRunId" TO "FK_AutomationToolCalls_AgentStepRuns_AgentStepRunId";""");

        migrationBuilder.CreateTable(
            name: "AutomationRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AutomationId = table.Column<Guid>(type: "uuid", nullable: false),
                AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                ParentRunId = table.Column<Guid>(type: "uuid", nullable: true),
                AutomationName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TriggerType = table.Column<int>(type: "integer", nullable: false),
                TriggerEventName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                TriggerEventData = table.Column<string>(type: "text", nullable: false),
                TriggerParameters = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: true),
                DeadlineUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TokensUsed = table.Column<long>(type: "bigint", nullable: true),
                ModelRequestCount = table.Column<int>(type: "integer", nullable: false),
                ToolCallCount = table.Column<int>(type: "integer", nullable: false),
                MaxTokens = table.Column<long>(type: "bigint", nullable: true),
                MaxToolCalls = table.Column<int>(type: "integer", nullable: true),
                MaxModelRequestsPerStep = table.Column<int>(type: "integer", nullable: true),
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
                TargetAgentId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetAgentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                AgentRunId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Step = table.Column<string>(type: "text", nullable: false),
                Result = table.Column<string>(type: "text", nullable: true),
                ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                AttemptCount = table.Column<int>(type: "integer", nullable: false),
                NextAttemptTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                EndTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: true),
                TimeoutSeconds = table.Column<int>(type: "integer", nullable: true),
                IsCompensation = table.Column<bool>(type: "boolean", nullable: false)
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

        migrationBuilder.CreateIndex(
            name: "IX_Automations_IsActive_NextExecution",
            table: "Automations",
            columns: new[] { "IsActive", "NextExecution" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_AgentId",
            table: "AutomationRuns",
            column: "AgentId");

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_AutomationId_StartTime",
            table: "AutomationRuns",
            columns: new[] { "AutomationId", "StartTime" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_ParentRunId",
            table: "AutomationRuns",
            column: "ParentRunId");

        migrationBuilder.CreateIndex(
            name: "IX_AutomationRuns_Status_DeadlineUtc",
            table: "AutomationRuns",
            columns: new[] { "Status", "DeadlineUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationStepRuns_AgentRunId",
            table: "AutomationStepRuns",
            column: "AgentRunId");

        migrationBuilder.CreateIndex(
            name: "IX_AutomationStepRuns_AutomationRunId",
            table: "AutomationStepRuns",
            column: "AutomationRunId");

        migrationBuilder.CreateIndex(
            name: "IX_AutomationStepRuns_Status_NextAttemptTime_AutomationRunId",
            table: "AutomationStepRuns",
            columns: new[] { "Status", "NextAttemptTime", "AutomationRunId" });

        migrationBuilder.CreateIndex(
            name: "IX_AutomationStepRuns_TargetAgentId_Status",
            table: "AutomationStepRuns",
            columns: new[] { "TargetAgentId", "Status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Automations_IsActive_NextExecution",
            table: "Automations");

        migrationBuilder.DropTable(
            name: "AutomationStepRuns");

        migrationBuilder.DropTable(
            name: "AutomationRuns");

        migrationBuilder.Sql(
            """ALTER TABLE "AutomationToolCalls" RENAME CONSTRAINT "FK_AutomationToolCalls_AgentStepRuns_AgentStepRunId" TO "FK_AutomationToolCalls_AutomationStepRuns_AutomationStepRunId";""");

        migrationBuilder.RenameIndex(
            name: "IX_AutomationToolCalls_AgentStepRunId",
            newName: "IX_AutomationToolCalls_AutomationStepRunId",
            table: "AutomationToolCalls");

        migrationBuilder.RenameColumn(
            name: "AgentStepRunId",
            table: "AutomationToolCalls",
            newName: "AutomationStepRunId");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentStepRuns" RENAME CONSTRAINT "FK_AgentStepRuns_AgentRuns_AgentRunId" TO "FK_AutomationStepRuns_AutomationRuns_AutomationRunId";""");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentStepRuns" RENAME CONSTRAINT "PK_AgentStepRuns" TO "PK_AutomationStepRuns";""");

        migrationBuilder.RenameIndex(
            name: "IX_AgentStepRuns_AgentRunId_Order",
            newName: "IX_AutomationStepRuns_AutomationRunId_Order",
            table: "AgentStepRuns");

        migrationBuilder.RenameColumn(
            name: "AgentRunId",
            table: "AgentStepRuns",
            newName: "AutomationRunId");

        migrationBuilder.RenameTable(
            name: "AgentStepRuns",
            newName: "AutomationStepRuns");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentRuns" RENAME CONSTRAINT "FK_AgentRuns_Automations_AutomationId" TO "FK_AutomationRuns_Automations_AutomationId";""");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentRuns" RENAME CONSTRAINT "FK_AgentRuns_Agents_AgentId" TO "FK_AutomationRuns_Agents_AgentId";""");

        migrationBuilder.Sql(
            """ALTER TABLE "AgentRuns" RENAME CONSTRAINT "PK_AgentRuns" TO "PK_AutomationRuns";""");

        migrationBuilder.RenameIndex(
            name: "IX_AgentRuns_AgentId_Status",
            newName: "IX_AutomationRuns_AgentId_Status",
            table: "AgentRuns");

        migrationBuilder.RenameIndex(
            name: "IX_AgentRuns_AutomationId_StartTime",
            newName: "IX_AutomationRuns_AutomationId_StartTime",
            table: "AgentRuns");

        migrationBuilder.RenameIndex(
            name: "IX_AgentRuns_StartTime",
            newName: "IX_AutomationRuns_StartTime",
            table: "AgentRuns");

        migrationBuilder.RenameTable(
            name: "AgentRuns",
            newName: "AutomationRuns");
    }
}