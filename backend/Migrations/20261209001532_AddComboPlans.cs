using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddComboPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SecondaryActivityId",
                table: "SubscriptionPlan",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlan_SecondaryActivityId",
                table: "SubscriptionPlan",
                column: "SecondaryActivityId");

            migrationBuilder.AddForeignKey(
                name: "FK_SubscriptionPlan_Activity_SecondaryActivityId",
                table: "SubscriptionPlan",
                column: "SecondaryActivityId",
                principalTable: "Activity",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SubscriptionPlan_Activity_SecondaryActivityId",
                table: "SubscriptionPlan");

            migrationBuilder.DropIndex(
                name: "IX_SubscriptionPlan_SecondaryActivityId",
                table: "SubscriptionPlan");

            migrationBuilder.DropColumn(
                name: "SecondaryActivityId",
                table: "SubscriptionPlan");
        }
    }
}
