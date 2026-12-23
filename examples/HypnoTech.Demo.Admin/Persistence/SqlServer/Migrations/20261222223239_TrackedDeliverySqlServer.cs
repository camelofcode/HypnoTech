using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class TrackedDeliverySqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "EuropeanUnion_TrackingSurcharge",
                table: "postageprofiles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RestOfWorld1_TrackingSurcharge",
                table: "postageprofiles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RestOfWorld2_TrackingSurcharge",
                table: "postageprofiles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RestOfWorld3_TrackingSurcharge",
                table: "postageprofiles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitedKingdom_TrackingSurcharge",
                table: "postageprofiles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TrackingSurcharge",
                table: "orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EuropeanUnion_TrackingSurcharge",
                table: "postageprofiles");

            migrationBuilder.DropColumn(
                name: "RestOfWorld1_TrackingSurcharge",
                table: "postageprofiles");

            migrationBuilder.DropColumn(
                name: "RestOfWorld2_TrackingSurcharge",
                table: "postageprofiles");

            migrationBuilder.DropColumn(
                name: "RestOfWorld3_TrackingSurcharge",
                table: "postageprofiles");

            migrationBuilder.DropColumn(
                name: "UnitedKingdom_TrackingSurcharge",
                table: "postageprofiles");

            migrationBuilder.DropColumn(
                name: "TrackingSurcharge",
                table: "orders");
        }
    }
}
