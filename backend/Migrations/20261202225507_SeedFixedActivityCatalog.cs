using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedFixedActivityCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Activities",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Activities_Code",
                table: "Activities",
                column: "Code",
                unique: true);

            migrationBuilder.Sql("""
                WITH catalog(code, name, capacity) AS (
                    VALUES ('aquabike', 'Aquabike', 12),
                           ('aquagym', 'Aquagym', 10),
                           ('aquapower', 'Aquapower', 12)
                ), reused AS (
                    UPDATE "Activities" AS activity
                    SET "Code" = catalog.code
                    FROM catalog
                    WHERE activity."Id" = (
                        SELECT min(existing."Id")
                        FROM "Activities" AS existing
                        WHERE lower(trim(existing."Name")) = catalog.code
                           OR (catalog.code = 'aquagym' AND lower(trim(existing."Name")) IN
                               ('aquagym seniors', 'aquagym (seniors)'))
                    )
                    RETURNING activity."Code"
                )
                INSERT INTO "Activities" ("Code", "Name", "DurationInMinutes", "Capacity")
                SELECT catalog.code, catalog.name, 45, catalog.capacity
                FROM catalog
                WHERE NOT EXISTS (SELECT 1 FROM reused WHERE reused."Code" = catalog.code);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep activity rows on rollback because sessions may reference them.
            migrationBuilder.DropIndex(
                name: "IX_Activities_Code",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Activities");
        }
    }
}
