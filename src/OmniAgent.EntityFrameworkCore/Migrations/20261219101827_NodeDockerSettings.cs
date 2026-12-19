using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniAgent.Migrations;

/// <inheritdoc />
public partial class _20261219101827_NodeDockerSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ApiEndpoint",
            table: "Nodes",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ContainerImage",
            table: "Nodes",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DockerNetwork",
            table: "Nodes",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistryPassword",
            table: "Nodes",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistryServerAddress",
            table: "Nodes",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistryUsername",
            table: "Nodes",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "WebEndpoint",
            table: "Nodes",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ApiEndpoint",
            table: "Nodes");

        migrationBuilder.DropColumn(
            name: "ContainerImage",
            table: "Nodes");

        migrationBuilder.DropColumn(
            name: "DockerNetwork",
            table: "Nodes");

        migrationBuilder.DropColumn(
            name: "RegistryPassword",
            table: "Nodes");

        migrationBuilder.DropColumn(
            name: "RegistryServerAddress",
            table: "Nodes");

        migrationBuilder.DropColumn(
            name: "RegistryUsername",
            table: "Nodes");

        migrationBuilder.DropColumn(
            name: "WebEndpoint",
            table: "Nodes");
    }
}
