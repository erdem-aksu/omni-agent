using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222153347_AddRunTemplateKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TemplateKey",
            table: "AutomationRuns",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        // Only built-in runs have no automation (deleting an automation deletes its runs), and the built-in
        // templates were told apart by chat session and by the name the synthetic automation was given.
        migrationBuilder.Sql(
            """
            UPDATE "AutomationRuns"
            SET "TemplateKey" = CASE
                WHEN "ChatSessionId" IS NOT NULL THEN 'chat'
                WHEN "AutomationName" = 'Agent task' THEN 'agent-task'
                WHEN "AutomationName" = 'Agent message' THEN 'agent-message'
            END
            WHERE "AutomationId" IS NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TemplateKey",
            table: "AutomationRuns");
    }
}
