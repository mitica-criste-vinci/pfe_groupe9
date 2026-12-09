using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSubscriptionJournal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SubscriptionAdjustment",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClientSubscriptionId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreditsDelta = table.Column<int>(type: "integer", nullable: false),
                    DaysDelta = table.Column<int>(type: "integer", nullable: false),
                    CreditsBefore = table.Column<int>(type: "integer", nullable: false),
                    CreditsAfter = table.Column<int>(type: "integer", nullable: false),
                    ExpiresBeforeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAfterUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PerformedByUserId = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionAdjustment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionAdjustment_AspNetUsers_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionAdjustment_ClientSubscription_ClientSubscriptio~",
                        column: x => x.ClientSubscriptionId,
                        principalTable: "ClientSubscription",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustment_ClientSubscriptionId",
                table: "SubscriptionAdjustment",
                column: "ClientSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustment_CreatedAtUtc",
                table: "SubscriptionAdjustment",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionAdjustment_PerformedByUserId",
                table: "SubscriptionAdjustment",
                column: "PerformedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubscriptionAdjustment");
        }
    }
}
