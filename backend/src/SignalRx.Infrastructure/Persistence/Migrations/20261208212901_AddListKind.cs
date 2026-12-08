using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalRx.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208212901_AddListKind : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Lists_WorkspaceId_Name",
            table: "Lists");

        migrationBuilder.AddColumn<string>(
            name: "Kind",
            table: "Lists",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Standard");

        migrationBuilder.CreateIndex(
            name: "IX_Lists_WorkspaceId_Kind_Name",
            table: "Lists",
            columns: new[] { "WorkspaceId", "Kind", "Name" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Lists_WorkspaceId_Kind_Name",
            table: "Lists");

        migrationBuilder.DropColumn(
            name: "Kind",
            table: "Lists");

        migrationBuilder.CreateIndex(
            name: "IX_Lists_WorkspaceId_Name",
            table: "Lists",
            columns: new[] { "WorkspaceId", "Name" },
            unique: true);
    }
}
