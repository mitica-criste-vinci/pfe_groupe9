using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSubscriptionChain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PreviousSubscriptionId",
                table: "ClientSubscription",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClientSubscription_PreviousSubscriptionId",
                table: "ClientSubscription",
                column: "PreviousSubscriptionId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ClientSubscription_ClientSubscription_PreviousSubscriptionId",
                table: "ClientSubscription",
                column: "PreviousSubscriptionId",
                principalTable: "ClientSubscription",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClientSubscription_ClientSubscription_PreviousSubscriptionId",
                table: "ClientSubscription");

            migrationBuilder.DropIndex(
                name: "IX_ClientSubscription_PreviousSubscriptionId",
                table: "ClientSubscription");

            migrationBuilder.DropColumn(
                name: "PreviousSubscriptionId",
                table: "ClientSubscription");
        }
    }
}
