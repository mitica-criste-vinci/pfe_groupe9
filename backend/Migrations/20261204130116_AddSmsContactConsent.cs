using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSmsContactConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SmsContactConsent",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SmsContactConsent",
                table: "AspNetUsers");
        }
    }
}
