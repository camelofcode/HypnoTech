using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class OrderDiscountsPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PromotionCode",
                table: "orders_Items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionId",
                table: "orders_Items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionName",
                table: "orders_Items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitDiscount",
                table: "orders_Items",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PromotionCode",
                table: "orders_Items");

            migrationBuilder.DropColumn(
                name: "PromotionId",
                table: "orders_Items");

            migrationBuilder.DropColumn(
                name: "PromotionName",
                table: "orders_Items");

            migrationBuilder.DropColumn(
                name: "UnitDiscount",
                table: "orders_Items");
        }
    }
}
