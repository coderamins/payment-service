using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaymentService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CreateMoneyValueObject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "AmountInRials",
                table: "PaymentTransaction",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.CreateIndex(
                name: "UX_PaymentTransaction_Provider_SaleRef",
                table: "PaymentTransaction",
                columns: new[] { "GatewayProviderId", "GatewaySaleReferenceId" },
                unique: true,
                filter: "[GatewaySaleReferenceId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PaymentTransaction_Provider_SaleRef",
                table: "PaymentTransaction");

            migrationBuilder.AlterColumn<decimal>(
                name: "AmountInRials",
                table: "PaymentTransaction",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");
        }
    }
}
