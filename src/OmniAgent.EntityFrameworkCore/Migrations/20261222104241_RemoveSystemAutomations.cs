using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222104241_RemoveSystemAutomations : Migration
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
              AND NOT "IsDeleted";
            """);

        migrationBuilder.DropColumn(
            name: "IsSystem",
            table: "Automations");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsSystem",
            table: "Automations",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }
}
