using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222155055_AddAgentTaskEventName : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "EventName",
            table: "AgentTasks",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "AgentTaskReceived");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EventName",
            table: "AgentTasks");
    }
}
