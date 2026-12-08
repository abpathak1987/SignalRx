using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalRx.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208060633_AddClientSso : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Users_Email",
            table: "Users");

        migrationBuilder.DropIndex(
            name: "IX_Users_WorkspaceId",
            table: "Users");

        migrationBuilder.AddColumn<string>(
            name: "Slug",
            table: "Workspaces",
            type: "nvarchar(63)",
            maxLength: 63,
            nullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "PasswordHash",
            table: "Users",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(500)",
            oldMaxLength: 500);

        migrationBuilder.AddColumn<string>(
            name: "SsoIssuer",
            table: "Users",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true,
            collation: "Latin1_General_100_BIN2");

        migrationBuilder.AddColumn<string>(
            name: "SsoSubject",
            table: "Users",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true,
            collation: "Latin1_General_100_BIN2");

        migrationBuilder.CreateIndex(
            name: "IX_Workspaces_Slug",
            table: "Workspaces",
            column: "Slug",
            unique: true,
            filter: "[Slug] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true,
            filter: "[PasswordHash] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Users_WorkspaceId_SsoIssuer_SsoSubject",
            table: "Users",
            columns: new[] { "WorkspaceId", "SsoIssuer", "SsoSubject" },
            unique: true,
            filter: "[SsoSubject] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Workspaces_Slug",
            table: "Workspaces");

        migrationBuilder.DropIndex(
            name: "IX_Users_Email",
            table: "Users");

        migrationBuilder.DropIndex(
            name: "IX_Users_WorkspaceId_SsoIssuer_SsoSubject",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "Slug",
            table: "Workspaces");

        migrationBuilder.DropColumn(
            name: "SsoIssuer",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "SsoSubject",
            table: "Users");

        migrationBuilder.AlterColumn<string>(
            name: "PasswordHash",
            table: "Users",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(500)",
            oldMaxLength: 500,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_WorkspaceId",
            table: "Users",
            column: "WorkspaceId");
    }
}
