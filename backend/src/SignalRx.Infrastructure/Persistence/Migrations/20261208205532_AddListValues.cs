using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalRx.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208205532_AddListValues : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Columns",
            table: "Lists",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: """["Column 1"]""");

        migrationBuilder.AddColumn<string>(
            name: "Rows",
            table: "Lists",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "[]");

        // Lists from before this migration start with the columns that a new list of their type has.
        migrationBuilder.Sql("""UPDATE [Lists] SET [Columns] = N'["Column 1","Column 2"]' WHERE [Type] <> N'Dropdown'""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Columns",
            table: "Lists");

        migrationBuilder.DropColumn(
            name: "Rows",
            table: "Lists");
    }
}
