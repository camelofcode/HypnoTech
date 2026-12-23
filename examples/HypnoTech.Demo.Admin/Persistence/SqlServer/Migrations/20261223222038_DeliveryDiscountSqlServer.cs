using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryDiscountSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryDiscount_Amount",
                table: "orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryDiscount_PromotionCode",
                table: "orders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryDiscount_PromotionId",
                table: "orders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryDiscount_PromotionName",
                table: "orders",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryDiscount_Amount",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "DeliveryDiscount_PromotionCode",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "DeliveryDiscount_PromotionId",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "DeliveryDiscount_PromotionName",
                table: "orders");
        }
    }
}
