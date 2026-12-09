using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class StoreWaitlistBookingPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PartySize",
                table: "WaitlistEntry",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "WaitlistEntry",
                type: "text",
                nullable: false,
                defaultValue: "Cash");

            // Existing entries predate consent to automatic booking and payment.
            migrationBuilder.Sql("""
                UPDATE "WaitlistEntry" SET "Status" = 'Canceled' WHERE "Status" = 'Registered';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PartySize",
                table: "WaitlistEntry");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "WaitlistEntry");
        }
    }
}
