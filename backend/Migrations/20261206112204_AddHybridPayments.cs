using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddHybridPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payment_ClientSubscriptionId",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_ExactlyOneTarget",
                table: "Payment");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Payment",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Method",
                table: "Payment",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAtUtc",
                table: "Payment",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpiresAtUtc",
                table: "Payment",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "Payment",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderSessionId",
                table: "Payment",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SubscriptionPlanId",
                table: "Payment",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "Payment",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payment_PaidAtUtc",
                table: "Payment",
                column: "PaidAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_SubscriptionPlanId",
                table: "Payment",
                column: "SubscriptionPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_UserId_Status",
                table: "Payment",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Payment_ClientSubscriptionId",
                table: "Payment",
                column: "ClientSubscriptionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Payment_ProviderSessionId",
                table: "Payment",
                column: "ProviderSessionId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_AtMostOneTarget",
                table: "Payment",
                sql: "NOT (\"ReservationId\" IS NOT NULL AND \"ClientSubscriptionId\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_PaidHasTarget",
                table: "Payment",
                sql: "\"Status\" <> 'Paid' OR \"ReservationId\" IS NOT NULL OR \"ClientSubscriptionId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_PositiveAmount",
                table: "Payment",
                sql: "\"AmountCents\" > 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Payment_AspNetUsers_UserId",
                table: "Payment",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payment_SubscriptionPlan_SubscriptionPlanId",
                table: "Payment",
                column: "SubscriptionPlanId",
                principalTable: "SubscriptionPlan",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payment_AspNetUsers_UserId",
                table: "Payment");

            migrationBuilder.DropForeignKey(
                name: "FK_Payment_SubscriptionPlan_SubscriptionPlanId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_PaidAtUtc",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_SubscriptionPlanId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "IX_Payment_UserId_Status",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "UX_Payment_ClientSubscriptionId",
                table: "Payment");

            migrationBuilder.DropIndex(
                name: "UX_Payment_ProviderSessionId",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_AtMostOneTarget",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_PaidHasTarget",
                table: "Payment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payment_PositiveAmount",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "ExpiresAtUtc",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "ProviderSessionId",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "SubscriptionPlanId",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Payment");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Payment",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.AlterColumn<string>(
                name: "Method",
                table: "Payment",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.CreateIndex(
                name: "IX_Payment_ClientSubscriptionId",
                table: "Payment",
                column: "ClientSubscriptionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payment_ExactlyOneTarget",
                table: "Payment",
                sql: "((\"ReservationId\" IS NOT NULL AND \"ClientSubscriptionId\" IS NULL) OR (\"ReservationId\" IS NULL AND \"ClientSubscriptionId\" IS NOT NULL))");
        }
    }
}
