using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityPresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Activity",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Activity",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "Activity",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // Activités existantes : adresse générée à partir du nom, textes repris de l’ancien frontend.
            migrationBuilder.Sql("UPDATE \"Activity\" SET \"Slug\" = COALESCE(NULLIF(trim(both '-' from lower(regexp_replace(\"Name\", '[^A-Za-z0-9]+', '-', 'g'))), ''), 'activite-' || \"Id\");");
            migrationBuilder.Sql("UPDATE \"Activity\" SET \"Summary\" = 'Du vélo dans l’eau pour travailler l’endurance.', \"Description\" = 'En selle sur un vélo immergé, vous faites tourner les jambes contre la résistance de l’eau. La cadence du pédalage donne son rythme à la séance.' WHERE \"Name\" = 'Aquabike';");
            migrationBuilder.Sql("UPDATE \"Activity\" SET \"Summary\" = 'Des mouvements dynamiques contre la résistance de l’eau.', \"Description\" = 'Vous poussez et ramenez l’eau avec les bras et les jambes. L’amplitude et la vitesse des mouvements font varier l’effort au fil des exercices.' WHERE \"Name\" = 'Aquapower';");
            migrationBuilder.Sql("UPDATE \"Activity\" SET \"Summary\" = 'De la gymnastique dans l’eau pour mobiliser tout le corps.', \"Description\" = 'Debout dans le bassin, vous alternez mouvements des bras, pas et levées de jambes. L’eau accompagne les déplacements pendant les exercices de coordination.' WHERE \"Name\" = 'Aquagym';");

            migrationBuilder.CreateIndex(
                name: "UX_Activity_Slug",
                table: "Activity",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Activity_Slug",
                table: "Activity");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Activity");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Activity");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "Activity");
        }
    }
}
