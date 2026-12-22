using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class PromotionsSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "promotions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MinimumSpend = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RequiredQuantity = table.Column<int>(type: "int", nullable: false),
                    RewardQuantity = table.Column<int>(type: "int", nullable: false),
                    DiscountType = table.Column<int>(type: "int", nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MaximumUsesPerOrder = table.Column<int>(type: "int", nullable: true),
                    MaximumTotalUses = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "promotions_QualifyingProducts",
                columns: table => new
                {
                    PersistenceId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WholeShop = table.Column<bool>(type: "bit", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SubCategory = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FormatId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MerchId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OptionId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PromotionId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotions_QualifyingProducts", x => x.PersistenceId);
                    table.ForeignKey(
                        name: "FK_promotions_QualifyingProducts_promotions_PromotionId",
                        column: x => x.PromotionId,
                        principalTable: "promotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "promotions_RewardProducts",
                columns: table => new
                {
                    PersistenceId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WholeShop = table.Column<bool>(type: "bit", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SubCategory = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FormatId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MerchId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OptionId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PromotionId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotions_RewardProducts", x => x.PersistenceId);
                    table.ForeignKey(
                        name: "FK_promotions_RewardProducts_promotions_PromotionId",
                        column: x => x.PromotionId,
                        principalTable: "promotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_promotions_QualifyingProducts_PromotionId",
                table: "promotions_QualifyingProducts",
                column: "PromotionId");

            migrationBuilder.CreateIndex(
                name: "IX_promotions_RewardProducts_PromotionId",
                table: "promotions_RewardProducts",
                column: "PromotionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "promotions_QualifyingProducts");

            migrationBuilder.DropTable(
                name: "promotions_RewardProducts");

            migrationBuilder.DropTable(
                name: "promotions");
        }
    }
}
