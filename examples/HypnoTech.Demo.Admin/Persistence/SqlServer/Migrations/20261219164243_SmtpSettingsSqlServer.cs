using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class SmtpSettingsSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Email_SmtpPort",
                table: "config",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Email_UseStartTls",
                table: "config",
                type: "bit",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE [config] SET [Email_SmtpPort] = 25, [Email_UseStartTls] = 0
                WHERE [Email_EnableEmails] IS NOT NULL
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Email_SmtpPort",
                table: "config");

            migrationBuilder.DropColumn(
                name: "Email_UseStartTls",
                table: "config");
        }
    }
}
