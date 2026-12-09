using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaymentService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class testdbmig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
        }
    }
}
