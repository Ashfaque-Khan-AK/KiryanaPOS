using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KiryanaPOS.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddReversalReportingAndTransfers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "InvoiceDiscountSharePaisa",
            table: "SaleItems",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);
        migrationBuilder.AddColumn<long>(
            name: "NetRevenuePaisa",
            table: "SaleItems",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);
        migrationBuilder.AddColumn<long>(
            name: "InvoiceDiscountSharePaisa",
            table: "SaleReturnItems",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);
        migrationBuilder.AddColumn<long>(
            name: "NetRevenuePaisa",
            table: "SaleReturnItems",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);

        // Legacy rows predate stored invoice-discount allocation. Their net revenue is the
        // line net amount because no historical invoice-discount share can be reconstructed.
        migrationBuilder.Sql("UPDATE \"SaleItems\" SET \"NetRevenuePaisa\" = \"NetAmountPaisa\" WHERE \"NetRevenuePaisa\" = 0;");
        migrationBuilder.Sql("UPDATE \"SaleReturnItems\" SET \"NetRevenuePaisa\" = \"NetAmountPaisa\" WHERE \"NetRevenuePaisa\" = 0;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "InvoiceDiscountSharePaisa", table: "SaleItems");
        migrationBuilder.DropColumn(name: "NetRevenuePaisa", table: "SaleItems");
        migrationBuilder.DropColumn(name: "InvoiceDiscountSharePaisa", table: "SaleReturnItems");
        migrationBuilder.DropColumn(name: "NetRevenuePaisa", table: "SaleReturnItems");
    }
}
