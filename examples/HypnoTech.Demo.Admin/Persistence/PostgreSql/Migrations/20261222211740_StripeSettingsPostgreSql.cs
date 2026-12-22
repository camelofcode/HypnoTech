using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class StripeSettingsPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Stripe_AllowedShippingCountries",
                table: "config",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stripe_Currency",
                table: "config",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Stripe_Enabled",
                table: "config",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Stripe_IsProduction",
                table: "config",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stripe_PublishableKey",
                table: "config",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stripe_ReturnUrl",
                table: "config",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stripe_SecretKey",
                table: "config",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stripe_WebhookSecret",
                table: "config",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Stripe_AllowedShippingCountries",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_Currency",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_Enabled",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_IsProduction",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_PublishableKey",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_ReturnUrl",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_SecretKey",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Stripe_WebhookSecret",
                table: "config");
        }
    }
}
