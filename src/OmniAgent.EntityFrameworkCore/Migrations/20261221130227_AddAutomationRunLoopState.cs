using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261221130227_AddAutomationRunLoopState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "LoopState",
            table: "AutomationRuns",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LoopState",
            table: "AutomationRuns");
    }
}
