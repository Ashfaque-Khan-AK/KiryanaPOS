using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KiryanaPOS.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCashierDiscountLimit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MaximumDiscountPercent",
            table: "Users",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
        migrationBuilder.AddCheckConstraint(
            name: "CK_Users_MaximumDiscountPercent",
            table: "Users",
            sql: "\"MaximumDiscountPercent\" BETWEEN 0 AND 100");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "CK_Users_MaximumDiscountPercent", table: "Users");
        migrationBuilder.DropColumn(name: "MaximumDiscountPercent", table: "Users");
    }
}
