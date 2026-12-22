using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222101744_RemoveDefaultAgentAutomations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Soft deleted rather than removed so the run history that references them stays intact.
        migrationBuilder.Sql(
            """
            UPDATE "Automations"
            SET "IsDeleted" = TRUE,
                "DeletionTime" = (now() AT TIME ZONE 'utc')
            WHERE "IsSystem"
              AND NOT "IsDeleted"
              AND "Type" = 2
              AND "TriggerEventName" IN ('AgentTaskReceived', 'AgentMessageReceived');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
