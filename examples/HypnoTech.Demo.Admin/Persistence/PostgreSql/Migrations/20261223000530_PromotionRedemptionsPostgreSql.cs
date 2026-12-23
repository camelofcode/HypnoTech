using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class PromotionRedemptionsPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RedeemedUses",
                table: "promotions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ReservedUses",
                table: "promotions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PromotionReservationId",
                table: "orders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "promotions_Reservations",
                columns: table => new
                {
                    ReservationId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PromotionId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotions_Reservations", x => new { x.ReservationId, x.PromotionId });
                    table.ForeignKey(
                        name: "FK_promotions_Reservations_promotions_PromotionId",
                        column: x => x.PromotionId,
                        principalTable: "promotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_promotions_Reservations_PromotionId",
                table: "promotions_Reservations",
                column: "PromotionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "promotions_Reservations");

            migrationBuilder.DropColumn(
                name: "RedeemedUses",
                table: "promotions");

            migrationBuilder.DropColumn(
                name: "ReservedUses",
                table: "promotions");

            migrationBuilder.DropColumn(
                name: "PromotionReservationId",
                table: "orders");
        }
    }
}
