using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalRx.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208214323_AddPatterns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Patterns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Elements = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Delimiter = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                IsUnlocked = table.Column<bool>(type: "bit", nullable: false),
                RequiresUniqueness = table.Column<bool>(type: "bit", nullable: false),
                CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Patterns", x => x.Id);
                table.ForeignKey(
                    name: "FK_Patterns_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Patterns_Users_UpdatedById",
                    column: x => x.UpdatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Patterns_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Patterns_CreatedById",
            table: "Patterns",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Patterns_UpdatedById",
            table: "Patterns",
            column: "UpdatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Patterns_WorkspaceId_Name",
            table: "Patterns",
            columns: new[] { "WorkspaceId", "Name" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Patterns");
    }
}
