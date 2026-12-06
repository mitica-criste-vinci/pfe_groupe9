using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261205180000_AddGuestGroupReservations")]
public partial class AddGuestGroupReservations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "UX_Reservation_SessionId_UserId",
            table: "Reservation");

        migrationBuilder.AlterColumn<string>(
            name: "UserId",
            table: "Reservation",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.AddColumn<int>(
            name: "PartySize",
            table: "Reservation",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<string>(
            name: "GuestFirstName",
            table: "Reservation",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "GuestLastName",
            table: "Reservation",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "GuestEmail",
            table: "Reservation",
            type: "character varying(254)",
            maxLength: 254,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Reservation_PartySize_Positive",
            table: "Reservation",
            sql: "\"PartySize\" > 0");

        migrationBuilder.CreateIndex(
            name: "UX_Reservation_SessionId_UserId",
            table: "Reservation",
            columns: new[] { "SessionId", "UserId" },
            unique: true,
            filter: "\"UserId\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_Reservation_PartySize_Positive", "Reservation");
        migrationBuilder.DropIndex("UX_Reservation_SessionId_UserId", "Reservation");
        migrationBuilder.DropColumn("PartySize", "Reservation");
        migrationBuilder.DropColumn("GuestFirstName", "Reservation");
        migrationBuilder.DropColumn("GuestLastName", "Reservation");
        migrationBuilder.DropColumn("GuestEmail", "Reservation");

        migrationBuilder.AlterColumn<string>(
            name: "UserId",
            table: "Reservation",
            type: "text",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "UX_Reservation_SessionId_UserId",
            table: "Reservation",
            columns: new[] { "SessionId", "UserId" },
            unique: true);
    }
}
