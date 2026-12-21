using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261221105244_RemoveFileWatchAutomationFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IncludeSubdirectories",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "WatchChangeTypes",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "WatchFilter",
            table: "Automations");

        migrationBuilder.DropColumn(
            name: "WatchPath",
            table: "Automations");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IncludeSubdirectories",
            table: "Automations",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "WatchChangeTypes",
            table: "Automations",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "WatchFilter",
            table: "Automations",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "WatchPath",
            table: "Automations",
            type: "text",
            nullable: true);
    }
}
