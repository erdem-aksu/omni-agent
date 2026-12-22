using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261222093733_AddChatSessionSummary : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "SummarizedUntil",
            table: "ChatSessions",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Summary",
            table: "ChatSessions",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SummarizedUntil",
            table: "ChatSessions");

        migrationBuilder.DropColumn(
            name: "Summary",
            table: "ChatSessions");
    }
}
