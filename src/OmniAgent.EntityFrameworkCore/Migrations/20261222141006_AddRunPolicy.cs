using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222141006_AddRunPolicy : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CapacityPolicy",
            table: "AutomationRuns",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "OrderingKey",
            table: "AutomationRuns",
            type: "text",
            nullable: true);

        // Chat runs were the only runs that skipped the automation capacity and were ordered per chat session,
        // so they keep both. The key is the session id in the same text form as Guid.ToString().
        migrationBuilder.Sql(
            """
            UPDATE "AutomationRuns"
            SET "CapacityPolicy" = 1,
                "OrderingKey" = "ChatSessionId"::text
            WHERE "ChatSessionId" IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CapacityPolicy",
            table: "AutomationRuns");

        migrationBuilder.DropColumn(
            name: "OrderingKey",
            table: "AutomationRuns");
    }
}
