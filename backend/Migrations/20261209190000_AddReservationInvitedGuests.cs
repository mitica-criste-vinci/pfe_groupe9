using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations;

/// <summary>
/// Invités d’une réservation : personnes ajoutées par un client connecté, payées en ligne
/// (formule à l’unité) et comprises dans PartySize sans consommer de crédit d’abonnement.
/// </summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209190000_AddReservationInvitedGuests")]
public partial class AddReservationInvitedGuests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "InvitedCount",
            table: "Reservation",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "InvitedCount", table: "Reservation");
    }
}
