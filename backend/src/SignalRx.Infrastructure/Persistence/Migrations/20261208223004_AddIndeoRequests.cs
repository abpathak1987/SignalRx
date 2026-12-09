using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalRx.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208223004_AddIndeoRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IndeoRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AskedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                Question = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Answer = table.Column<string>(type: "nvarchar(max)", nullable: true),
                DraftedList = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                InputTokens = table.Column<long>(type: "bigint", nullable: false),
                OutputTokens = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IndeoRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_IndeoRequests_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_IndeoRequests_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IndeoRequests_UserId",
            table: "IndeoRequests",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_IndeoRequests_WorkspaceId_AskedAt",
            table: "IndeoRequests",
            columns: new[] { "WorkspaceId", "AskedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IndeoRequests");
    }
}
