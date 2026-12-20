using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261220211605_ResourceShare : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ResourceShares",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ResourceType = table.Column<string>(type: "text", nullable: false),
                ResourceId = table.Column<Guid>(type: "uuid", nullable: false),
                GranteeType = table.Column<int>(type: "integer", nullable: false),
                GranteeId = table.Column<Guid>(type: "uuid", nullable: false),
                Capabilities = table.Column<int>(type: "integer", nullable: false),
                ExpiresAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceShares", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ResourceShares_ResourceType_ResourceId",
            table: "ResourceShares",
            columns: new[] { "ResourceType", "ResourceId" });

        migrationBuilder.CreateIndex(
            name: "IX_ResourceShares_ResourceType_ResourceId_GranteeType_GranteeId",
            table: "ResourceShares",
            columns: new[] { "ResourceType", "ResourceId", "GranteeType", "GranteeId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ResourceShares");
    }
}
