using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class TrackedDeliveryPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "EuropeanUnion_TrackingSurcharge",
                table: "postageprofiles",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RestOfWorld1_TrackingSurcharge",
                table: "postageprofiles",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RestOfWorld2_TrackingSurcharge",
                table: "postageprofiles",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RestOfWorld3_TrackingSurcharge",
                table: "postageprofiles",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitedKingdom_TrackingSurcharge",
                table: "postageprofiles",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TrackingSurcharge",
                table: "orders",
                type: "numeric(18,2)",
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
